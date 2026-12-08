using System.IO;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public sealed class InstallerAblaufTests : IDisposable
{
    private const string Dateiname = "HaelpMi-Setup-Admin.exe";

    private readonly string _ausgabe = Directory.CreateTempSubdirectory("haelpmi-ausgabe-").FullName;
    private readonly string _temp = Directory.CreateTempSubdirectory("haelpmi-bautemp-").FullName;
    private readonly TresorServer _server = new();

    public void Dispose()
    {
        Directory.Delete(_ausgabe, recursive: true);
        Directory.Delete(_temp, recursive: true);
    }

    private Task<FertigerInstaller?> ErstellenAsync(
        TestRechner rechner, InstallerAuftrag auftrag, Func<Kundenkreis, string, Task<bool>> kompilieren) =>
        InstallerAblauf.ErstellenAsync(rechner.Speicher, auftrag, _ausgabe, _temp,
            _ => Task.FromResult(true), (kreis, _, ordner) => kompilieren(kreis, ordner));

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

        var fertig = await ErstellenAsync(rechner, Auftrag(), async (kreis, ordner) =>
        {
            beimKompilieren = (await TestRechner.AnmeldenAsync(_server)).Speicher.Daten;
            Assert.Equal(kreis.PublicKeyHex, beimKompilieren.Produktiv.Schluesselpaar(kreis.CustomerGroupId)!.PublicKeyHex);
            return await Bauen(ordner);
        });

        Assert.Empty(beimKompilieren!.Produktiv.Builds);
        Assert.Equal("1.0.0", Assert.Single((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Builds).Version);
        Assert.Equal(Path.Combine(_ausgabe, Dateiname), fertig!.Pfad);
    }

    [Fact]
    public async Task Erstellen_HinterlaesstNurDenInstaller_UndKeineKundendatenAufDerPlatte()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);

        await ErstellenAsync(rechner, Auftrag(), (_, ordner) =>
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

        await ErstellenAsync(rechner, Auftrag(), (_, ordner) => Bauen(ordner));

        Assert.Equal([Path.Combine(_ausgabe, Dateiname), fremd], Directory.GetFileSystemEntries(_ausgabe).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Erstellen_KompiliertNicht_WennDieKundendatenNichtGesichertSind()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        _server.Erreichbar = false;
        var kompiliert = false;

        await Assert.ThrowsAsync<TresorException>(() => ErstellenAsync(rechner, Auftrag(), (_, ordner) =>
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

        await Assert.ThrowsAsync<TresorException>(() => ErstellenAsync(rechner, Auftrag(), (_, ordner) =>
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

        Assert.Null(await ErstellenAsync(rechner, Auftrag(), (_, _) => Task.FromResult(false)));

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

        await ErstellenAsync(rechner, Auftrag(), Merken);
        await ErstellenAsync(rechner, Auftrag(kreise[0].CustomerGroupId), Merken);

        Assert.Equal((kreise[0].CustomerGroupId, kreise[0].PublicKeyHex), (kreise[1].CustomerGroupId, kreise[1].PublicKeyHex));
        Assert.Equal(2, rechner.Speicher.Daten.Produktiv.Builds.Count);
    }

    [Fact]
    public async Task Erstellen_LegtSchluesselErstZumKompilierenAb_UndGibtDasPasswortDieserDateiHeraus()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        string? beimKompilieren = null;

        var fertig = await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, _temp,
            _ =>
            {
                Assert.Empty(Directory.GetFileSystemEntries(_temp));
                return Task.FromResult(true);
            },
            (_, bau, ordner) =>
            {
                beimKompilieren = File.ReadAllText(Path.Combine(bau.Admin, Baudaten.PasswortDatei));
                return Bauen(ordner);
            });

        Assert.Equal(beimKompilieren, fertig!.Passwort);
        Assert.Equal(20, fertig.Passwort.Length);
        Assert.DoesNotContain(fertig.Passwort, fertig.ToString());
        Assert.DoesNotContain(fertig.Passwort, rechner.Speicher.Daten.AlsJson());
        Assert.Empty(Directory.GetFileSystemEntries(_temp));
    }

    [Fact]
    public async Task Erstellen_KompiliertNicht_WennDieVorbereitungFehlschlaegt()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        var kompiliert = false;

        var fertig = await InstallerAblauf.ErstellenAsync(rechner.Speicher, Auftrag(), _ausgabe, _temp,
            _ => Task.FromResult(false),
            (_, _, ordner) =>
            {
                kompiliert = true;
                return Bauen(ordner);
            });

        Assert.Null(fertig);
        Assert.False(kompiliert);
        Assert.Empty(Directory.GetFileSystemEntries(_temp));
    }

    /// <summary>Etwa eine Rücksicherung von Vaultwarden: Der nächste Build bekäme eine andere Kundenwurzel.</summary>
    [Fact]
    public async Task Erstellen_GibtNichtsHeraus_WennDieSchluesselInzwischenNichtMehrImTresorStehen()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        var anderer = await TestRechner.AnmeldenAsync(_server);

        await Assert.ThrowsAsync<TresorException>(() => ErstellenAsync(rechner, Auftrag(), async (_, ordner) =>
        {
            await anderer.Speicher.LadenAsync();
            await anderer.Speicher.AendernAsync(d =>
            {
                d.Produktiv.Vertrauen.Clear();
                return true;
            });
            return await Bauen(ordner);
        }));

        Assert.Empty(Directory.GetFileSystemEntries(_ausgabe));
        Assert.Empty((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Builds);
    }

    [Fact]
    public async Task ZweiRechner_ErzeugenFuerEinenBestandskundenNurEineKundenwurzel()
    {
        var a = await TestRechner.AnmeldenAsync(_server);
        var kunde = await a.KundeAnlegenAsync(10001, "Musterwerk");
        await a.Speicher.AendernAsync(d =>
        {
            d.Produktiv.Vertrauen.Clear();
            return true;
        });
        var b = await TestRechner.AnmeldenAsync(_server);
        Task<Kundenkreis> Sichern(TestRechner rechner) => rechner.Speicher.AendernAsync(
            d => d.KundenkreisSichern(false, 10001, "Musterwerk", kunde.CustomerGroupId, DateTime.Now));
        Kundenkreis? vonB = null;
        a.Bw.VorAendern = async () => vonB = await Sichern(b);

        var vonA = await Sichern(a);

        Assert.Equal(vonB!.Beitritt.Kundenwurzel, vonA.Beitritt.Kundenwurzel);
        Assert.Equal(vonB.Beitritt.Admin.Privat, vonA.Beitritt.Admin.Privat);
        Assert.Single((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Vertrauen);
    }
}
