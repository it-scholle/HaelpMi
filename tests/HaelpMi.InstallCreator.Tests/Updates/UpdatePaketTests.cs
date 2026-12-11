using System.IO;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using HaelpMi.Core.Updates;
using HaelpMi.InstallCreator.Kundendaten;
using HaelpMi.InstallCreator.Tests.Kundendaten;
using HaelpMi.InstallCreator.Updates;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Updates;

/// <summary>
/// Das Update-Paket des Install-Creators muss vom Prüfer im Programm (HaelpMi.Core) angenommen werden. Beide Seiten sind bewusst
/// unabhängig geschrieben (der Install-Creator hat keinen Verweis auf Core); diese Tests halten sie gleich.
/// Alle Schlüssel sind Wegwerfschlüssel.
/// </summary>
public sealed class UpdatePaketTests : IDisposable
{
    private const string Version = "1.0.1";
    private static readonly byte[] Seed = [.. Enumerable.Repeat((byte)9, 32)];
    private static readonly byte[] Inhalt = [.. Enumerable.Range(0, 3000).Select(i => (byte)(i * 13 + 5))];

    private readonly string _ausgabe = Directory.CreateTempSubdirectory("haelpmi-update-").FullName;

    public void Dispose() => Directory.Delete(_ausgabe, recursive: true);

    private static UpdatePaketAuftrag Auftrag(bool test = false) => new(Version, "0.48.0", test);

    private static Func<string, Task<bool>> Kompilieren(string name = $"HaelpMi-Update-{Version}.exe") => ordner =>
    {
        File.WriteAllBytes(Path.Combine(ordner, name), Inhalt);
        return Task.FromResult(true);
    };

    private static Anbieterschluesselsatz SatzMit(UpdateSignierschluessel schluessel) =>
        new([new AnbieterSchluessel("Test", schluessel.Oeffentlich)]);

    private static UpdateGeraet Geraet(bool test = false) => new(UpdateArchitektur.X64, test, "0.48.28");

    private sealed class Quelle(Func<UpdateSignierschluessel>? holen = null) : IUpdateSchluesselQuelle
    {
        public int Aufrufe { get; private set; }

        public Task<UpdateSignierschluessel> HolenAsync()
        {
            Aufrufe++;
            return Task.FromResult(holen?.Invoke() ?? UpdateSignierschluessel.AusSeed(Seed));
        }
    }

