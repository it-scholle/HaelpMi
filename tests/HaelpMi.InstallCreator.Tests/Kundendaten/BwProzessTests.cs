using System.IO;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

/// <summary>Startet echte Kindprozesse; statt bw läuft die Shell des Systems.</summary>
public sealed class BwProzessTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("haelpmi-bw-").FullName;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private Task<BwErgebnis> Shell(string windows, string linux, TimeSpan? zeitlimit = null, string? eingabe = null, Dictionary<string, string>? geheim = null, BwAnhang? anhang = null)
    {
        var istWindows = OperatingSystem.IsWindows();
        var programm = istWindows
            ? Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe")
            : "/bin/sh";
        string[] argumente = istWindows ? ["-NoProfile", "-NonInteractive", "-Command", windows] : ["-c", linux];
        _bw ??= new BwProzess(programm, _ordner, GeraeteId, zeitlimit ?? TimeSpan.FromSeconds(60));
        return _bw.AusfuehrenAsync(argumente, geheim, eingabe, anhang);
    }

    private static readonly Guid GeraeteId = Guid.NewGuid();
    private BwProzess? _bw;

    [Fact]
    public async Task Eingabe_KommtUeberStdinAn()
    {
        var ergebnis = await Shell("[Console]::In.ReadToEnd()", "cat", eingabe: new string('A', 200_000));

        Assert.True(ergebnis.Ok, ergebnis.Fehler);
        Assert.Equal(200_000, ergebnis.Ausgabe.Trim().Length);
    }

    [Fact]
    public async Task Anhang_GibtEsNurWaehrendDesBefehls_AlsDatei()
    {
        // Das Argument „--file“ hängt BwProzess an; PowerShell nähme es ohne „#“ als Teil des Befehls.
        var ergebnis = await Shell(
            "[IO.File]::ReadAllText(\"$env:BITWARDENCLI_APPDATA_DIR\\probe\") #", "echo \"$0\"; cat \"$1\"", anhang: new BwAnhang("probe", "verschluesselt"));

        Assert.True(ergebnis.Ok, ergebnis.Fehler);
        Assert.EndsWith("verschluesselt", ergebnis.Ausgabe.Trim());
        Assert.Empty(Directory.GetFileSystemEntries(_ordner));
    }

    [Fact]
    public async Task Umgebung_EnthaeltNurDieEigenenBwVariablen()
    {
        Environment.SetEnvironmentVariable("BW_SESSION", "fremd");
        Environment.SetEnvironmentVariable("NODE_TLS_REJECT_UNAUTHORIZED", "0");
        try
        {
            var ergebnis = await Shell(
                "\"$env:BW_SESSION|$env:NODE_TLS_REJECT_UNAUTHORIZED|$env:GEHEIM|$env:BW_NOINTERACTION|$env:BITWARDENCLI_APPDATA_DIR\"",
                "echo \"$BW_SESSION|$NODE_TLS_REJECT_UNAUTHORIZED|$GEHEIM|$BW_NOINTERACTION|$BITWARDENCLI_APPDATA_DIR\"",
                geheim: new Dictionary<string, string> { ["GEHEIM"] = "eigener Wert" });

            Assert.StartsWith($"||eigener Wert|true|{Path.Combine(_ordner, BwProzess.OrdnerVorsilbe)}", ergebnis.Ausgabe.Trim());
            Assert.Null(Environment.GetEnvironmentVariable("GEHEIM"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("BW_SESSION", null);
            Environment.SetEnvironmentVariable("NODE_TLS_REJECT_UNAUTHORIZED", null);
        }
    }

    [Fact]
    public async Task Zeitlimit_BeendetDenProzessMitVerstaendlicherMeldung()
    {
        var ex = await Assert.ThrowsAsync<TresorException>(() =>
            Shell("Start-Sleep 60", "sleep 60", zeitlimit: TimeSpan.FromSeconds(1)));

        Assert.Contains("nicht geantwortet", ex.Message);
        Assert.Empty(Directory.GetFileSystemEntries(_ordner));
    }

    [Fact]
    public async Task Zustand_BleibtZwischenDenAufrufenErhalten_AberNichtAufDerPlatte()
    {
        const string lesenWindows = "[IO.File]::ReadAllText(\"$env:BITWARDENCLI_APPDATA_DIR\\data.json\")";
        const string lesenLinux = "cat \"$BITWARDENCLI_APPDATA_DIR/data.json\"";

        var start = await Shell(lesenWindows, lesenLinux);
        Assert.Contains(GeraeteId.ToString(), start.Ausgabe);

        // Auch ein fehlgeschlagener Befehl und zusätzliche Dateien hinterlassen nichts.
        var schreiben = await Shell(
            "[IO.File]::WriteAllText(\"$env:BITWARDENCLI_APPDATA_DIR\\data.json\", 'verschluesselt'); "
            + "[IO.File]::WriteAllText(\"$env:BITWARDENCLI_APPDATA_DIR\\data.json.bak\", 'x'); exit 1",
            "cd \"$BITWARDENCLI_APPDATA_DIR\"; printf verschluesselt > data.json; printf x > data.json.bak; exit 1");
        Assert.False(schreiben.Ok);
        Assert.Empty(Directory.GetFileSystemEntries(_ordner));

        Assert.Equal("verschluesselt", (await Shell(lesenWindows, lesenLinux)).Ausgabe.Trim());
        Assert.Empty(Directory.GetFileSystemEntries(_ordner));
    }

    /// <summary>Wie App.OnExit: Der UI-Thread wartet und kann keine Fortsetzung mehr ausführen.</summary>
    [Fact]
    public void Beenden_WaehrendEinBefehlLaeuft_HaengtNicht_UndHinterlaesstNichts()
    {
        Task? laufend = null;
        var abgemeldet = false;
        var oberflaeche = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new BlockierterKontext());
            laufend = Shell("Start-Sleep 60", "sleep 60");
            SpinWait.SpinUntil(() => Directory.GetFiles(_ordner, BwProzess.ZustandsDatei, SearchOption.AllDirectories).Length > 0, TimeSpan.FromSeconds(20));
            abgemeldet = Task.Run(async () =>
            {
                _bw!.Abbrechen();
                await Shell("exit 0", "exit 0");
            }).Wait(TimeSpan.FromSeconds(30));
        });
        oberflaeche.Start();
        oberflaeche.Join();

        Assert.True(abgemeldet);
        Assert.True(laufend!.IsFaulted);
        Assert.Contains("abgebrochen", Assert.IsType<TresorException>(laufend.Exception!.InnerException).Message);
        Assert.Empty(Directory.GetFileSystemEntries(_ordner));
    }

    private sealed class BlockierterKontext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }

    [Fact]
    public async Task PortableCli_MitEigenemDatenordner_WirdAbgelehnt()
    {
        var programm = Path.Combine(_ordner, "bw.exe");
        File.WriteAllText(programm, string.Empty);
        Directory.CreateDirectory(Path.Combine(_ordner, "bw-data"));

        var ex = await Assert.ThrowsAsync<TresorException>(() =>
            new BwProzess(programm, _ordner, GeraeteId, TimeSpan.FromSeconds(5)).AusfuehrenAsync(["status"]));

        Assert.Contains("bw-data", ex.Message);
    }

    [Fact]
    public async Task Reste_EinesAbsturzes_WerdenGeloescht_AberKeineLaufendenUndFremdenOrdner()
    {
        var rest = Directory.CreateDirectory(Path.Combine(_ordner, BwProzess.OrdnerVorsilbe + Guid.NewGuid().ToString("N"))).FullName;
        File.WriteAllText(Path.Combine(rest, BwProzess.ZustandsDatei), "{}");
        var fremd = Directory.CreateDirectory(Path.Combine(_ordner, BwProzess.OrdnerVorsilbe + "fremd")).FullName;

        await BwProzess.ResteLoeschenAsync(_ordner, TimeSpan.FromHours(1));
        Assert.True(Directory.Exists(rest));

        Assert.Empty(await BwProzess.ResteLoeschenAsync(_ordner, TimeSpan.Zero));
        Assert.Equal([fremd], Directory.GetFileSystemEntries(_ordner));
    }

    [Fact]
    public async Task FehlendesProgramm_NenntDenInstallationsbefehl()
    {
        var bw = new BwProzess(Path.Combine(_ordner, "fehlt.exe"), _ordner, GeraeteId, TimeSpan.FromSeconds(5));

        var ex = await Assert.ThrowsAsync<TresorException>(() => bw.AusfuehrenAsync(["status"]));

        Assert.Contains("winget install Bitwarden.CLI", ex.Message);
    }

    [Fact]
    public void Finden_DurchsuchtPathUndWinget_AberKeineRelativenOrdner()
    {
        var name = OperatingSystem.IsWindows() ? "bw.exe" : "bw";
        var links = Directory.CreateDirectory(Path.Combine(_ordner, "Microsoft", "WinGet", "Links")).FullName;
        Assert.Null(BwProzess.Finden($"relativ{Path.PathSeparator}{_ordner}", _ordner));

        File.WriteAllText(Path.Combine(links, name), string.Empty);
        Assert.Equal(Path.Combine(links, name), BwProzess.Finden(null, _ordner));

        File.WriteAllText(Path.Combine(_ordner, name), string.Empty);
        Assert.Equal(Path.Combine(_ordner, name), BwProzess.Finden(_ordner, _ordner));
    }
}
