using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public sealed class InnoSetupLaderTests : IDisposable
{
    private const string Version = "7.1.1";
    private static readonly byte[] Inhalt = Encoding.UTF8.GetBytes("attrappe");
    private readonly string _wurzel = Path.Combine(Path.GetTempPath(), "innolader-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _log = [];

    public void Dispose()
    {
        if (Directory.Exists(_wurzel))
        {
            Directory.Delete(_wurzel, recursive: true);
        }
    }

    private InnoSetupLader Lader(Func<string, string, CancellationToken, Task>? laden = null, Func<string, IReadOnlyList<string>, CancellationToken, Task<int>>? ausfuehren = null) =>
        new(_wurzel, laden, ausfuehren);

    [Fact]
    public void Tabelle_hat_fuer_7_1_1_die_offizielle_Pruefsumme_und_den_Herstellerlink()
    {
        var q = Assert.Single(InnoSetupLader.Quellen, x => x.Version == Version);
        Assert.Equal("8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0", q.Sha256);
        Assert.StartsWith("https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/", q.Url);
        Assert.Contains(Version, InnoVersionPruefung.GetesteteVersionen);
    }

    [Fact]
    public async Task Falsche_Pruefsumme_verwirft_die_Datei_und_startet_nichts()
    {
        var gestartet = false;
        var lader = Lader(
            (_, ziel, _) => File.WriteAllBytesAsync(ziel, Inhalt),
            (_, _, _) => { gestartet = true; return Task.FromResult(0); });

        var e = await lader.BereitstellenAsync(Version, _log.Add);

        Assert.Null(e.IsccPfad);
        Assert.Equal(InnoSetupLader.MeldungPruefsummeFalsch, e.Fehler);
        Assert.False(gestartet);
        Assert.Empty(Directory.GetFiles(_wurzel));
    }

    [Fact]
    public async Task Ladefehler_liefert_Fehlermeldung_ohne_Absturz()
    {
        var lader = Lader((_, _, _) => throw new HttpRequestException("offline"));

        var e = await lader.BereitstellenAsync(Version, _log.Add);

        Assert.Null(e.IsccPfad);
        Assert.Contains("offline", e.Fehler);
    }

    [Fact]
    public async Task Unbekannte_Version_hat_keine_Quelle()
    {
        var e = await Lader().BereitstellenAsync("6.7.1", _log.Add);

        Assert.Null(e.IsccPfad);
        Assert.Contains("6.7.1", e.Fehler);
    }

    [Fact]
    public async Task Vorhandene_Installation_im_eigenen_Ordner_wird_ohne_Laden_genutzt()
    {
        var lader = Lader((_, _, _) => throw new InvalidOperationException("darf nicht laden"));
        Directory.CreateDirectory(lader.ZielOrdner(Version));
        await File.WriteAllTextAsync(lader.IsccPfad(Version), "x");
        await File.WriteAllTextAsync(Path.Combine(lader.ZielOrdner(Version), ".haelpmi-geladen"), "x");

        var e = await lader.BereitstellenAsync(Version, _log.Add);

        Assert.Equal(lader.IsccPfad(Version), e.IsccPfad);
    }

    [Fact]
    public async Task Vorhandener_fremder_Zielordner_wird_nie_ueberschrieben()
    {
        var lader = Lader((_, _, _) => throw new InvalidOperationException("darf nicht laden"));
        Directory.CreateDirectory(lader.ZielOrdner(Version));
        var fremd = Path.Combine(lader.ZielOrdner(Version), "datei.txt");
        await File.WriteAllTextAsync(fremd, "bleibt");

        var e = await lader.BereitstellenAsync(Version, _log.Add);

        Assert.Null(e.IsccPfad);
        Assert.Equal("bleibt", await File.ReadAllTextAsync(fremd));
    }

    private static InnoSetupLader.Quelle TestQuelle() => new(Version, "x.exe", "https://example.invalid/x.exe", Convert.ToHexString(SHA256.HashData(Inhalt)));

    [Fact]
    public async Task Erfolg_startet_mit_festen_Argumenten_und_legt_Marker_an()
    {
        IReadOnlyList<string>? args = null;
        var lader = new InnoSetupLader(_wurzel,
            (_, ziel, _) => File.WriteAllBytesAsync(ziel, Inhalt),
            (_, a, _) =>
            {
                args = a;
                Directory.CreateDirectory(Path.Combine(_wurzel, Version));
                File.WriteAllText(Path.Combine(_wurzel, Version, "ISCC.exe"), "x");
                return Task.FromResult(0);
            },
            [TestQuelle()]);

        var e = await lader.BereitstellenAsync(Version, _log.Add);

        Assert.Equal(lader.IsccPfad(Version), e.IsccPfad);
        Assert.Contains("/CURRENTUSER", args!);
        Assert.Contains("/VERYSILENT", args!);
        Assert.Contains($"/DIR={lader.ZielOrdner(Version)}", args!);
        Assert.True(File.Exists(Path.Combine(lader.ZielOrdner(Version), ".haelpmi-geladen")));
        Assert.Contains(_log, l => l.Contains("installiert"));
        Assert.Empty(Directory.GetFiles(_wurzel));
    }

    [Fact]
    public async Task Fehlgeschlagene_Installation_raeumt_Zielordner_auf()
    {
        var lader = new InnoSetupLader(_wurzel,
            (_, ziel, _) => File.WriteAllBytesAsync(ziel, Inhalt),
            (_, _, _) =>
            {
                Directory.CreateDirectory(Path.Combine(_wurzel, Version));
                File.WriteAllText(Path.Combine(_wurzel, Version, "ISCC.exe"), "x");
                return Task.FromResult(2);
            },
            [TestQuelle()]);

        var e = await lader.BereitstellenAsync(Version, _log.Add);

        Assert.Null(e.IsccPfad);
        Assert.False(Directory.Exists(lader.ZielOrdner(Version)));
    }

    [Fact]
    public void PruefsummeStimmt_vergleicht_ohne_Gross_Kleinschreibung()
    {
        Directory.CreateDirectory(_wurzel);
        var datei = Path.Combine(_wurzel, "a.bin");
        File.WriteAllBytes(datei, Inhalt);
        var hex = Convert.ToHexString(SHA256.HashData(Inhalt));

        Assert.True(InnoSetupLader.PruefsummeStimmt(datei, hex.ToLowerInvariant()));
        Assert.False(InnoSetupLader.PruefsummeStimmt(datei, new string('0', 64)));
    }
}
