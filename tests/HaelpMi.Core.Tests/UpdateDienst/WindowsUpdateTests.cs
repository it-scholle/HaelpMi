using System.Diagnostics;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.UpdateService.Windows;
using Microsoft.Win32;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>Teile, die Windows brauchen: Pipe-Rechte, Prüfung der Gegenstelle, Registry, Umleitungen.</summary>
public sealed class PipePeerTests : IDisposable
{
    private readonly string _name = "HaelpMi.Test." + Guid.NewGuid().ToString("N");
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private static List<PipeAccessRule> Rules(PipeSecurity security) =>
        [.. security.GetAccessRules(true, false, typeof(SecurityIdentifier)).Cast<PipeAccessRule>()];

    [Fact]
    public void Rechte_NetzDenied_SystemUndAdminsVoll_NutzerNurLesenUndSchreiben()
    {
        var rules = Rules(PipePeer.CreateSecurity());

        var network = rules.Single(r => r.IdentityReference.Value == "S-1-5-2");
        Assert.Equal(AccessControlType.Deny, network.AccessControlType);
        Assert.Equal(PipeAccessRights.FullControl, network.PipeAccessRights);

        foreach (var sid in new[] { "S-1-5-18", "S-1-5-32-544" })
        {
            var rule = rules.Single(r => r.IdentityReference.Value == sid);
            Assert.Equal(AccessControlType.Allow, rule.AccessControlType);
            Assert.Equal(PipeAccessRights.FullControl, rule.PipeAccessRights);
        }

        var users = rules.Single(r => r.IdentityReference.Value == "S-1-5-11");
        Assert.Equal(PipeAccessRights.ReadWrite | PipeAccessRights.Synchronize, users.PipeAccessRights);
        Assert.False(users.PipeAccessRights.HasFlag(PipeAccessRights.CreateNewInstance));
        Assert.Equal(4, rules.Count);
    }

    [Fact]
    public void DenyKommtVorDemErlauben_DennWindowsLiestDieListeInDerReihenfolge()
    {
        var security = PipePeer.CreateSecurity();
        var sddl = security.GetSecurityDescriptorSddlForm(AccessControlSections.Access);

        Assert.StartsWith("D:(D;", sddl);
    }

    [Fact]
    public async Task ErsteInstanz_MitFirstPipeInstance_ScheitertWennDerNameSchonBelegtIst()
    {
        await using var squatter = new NamedPipeServerStream(_name, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

        var error = Record.Exception(() => CreateServer(first: true));

        Assert.True(error is IOException or UnauthorizedAccessException, error?.GetType().Name ?? "kein Fehler");
    }

    [Fact]
    public async Task ClientProzessId_IstDieDesVerbundenenProzesses_UndDerTestServerLaeuftNichtAlsSystem()
    {
        await using var server = CreateServer(first: true);
        await using var client = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connecting = server.WaitForConnectionAsync();
        await client.ConnectAsync(5000);
        await connecting;

        Assert.Equal(Environment.ProcessId, PipePeer.ClientProcessId(server));
        Assert.Equal(WindowsIdentity.GetCurrent().IsSystem, PipePeer.ServerRunsAsSystem(client));
    }

    [Fact]
    public async Task EchteDuplexPipe_TraegtDasGanzeGespraechMitDemDienst()
    {
        var handler = new HandlerForPipe(_kit);
        await using var server = CreateServer(first: true);
        var serving = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync();
            await handler.Handler.HandleAsync(server, new ClientInfo(PipePeer.ClientProcessId(server)), CancellationToken.None);
        });

        var client = new UpdateServiceClient(_name, requireSystem: false);
        var status = await client.GetStatusAsync();
        await serving;

        Assert.Equal(UpdateKit.InstalledVersion, status!.InstalledVersion);
    }

    [Fact]
    public async Task Client_MitSystemPflicht_LehntEinenServerAbDerNichtSystemIst()
    {
        if (WindowsIdentity.GetCurrent().IsSystem)
        {
            return;
        }

        await using var server = CreateServer(first: true);
        var accepting = server.WaitForConnectionAsync();

        await Assert.ThrowsAsync<IOException>(() => new UpdateServiceClient(_name, requireSystem: true).GetStatusAsync());
        await accepting;
    }

    private NamedPipeServerStream CreateServer(bool first) =>
        NamedPipeServerStreamAcl.Create(
            _name, PipeDirection.InOut, 4, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | (first ? PipeOptions.FirstPipeInstance : PipeOptions.None), 0, 0, PipePeer.CreateSecurity());

    private sealed class HandlerForPipe
    {
        public HandlerForPipe(UpdateKit kit)
        {
            var env = new FakeUpdateEnvironment();
            var journal = new UpdateJournalStore(kit.Paths.JournalFile, kit.Paths.ResultFile);
            var trust = new TrustListStore(kit.Paths.TrustListFile, "x", kit.Trust.Anker);
            trust.Submit(kit.Trust.ListeBytes());
            Handler = new UpdateServiceHandler(
                kit.Checker(), new UpdatePreparer(kit.Paths, env, journal, kit.Audit), kit.Paths, () => kit.Device, kit.State, journal,
                new AgentHandshake(kit.Paths.ExpectedAgentsFile, kit.Paths.ReadyAgentsFile), trust, kit.Audit, "0.48.28",
                () => UpdateKit.InstalledVersion, () => null, new HandlerLimits(), TimeProvider.System);
        }

        public UpdateServiceHandler Handler { get; }
    }
}

