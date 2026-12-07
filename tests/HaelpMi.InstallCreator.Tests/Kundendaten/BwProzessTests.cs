using System.IO;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

/// <summary>Startet echte Kindprozesse; statt bw läuft die Shell des Systems.</summary>
public sealed class BwProzessTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("haelpmi-bw-").FullName;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private Task<BwErgebnis> Shell(string windows, string linux, TimeSpan? zeitlimit = null, string? eingabe = null, Dictionary<string, string>? geheim = null)
    {
        var istWindows = OperatingSystem.IsWindows();
        var programm = istWindows
            ? Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe")
            : "/bin/sh";
        string[] argumente = istWindows ? ["-NoProfile", "-NonInteractive", "-Command", windows] : ["-c", linux];
        return new BwProzess(programm, _ordner, zeitlimit ?? TimeSpan.FromSeconds(60)).AusfuehrenAsync(argumente, geheim, eingabe);
    }

    [Fact]
    public async Task Eingabe_KommtUeberStdinAn()
    {
        var ergebnis = await Shell("[Console]::In.ReadToEnd()", "cat", eingabe: new string('A', 200_000));

        Assert.True(ergebnis.Ok, ergebnis.Fehler);
        Assert.Equal(200_000, ergebnis.Ausgabe.Trim().Length);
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

            Assert.Equal($"||eigener Wert|true|{_ordner}", ergebnis.Ausgabe.Trim());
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
    }

    [Fact]
    public async Task FehlendesProgramm_NenntDenInstallationsbefehl()
    {
        var bw = new BwProzess(Path.Combine(_ordner, "fehlt.exe"), _ordner, TimeSpan.FromSeconds(5));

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