    [Fact]
    public async Task Paket_WirdVomPrueferImProgrammAngenommen()
    {
        using var schluessel = UpdateSignierschluessel.AusSeed(Seed);

        var fertig = await UpdatePaketAblauf.ErstellenAsync(Auftrag(), _ausgabe, new Quelle(), Kompilieren());

        Assert.NotNull(fertig);
        Assert.Equal(schluessel.KennungText, fertig.SchluesselKennung);
        using var paket = File.OpenRead(fertig.InstallerPfad);
        var ergebnis = UpdateManifestPruefer.Pruefe(File.ReadAllBytes(fertig.ManifestPfad), paket, Geraet(), SatzMit(schluessel));
        Assert.True(ergebnis.Gueltig, $"Abgelehnt: {ergebnis.Grund}");
        Assert.Equal(Version, ergebnis.Manifest!.Version);
        Assert.Equal("0.48.0", ergebnis.Manifest.KleinsteAusgangsversion);
        Assert.Equal(UpdateKanal.Produktiv, ergebnis.Manifest.Kanal);
        Assert.Equal(SHA256.HashData(Inhalt), ergebnis.Manifest.PaketSha256);
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("1.0.0.0")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task UngueltigeAusgangsversion_WirdVorDemKompilierenAbgelehnt(string ausgang)
    {
        var quelle = new Quelle();
        var kompiliert = false;

        await Assert.ThrowsAsync<ArgumentException>(() => UpdatePaketAblauf.ErstellenAsync(
            new UpdatePaketAuftrag(Version, ausgang, false), _ausgabe, quelle,
            ordner => { kompiliert = true; return Task.FromResult(true); }));

        Assert.False(kompiliert);
        Assert.Equal(0, quelle.Aufrufe);
    }

    [Fact]
    public void Schluessel_SigniertNachDemFreigebenNicht()
    {
        var schluessel = UpdateSignierschluessel.AusSeed(Seed);
        schluessel.Dispose();

        Assert.Throws<ObjectDisposedException>(() => schluessel.Signiere([1, 2, 3]));
    }

    [Fact]
    public async Task Testpaket_WirdAlsTestKanalSigniert_UndFindetKeinenProduktivPc()
    {
        using var schluessel = UpdateSignierschluessel.AusSeed(Seed);

        var fertig = await UpdatePaketAblauf.ErstellenAsync(Auftrag(test: true), _ausgabe, new Quelle(), Kompilieren());

        var manifest = File.ReadAllBytes(fertig!.ManifestPfad);
        using var paket = File.OpenRead(fertig.InstallerPfad);
        Assert.Equal(UpdateAblehnung.TestpaketAufProduktivgeraet, UpdateManifestPruefer.Pruefe(manifest, paket, Geraet(), SatzMit(schluessel)).Grund);
        Assert.True(UpdateManifestPruefer.Pruefe(manifest, paket, Geraet(test: true), SatzMit(schluessel)).Gueltig);
    }

    [Fact]
    public async Task EingebauterSchluessel_AkzeptiertEinMitWegwerfschluesselSigniertesPaketNicht()
    {
        var fertig = await UpdatePaketAblauf.ErstellenAsync(Auftrag(), _ausgabe, new Quelle(), Kompilieren());

        using var paket = File.OpenRead(fertig!.InstallerPfad);
        Assert.Equal(UpdateAblehnung.SignaturUngueltig, UpdateManifestPruefer.Pruefe(File.ReadAllBytes(fertig.ManifestPfad), paket, Geraet()).Grund);
    }

    [Fact]
    public void ManifestSchreiber_SchreibtDieselbenBytesWieDasProgramm()
    {
        var hash = SHA256.HashData(Inhalt);
        var ihrs = new UpdateManifestDaten("HaelpMi", "1.0.1", "0.48.0", 1, 1, Inhalt.Length, hash);
        var seins = new UpdateManifest("HaelpMi", "1.0.1", "0.48.0", UpdateArchitektur.X64, UpdateKanal.Produktiv, Inhalt.Length, hash);
        using var schluessel = UpdateSignierschluessel.AusSeed(Seed);
        var signatur = schluessel.Signiere(UpdateManifestSchreiber.SignierterTeil(ihrs));

        Assert.Equal(UpdateManifestFormat.SignierterTeil(seins), UpdateManifestSchreiber.SignierterTeil(ihrs));
        Assert.Equal(UpdateManifestFormat.KennungVon(schluessel.Oeffentlich), schluessel.Kennung);
        Assert.Equal(
            UpdateManifestFormat.Schreibe(seins, [new ManifestSignatur(schluessel.Kennung, signatur)]),
            UpdateManifestSchreiber.Schreibe(ihrs, [(schluessel.Kennung, signatur)]));
    }

    [Fact]
    public async Task Ausgabe_EnthaeltNurPaketUndManifest_KeinSchluesselUndKeinZwischenstand()
    {
        await UpdatePaketAblauf.ErstellenAsync(Auftrag(), _ausgabe, new Quelle(), Kompilieren());

        var dateien = Directory.GetFileSystemEntries(_ausgabe, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Order().ToList();
        Assert.Equal([$"HaelpMi-Update-{Version}.exe", $"HaelpMi-Update-{Version}.manifest"], dateien);
        foreach (var datei in Directory.GetFiles(_ausgabe))
        {
            Assert.False(File.ReadAllBytes(datei).AsSpan().IndexOf(Seed) >= 0, $"{Path.GetFileName(datei)} enthält den geheimen Schlüssel.");
        }
    }

    [Fact]
    public async Task Schluessel_WirdErstNachDemKompilierenGeholt()
    {
        var quelle = new Quelle();

        var fertig = await UpdatePaketAblauf.ErstellenAsync(Auftrag(), _ausgabe, quelle, _ => Task.FromResult(false));

        Assert.Null(fertig);
        Assert.Equal(0, quelle.Aufrufe);
        Assert.Empty(Directory.GetFileSystemEntries(_ausgabe));
    }

    [Fact]
    public async Task FehlenderSchluessel_GibtKeinUnsigniertesPaketHeraus()
    {
        var quelle = new Quelle(() => throw new TresorException("Schlüssel fehlt."));

        await Assert.ThrowsAsync<TresorException>(() => UpdatePaketAblauf.ErstellenAsync(Auftrag(), _ausgabe, quelle, Kompilieren()));

        Assert.Empty(Directory.GetFileSystemEntries(_ausgabe));
    }

    [Fact]
    public async Task InstallerMitAndererVersion_WirdNichtSigniert()
    {
        var quelle = new Quelle();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            UpdatePaketAblauf.ErstellenAsync(Auftrag(), _ausgabe, quelle, Kompilieren("HaelpMi-Update-0.48.28.exe")));

        Assert.Contains("Version passt nicht", ex.Message);
        Assert.Equal(0, quelle.Aufrufe);
        Assert.Empty(Directory.GetFileSystemEntries(_ausgabe));
    }

    [Fact]
    public void Signierschluessel_NenntNieSchluesselmaterialUndUeberschreibtBeimFreigeben()
    {
        var schluessel = UpdateSignierschluessel.AusSeed(Seed);

        Assert.DoesNotContain(Convert.ToBase64String(Seed), schluessel.ToString());
        Assert.DoesNotContain(Convert.ToHexString(Seed), schluessel.ToString());
        schluessel.Dispose();
        Assert.Throws<ArgumentException>(() => UpdateSignierschluessel.AusSeed(Seed[..31]));
    }

    [Fact]
    public void UpdateInstaller_BekommtNurDenAusgabeordner_KeineKundenangaben()
    {
        Assert.Equal(["/Oc:\\ausgabe"], IsccArgumente.Update("c:\\ausgabe"));
    }
}

public sealed class UpdateSchluesselTresorTests
{
    private static readonly byte[] Seed = [.. Enumerable.Repeat((byte)4, 32)];
    private readonly TresorServer _server = new();

