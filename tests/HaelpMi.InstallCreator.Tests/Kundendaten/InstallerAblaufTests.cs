using System.IO;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public sealed class InstallerAblaufTests : IDisposable
{
    private const string Dateiname = "HaelpMi-Setup-Admin.exe";

    private readonly string _ausgabe = Directory.CreateTempSubdirectory("haelpmi-ausgabe-").FullName;
    private readonly TresorServer _server = new();

    public void Dispose() => Directory.Delete(_ausgabe, recursive: true);

    private static InstallerAuftrag Auftrag(Guid? bekannterKreis = null) => new(false, 10001, "Musterwerk", bekannterKreis, "1.0.0");

    private static Task<bool> Bauen(string ordner, string inhalt = "neu")
    {
        File.WriteAllText(Path.Combine(ordner, Dateiname), inhalt);
        return Task.FromResult(true);
    }

    [Fact]
    public async Task Erstellen_SichertKundeUndSchluessel_BevorKompiliertWird()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        KundenDaten? beimKompilieren = null;

        var pfad = await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, async (kreis, ordner) =>
        {
            beimKompilieren = (await TestRechner.AnmeldenAsync(_server)).Speicher.Daten;
            Assert.Equal(kreis.PublicKeyHex, beimKompilieren.Produktiv.Schluesselpaar(kreis.CustomerGroupId)!.PublicKeyHex);
            return await Bauen(ordner);
        });

        Assert.Empty(beimKompilieren!.Produktiv.Builds);
        Assert.Equal("1.0.0", Assert.Single((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Builds).Version);
        Assert.Equal(Path.Combine(_ausgabe, Dateiname), pfad);
    }

    [Fact]
    public async Task Erstellen_HinterlaesstNurDenInstaller_UndKeineKundendatenAufDerPlatte()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);

        await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, (_, ordner) =>
        {
            Assert.Empty(Directory.GetFileSystemEntries(ordner));
            return Bauen(ordner);
        });

        Assert.Equal([Path.Combine(_ausgabe, Dateiname)], Directory.GetFileSystemEntries(_ausgabe, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Erstellen_LoeschtDenZwischenstandEinesAbgestuerztenBuilds()
    {
        var rest = Directory.CreateDirectory(Path.Combine(_ausgabe, $"in-arbeit-{Guid.NewGuid():N}")).FullName;
        File.WriteAllText(Path.Combine(rest, Dateiname), "nie eingetragen");
        var fremd = Directory.CreateDirectory(Path.Combine(_ausgabe, "in-arbeit-von-hand")).FullName;
        var rechner = await TestRechner.AnmeldenAsync(_server);

        await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, (_, ordner) => Bauen(ordner));

        Assert.Equal([Path.Combine(_ausgabe, Dateiname), fremd], Directory.GetFileSystemEntries(_ausgabe).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Erstellen_KompiliertNicht_WennDieKundendatenNichtGesichertSind()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        _server.Erreichbar = false;
        var kompiliert = false;

        await Assert.ThrowsAsync<TresorException>(() => InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, (_, ordner) =>
        {
            kompiliert = true;
            return Bauen(ordner);
        }));

        Assert.False(kompiliert);
        Assert.Empty(Directory.GetFileSystemEntries(_ausgabe));
    }

    [Fact]
    public async Task Erstellen_GibtKeinenInstallerHeraus_WennDerBuildNichtEingetragenWerdenKann()
    {
        var vorher = Path.Combine(_ausgabe, Dateiname);
        File.WriteAllText(vorher, "älterer Installer");
        var rechner = await TestRechner.AnmeldenAsync(_server);

        await Assert.ThrowsAsync<TresorException>(() => InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, (_, ordner) =>
        {
            _server.Erreichbar = false;
            return Bauen(ordner);
        }));

        Assert.Equal([vorher], Directory.GetFileSystemEntries(_ausgabe));
        Assert.Equal("älterer Installer", File.ReadAllText(vorher));
    }

    [Fact]
    public async Task Erstellen_TraegtNichtsEin_WennDasKompilierenFehlschlaegt()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);

        Assert.Null(await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, (_, _) => Task.FromResult(false)));

        Assert.Empty(rechner.Speicher.Daten.Produktiv.Builds);
        Assert.Empty(Directory.GetFileSystemEntries(_ausgabe));
    }

    [Fact]
    public async Task ErneutesErstellen_VerwendetDenselbenKundenkreis()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        List<Kundenkreis> kreise = [];
        Task<bool> Merken(Kundenkreis kreis, string ordner)
        {
            kreise.Add(kreis);
            return Bauen(ordner);
        }

        await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, Merken);
        await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(kreise[0].CustomerGroupId), _ausgabe, Merken);

        Assert.Equal((kreise[0].CustomerGroupId, kreise[0].PublicKeyHex), (kreise[1].CustomerGroupId, kreise[1].PublicKeyHex));
        Assert.Equal(2, rechner.Speicher.Daten.Produktiv.Builds.Count);
    }
}
