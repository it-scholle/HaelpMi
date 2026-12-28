using System.Net;
using System.Security.Cryptography;
using HaelpMi.Core.Models;
using HaelpMi.Core.Tests.UpdateDienst;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

internal sealed class TestAudit : IUpdateAudit
{
    public List<string> Lines { get; } = [];

    public void Record(string action, string target, string result) => Lines.Add($"{action}|{target}|{result}");

    public bool Has(string action) => Lines.Any(l => l.StartsWith(action + "|", StringComparison.Ordinal));
}

internal sealed class FakeConfirmed : IConfirmedDevices
{
    public bool All { get; set; } = true;

    public HashSet<Guid> Devices { get; } = [];

    public bool IsConfirmed(Guid deviceId) => All || Devices.Contains(deviceId);

    /// <summary>Gesamtzahl für die Prozent-Schwelle; 0 = unbekannt, dann gilt nur „3 Fehler“.</summary>
    public int Total { get; set; }

    public int Count => Total;
}

/// <summary>Der Dienst auf einem PC, ersetzt durch die echten Prüfungen (<see cref="UpdateChecker"/>) ohne Pipe und Installer.</summary>
internal sealed class FakeServiceLink(UpdateChecker checker, Func<ServiceStatus> status) : IUpdateServiceLink
{
    public List<string> Installed { get; } = [];

    public int AlarmAsked { get; private set; }

    /// <summary>Simuliert einen Alarm, der zwischen Übergabe und Beenden des Agents beginnt.</summary>
    public Action? AlarmStartsDuringHandover { get; set; }

    /// <summary>Simuliert eine gescheiterte Vorbereitung nach der letzten Rückfrage.</summary>
    public bool RefuseAfterAlarmQuery { get; set; }

    public Action? BeforeRefusal { get; set; }

    public List<byte[]> TrustLists { get; } = [];

    public bool ReachTrustList { get; set; } = true;

    public Task<ServiceStatus?> GetStatusAsync(CancellationToken ct) => Task.FromResult<ServiceStatus?>(status());

    public async Task<ServiceReply> InstallAsync(
        ReadOnlyMemory<byte> manifest, ReadOnlyMemory<byte> approval, Stream package,
        Func<byte[], CancellationToken, Task<byte[]>> requestFreshness, Func<Task<bool>> alarmBlocked, CancellationToken ct)
    {
        var pre = checker.PreCheck(manifest, approval);
        if (!pre.Accepted)
        {
            return new ServiceReply(false, RejectionKind.Invalid, []);
        }

        using var copy = new MemoryStream();
        await package.CopyToAsync(copy, ct);
        if (checker.CheckPackage(pre, copy) is not null)
        {
            return new ServiceReply(false, RejectionKind.Invalid, []);
        }

        var challenge = checker.IssueChallenge();
        var answer = await requestFreshness(challenge.Value, ct);
        if (checker.VerifyFreshness(challenge, answer, pre) is not null)
        {
            return new ServiceReply(false, RejectionKind.Invalid, []);
        }

        AlarmAsked++;
        AlarmStartsDuringHandover?.Invoke();
        if (await alarmBlocked())
        {
            return new ServiceReply(false, RejectionKind.AlarmActive, []);
        }

        if (RefuseAfterAlarmQuery)
        {
            BeforeRefusal?.Invoke();
            return new ServiceReply(false, RejectionKind.Failed, []);
        }

        Installed.Add(pre.Manifest!.Version);
        return new ServiceReply(true, null, []);
    }

    public Task<bool> SubmitTrustListAsync(ReadOnlyMemory<byte> list, CancellationToken ct)
    {
        TrustLists.Add(list.ToArray());
        return Task.FromResult(ReachTrustList);
    }
}

/// <summary>Eine Kundengruppe mit Wegwerfschlüsseln und beliebig vielen PCs, die über Loopback miteinander reden.</summary>
internal sealed class VerteilungKit : IDisposable
{
    public VerteilungKit(string installedVersion = "0.48.28")
    {
        Update = new UpdateKit();
        InstalledVersion = installedVersion;
        Directory = System.IO.Directory.CreateTempSubdirectory("hm-verteilung-").FullName;
        InitialList = Trust.ListeBytes();
    }

    public UpdateKit Update { get; }

    public VertrauenTestUmgebung Trust => Update.Trust;

    public string InstalledVersion { get; set; }

    public string Directory { get; }

    public byte[] InitialList { get; set; }

    public FakeConfirmed Confirmed { get; } = new();

    public TestClock Clock => Update.Clock;

    public List<Node> Nodes { get; } = [];

    public Node AdminNode(string? name = null)
    {
        var device = Trust.Geraet(Role.User);
        return Add(device, Trust.Geraet(Role.Admin, device.Id), name);
    }

    public Node UserNode(string? name = null) => Add(Trust.Geraet(Role.User), null, name);

    private Node Add(TestGeraet device, TestGeraet? adminKey, string? name)
    {
        var node = new Node(this, device, adminKey, name ?? $"pc{Nodes.Count}");
        Nodes.Add(node);
        return node;
    }

    /// <summary>Paket und Manifest einer Version als Dateien, wie der Admin sie vom Anbieter bekommt.</summary>
    public (string ManifestFile, string PackageFile, ApprovedPackage Approved) PackageFiles(string version, string from = "0.48.0", byte[]? package = null)
    {
        package ??= Update.Package;
        var manifest = Update.Manifest(version, from, package);
        var manifestBytes = Update.ManifestFile(manifest);
        var folder = System.IO.Directory.CreateTempSubdirectory("hm-pkg-").FullName;
        var manifestFile = Path.Combine(folder, $"HaelpMi-Update-{version}.manifest");
        var packageFile = Path.Combine(folder, $"HaelpMi-Update-{version}.exe");
        File.WriteAllBytes(manifestFile, manifestBytes);
        File.WriteAllBytes(packageFile, package);
        return (manifestFile, packageFile, new ApprovedPackage(version, UpdateApproval.Sha256Hex(manifestBytes), Convert.ToHexStringLower(manifest.PaketSha256)));
    }