public sealed class RegistryBackupTests : IDisposable
{
    private readonly string _subKey = @"Software\HaelpMiTest\" + Guid.NewGuid().ToString("N");
    private readonly UpdateKit _kit = new();

    public void Dispose()
    {
        _kit.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\HaelpMiTest", throwOnMissingSubKey: false);
    }

    private RegistryBackup Backup() => new(Path.Combine(_kit.Directory, "reg.json"), _subKey, RegistryHive.CurrentUser);

    [Fact]
    public void Wiederherstellen_StelltAlleWerteUndArten_WiederHer_AuchGeloeschteUndNeueWerte()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(_subKey))
        {
            key.SetValue("DisplayVersion", "0.48.28");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("Bin", new byte[] { 1, 2, 3 }, RegistryValueKind.Binary);
            key.SetValue("Multi", new[] { "a", "b" }, RegistryValueKind.MultiString);
            key.SetValue("Expand", "%windir%", RegistryValueKind.ExpandString);
            key.SetValue("Big", 5_000_000_000L, RegistryValueKind.QWord);
        }

        Backup().Save();
        using (var key = Registry.CurrentUser.OpenSubKey(_subKey, writable: true)!)
        {
            key.SetValue("DisplayVersion", "1.0.1");
            key.DeleteValue("NoModify");
            key.SetValue("NeuerWert", "x");
        }

        Backup().Restore();

        using var restored = Registry.CurrentUser.OpenSubKey(_subKey)!;
        Assert.Equal("0.48.28", restored.GetValue("DisplayVersion"));
        Assert.Equal(1, restored.GetValue("NoModify"));
        Assert.Null(restored.GetValue("NeuerWert"));
        Assert.Equal(new byte[] { 1, 2, 3 }, (byte[])restored.GetValue("Bin")!);
        Assert.Equal(new[] { "a", "b" }, (string[])restored.GetValue("Multi")!);
        Assert.Equal(RegistryValueKind.ExpandString, restored.GetValueKind("Expand"));
        Assert.Equal("%windir%", restored.GetValue("Expand", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(5_000_000_000L, restored.GetValue("Big"));
    }

    [Fact]
    public void FehlteDerEintragVorherSchon_WirdErNachDemRueckwegEntfernt()
    {
        Backup().Save();
        Registry.CurrentUser.CreateSubKey(_subKey).Dispose();

        Backup().Restore();

        Assert.Null(Registry.CurrentUser.OpenSubKey(_subKey));
    }

    [Fact]
    public void OhneSicherung_WirdNichtsGeaendert()
    {
        Registry.CurrentUser.CreateSubKey(_subKey).Dispose();

        Assert.Throws<InvalidDataException>(() => Backup().Restore());
        Assert.NotNull(Registry.CurrentUser.OpenSubKey(_subKey));
    }

    [Fact]
    public void SchluesselDesInstallers_StimmtMitDerGuidInDenInstallerSkriptenUeberein()
    {
        var constants = File.ReadAllText(Path.Combine(FindRepoRoot(), "installer", "HaelpMiKonstanten.iss.inc"));

        Assert.Contains("#define MyAppGuid \"{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}\"", constants);
        Assert.EndsWith(@"\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1", RegistryBackup.AppUninstallKey);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HaelpMi.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("HaelpMi.sln nicht gefunden.");
    }
}

public sealed class WindowsMirrorTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void Junction_ImProgrammordner_WirdNichtVerfolgt_AussenBleibtUnberuehrt()
    {
        var outside = Path.Combine(_kit.Directory, "aussen");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "geheim.txt"), "x");
        var source = Path.Combine(_kit.Directory, "quelle");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "a.txt"), "a");
        MakeJunction(Path.Combine(source, "link"), outside);
        var target = Path.Combine(_kit.Directory, "ziel");

        Assert.Throws<InvalidOperationException>(() => DirectoryMirror.Mirror(source, target));

        Assert.True(File.Exists(Path.Combine(outside, "geheim.txt")));
        Assert.False(File.Exists(Path.Combine(target, "link", "geheim.txt")));
    }

    [Fact]
    public void Junction_ImZiel_WirdBeimRueckwegNichtGeleert()
    {
        var outside = Path.Combine(_kit.Directory, "aussen");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "wichtig.txt"), "x");
        var source = Path.Combine(_kit.Directory, "quelle");
        Directory.CreateDirectory(source);
        var target = Path.Combine(_kit.Directory, "ziel");
        Directory.CreateDirectory(target);
        MakeJunction(Path.Combine(target, "link"), outside);

        Assert.Throws<InvalidOperationException>(() => DirectoryMirror.Mirror(source, target));

        Assert.True(File.Exists(Path.Combine(outside, "wichtig.txt")));
    }

    private static void MakeJunction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/C mklink /J \"{link}\" \"{target}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }
}