    private static JsonObject Eintrag(string name, string? privat, string? oeffentlich) => new()
    {
        ["id"] = Guid.NewGuid().ToString(),
        ["name"] = name,
        ["fields"] = new JsonArray(
            privat is null ? null : new JsonObject { ["name"] = "privat", ["value"] = privat, ["type"] = 1 },
            oeffentlich is null ? null : new JsonObject { ["name"] = "oeffentlich", ["value"] = oeffentlich, ["type"] = 0 }),
    };

    private static string Oeffentlich(byte[] seed)
    {
        using var schluessel = UpdateSignierschluessel.AusSeed(seed);
        return Convert.ToBase64String(schluessel.Oeffentlich);
    }

    [Fact]
    public async Task Holen_LiefertDenSchluesselAusDemEintrag()
    {
        _server.Eintraege.Add(Eintrag(BwTresor.UpdateSchluesselEintragName, Convert.ToBase64String(Seed), Oeffentlich(Seed)));
        var rechner = await TestRechner.AnmeldenAsync(_server);

        using var schluessel = await rechner.Tresor.HolenAsync();

        Assert.Equal(Convert.FromBase64String(Oeffentlich(Seed)), schluessel.Oeffentlich);
    }

    [Fact]
    public async Task Holen_OhneEintrag_ErklaertDenWeg()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.Tresor.HolenAsync());

        Assert.Contains("docs/wissen/anbieter-schluessel.md", ex.Message);
    }

    [Fact]
    public async Task Holen_MitZweiEintraegen_BrichtAb()
    {
        _server.Eintraege.Add(Eintrag(BwTresor.UpdateSchluesselEintragName, Convert.ToBase64String(Seed), Oeffentlich(Seed)));
        _server.Eintraege.Add(Eintrag(BwTresor.UpdateSchluesselEintragName, Convert.ToBase64String(Seed), Oeffentlich(Seed)));
        var rechner = await TestRechner.AnmeldenAsync(_server);

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.Tresor.HolenAsync());

        Assert.Contains("2 Einträge", ex.Message);
    }

    [Fact]
    public async Task Holen_MitFalschemOeffentlichemTeil_SigniertNicht()
    {
        _server.Eintraege.Add(Eintrag(BwTresor.UpdateSchluesselEintragName, Convert.ToBase64String(Seed), Oeffentlich([.. Enumerable.Repeat((byte)5, 32)])));
        var rechner = await TestRechner.AnmeldenAsync(_server);

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.Tresor.HolenAsync());

        Assert.Contains("nicht zum geheimen Schlüssel", ex.Message);
    }

    [Theory]
    [InlineData("kein base64!")]
    [InlineData("AAAA")]
    public async Task Holen_MitUnbrauchbaremSchluessel_MeldetVerstaendlich_OhneInhalt(string privat)
    {
        _server.Eintraege.Add(Eintrag(BwTresor.UpdateSchluesselEintragName, privat, Oeffentlich(Seed)));
        var rechner = await TestRechner.AnmeldenAsync(_server);

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.Tresor.HolenAsync());

        Assert.Contains("kein gültiger Ed25519-Schlüssel", ex.Message);
        Assert.DoesNotContain(privat, ex.Message);
    }
}