    public void Dispose()
    {
        foreach (var node in Nodes)
        {
            node.Dispose();
        }

        Update.Dispose();
        try
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // Aufräumen im Temp-Ordner ist best effort.
        }
    }
}

internal sealed class Node : IDisposable
{
    public Node(VerteilungKit kit, TestGeraet device, TestGeraet? adminKey, string name)
    {
        Kit = kit;
        Name = name;
        Device = device;
        AdminKey = adminKey;
        Dir = Path.Combine(kit.Directory, name);
        System.IO.Directory.CreateDirectory(Dir);
        InstalledListBytes = kit.InitialList;
        InstalledVersion = kit.InstalledVersion;
        var anchor = kit.Trust.Anker;
        TrustSync = new TrustListSync(() => anchor, () => InstalledListBytes, Path.Combine(Dir, "liste.bin"), (b, _) => Service!.SubmitTrustListAsync(b, default), Audit);
        Approvals = new ApprovalStore(Path.Combine(Dir, "freigabe.json"), TrustSync.CurrentList, () => Device.Id, Audit);
        Packages = new PackageStore(Path.Combine(Dir, "pakete"), kit.Update.Keys);
        Halt = new WaveHalt(Path.Combine(Dir, "halt.json"), Audit, kit.Clock);
        Reports = new ReportBook(Path.Combine(Dir, "meldungen.json"), TrustSync.CurrentList, kit.Confirmed, clock: kit.Clock);
        var deviceSigner = new UmschlagErsteller(anchor, device);
        ReportSigner = new ReportSigner(deviceSigner, () => device.Ausweis);
        Answerer = new FreshnessAnswerer(deviceSigner, () => device.Ausweis, () => device.Fingerabdruck, Approvals, Sync, Halt, Audit);
        if (adminKey is not null)
        {
            Issuer = new ApprovalIssuer(new UmschlagErsteller(anchor, adminKey), () => adminKey.Ausweis, TrustSync.CurrentList, Approvals, () => InstalledVersion, Audit, () => Name, kit.Clock);
        }

        ServiceState = new ServiceStateStore(Path.Combine(Dir, "dienst.json"));
        var serviceAudit = new ServiceAuditLog(Path.Combine(Dir, "dienst-audit.log"), kit.Clock);
        var checker = new UpdateChecker(
            TrustSync.CurrentList, () => new UpdateDevice(Device.Id, new UpdateGeraet(UpdateArchitektur.X64, false, InstalledVersion)),
            ServiceState, new FreshnessVerifier(kit.Clock, TimeSpan.FromSeconds(60)), serviceAudit, kit.Update.Keys);
        Service = new FakeServiceLink(checker, () => new ServiceStatus(
            "0.48.28", InstalledVersion, UpdatePhase, TrustSync.CurrentList()?.Nummer ?? 0, TrustSync.CurrentList()?.Epoche ?? 0, 0, 0, false, FailedVersions, LastResult, true));
    }

    public VerteilungKit Kit { get; }

    public string Name { get; }

    public TestGeraet Device { get; }

    public TestGeraet? AdminKey { get; }

    public Guid Id => Device.Id;

    public string Dir { get; }

    public TestAudit Audit { get; } = new();

    public byte[] InstalledListBytes { get; set; }

    public string InstalledVersion { get; set; }

    public List<string> FailedVersions { get; } = [];

    public UpdateResult? LastResult { get; set; }

    public string? UpdatePhase { get; set; }

    public TrustListSync TrustSync { get; }

    public ApprovalStore Approvals { get; }

    public PackageStore Packages { get; }

    public WaveHalt Halt { get; }

    public ReconcileState Sync { get; } = new();

    public ReportBook Reports { get; }

    public ReportSigner ReportSigner { get; }

    public FreshnessAnswerer Answerer { get; }

    public ApprovalIssuer? Issuer { get; }

    public ServiceStateStore ServiceState { get; }

    public FakeServiceLink Service { get; }

    public UpdateDistributionServer? Server { get; private set; }

    public bool ServesAsAdmin { get; set; } = true;

    public PeerEndpoint Endpoint => new(IPAddress.Loopback, Server!.Port);

    public DistributionClient Client => new(() => (Kit.Trust.Anker.Kundengruppe, Id), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10));

    public void StartServer(int maxParallelPackages = 3)
    {
        Server = new UpdateDistributionServer(new DistributionServerOptions
        {
            CustomerGroup = Kit.Trust.Anker.Kundengruppe,
            IsAdminDevice = () => ServesAsAdmin,
            Approvals = Approvals,
            Packages = Packages,
            Answerer = Answerer,
            Reports = Reports,
            Halt = Halt,
            TrustList = TrustSync.CurrentBytes,
            AdminPass = () => AdminKey?.Ausweis,
            Audit = Audit,
            MaxParallelPackages = maxParallelPackages,
        });
        Server.Start(0);
    }

    public ApprovalRequest AllRequest(params ApprovedPackage[] packages) =>
        new(ApprovalScope.AllDevices, null, packages, [Device.Fingerabdruck]);

    public void Dispose()
    {
        Server?.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
