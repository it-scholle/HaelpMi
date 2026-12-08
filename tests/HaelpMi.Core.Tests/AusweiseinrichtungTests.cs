using System.Security.AccessControl;
using System.Security.Cryptography;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Einrichtung bei Installation, Reparatur und Rollenwechsel; den echten Schlüsselspeicher prüft ci/installer-lebenszyklus.ps1.</summary>
public sealed class AusweiseinrichtungTests : IDisposable
{
    private const string Sid = "S-1-5-21-1-2-3-1001";

    private readonly string _wurzel = Directory.CreateTempSubdirectory("haelpmi-ausweise-").FullName;
    private readonly VertrauenTestUmgebung _kunde = new();
    private readonly Speicher _speicher = new();
    private readonly Guid _geraeteId = Guid.NewGuid();
    private readonly Ausweisablage _ablage;

    public AusweiseinrichtungTests()
    {
        Directory.CreateDirectory(Programm);
        _ablage = new Ausweisablage(Programm);
    }

    private string Programm => Path.Combine(_wurzel, "programm");

    private string Ausgepackt => Path.Combine(_wurzel, "tmp");

    public void Dispose() => Directory.Delete(_wurzel, recursive: true);

    private static DeploymentInfo Installation(Role rolle, VertrauenTestUmgebung kunde) => new()
    {
        CustomerGroupId = kunde.Anker.Kundengruppe,
        CustomerNumber = 10001,
        Role = rolle,
        LicensePublicKeyHex = "",
        KundenwurzelHex = Convert.ToHexString(kunde.Wurzel.Der),
    };

    private void Richte(
        Role rolle, VertrauenTestUmgebung? kunde = null, byte[]? liste = null, VertrauenTestUmgebung.Stelle? user = null, string? sid = Sid, Guid? id = null, Func<Guid>? ladeId = null)
    {
        kunde ??= _kunde;
        Directory.CreateDirectory(Ausgepackt);
        File.WriteAllBytes(Path.Combine(Ausgepackt, "vertrauensliste.bin"), liste ?? kunde.ListeBytes());
        Schreibe("beitritt-user", user ?? kunde.BeitrittUser);
        if (rolle == Role.Admin)
        {
            Schreibe("beitritt-admin", kunde.BeitrittAdmin);
        }

        new Ausweiseinrichtung(_speicher, _ablage).Richte(Installation(rolle, kunde), ladeId ?? (() => id ?? _geraeteId), Ausgepackt, rolle == Role.Admin ? sid : null);

        void Schreibe(string name, VertrauenTestUmgebung.Stelle stelle)
        {
            File.WriteAllBytes(Path.Combine(Ausgepackt, name + ".cer"), stelle.Der);
            File.WriteAllBytes(Path.Combine(Ausgepackt, name + ".p8"), stelle.Schluessel.ExportPkcs8PrivateKey());
        }
    }

    private string? Pruefe(Schluesselzweck zweck, Role rolle = Role.Admin, VertrauenTestUmgebung? kunde = null) =>
        new Eigenpruefung(_speicher, _ablage).Pruefe(zweck, Installation(rolle, kunde ?? _kunde), _geraeteId);

    private void KeineGeheimenDateien() => Assert.Empty(Directory.GetFiles(_wurzel, "*.p8", SearchOption.AllDirectories));

    [Fact]
    public void UserInstaller_RichtetNurDenGeraeteausweisEin()
    {
        Richte(Role.User);

        Assert.Null(Pruefe(Schluesselzweck.Geraet, Role.User));
        Assert.Null(_ablage.Lade(Schluesselzweck.Admin));
        Assert.Equal([Schluesselzweck.Geraet], _speicher.Schluessel.Keys);
        KeineGeheimenDateien();
    }

    [Fact]
    public void AdminInstaller_RichtetBeideAusweiseEin_UndBindetDenAdminSchluesselAnsKonto()
    {
        Richte(Role.Admin);

        Assert.Null(Pruefe(Schluesselzweck.Geraet));
        Assert.Null(Pruefe(Schluesselzweck.Admin));
        Assert.Equal(Sid, _speicher.Konten[Schluesselzweck.Admin]);
        Assert.Null(_speicher.Konten[Schluesselzweck.Geraet]);
        KeineGeheimenDateien();
    }

    [Fact]
    public void Reparatur_BehaeltSchluesselUndAusweise()
    {
        Richte(Role.Admin);
        var vorher = File.ReadAllBytes(Path.Combine(Programm, "ausweise.json"));
        Richte(Role.Admin);

        Assert.Equal(vorher, File.ReadAllBytes(Path.Combine(Programm, "ausweise.json")));
        Assert.Equal(2, _speicher.Erzeugt);
    }

    /// <summary>Deinstallation ohne „Daten entfernen“: Der Programmordner ist weg, der Schlüssel bleibt.</summary>
    [Fact]
    public void OhneAusweisdatei_NeuerAusweisFuerDenVorhandenenSchluessel()
    {
        Richte(Role.User);
        File.WriteAllText(Path.Combine(Programm, "ausweise.json"), "{ kaputt");
        Assert.Equal("Ausweis fehlt", Pruefe(Schluesselzweck.Geraet, Role.User));
        Richte(Role.User);

        Assert.Null(Pruefe(Schluesselzweck.Geraet, Role.User));
        Assert.Equal(1, _speicher.Erzeugt);
    }

    [Fact]
    public void UserUeberAdmin_EntferntAdminSchluesselUndAusweis()
    {
        Richte(Role.Admin);
        Richte(Role.User);

        Assert.Null(_ablage.Lade(Schluesselzweck.Admin));
        Assert.False(_speicher.Schluessel.ContainsKey(Schluesselzweck.Admin));
        Assert.Null(Pruefe(Schluesselzweck.Geraet, Role.User));
    }

    /// <summary>Normale Nutzer können settings.json beschädigen; den Entzug des Admin-Schlüssels dürfen sie damit nicht verhindern.</summary>
    [Fact]
    public void FehlerBeiDerGeraeteId_VerhindertWederKontowechselNochEntzug()
    {
        const string Neu = "S-1-5-21-1-2-3-1002";
        Richte(Role.Admin);

        Assert.Throws<EinrichtungsException>(() => Richte(Role.Admin, sid: Neu, ladeId: () => throw new IOException()));
        Assert.Equal(Neu, _speicher.Konten[Schluesselzweck.Admin]);
        Assert.Throws<EinrichtungsException>(() => Richte(Role.User, ladeId: () => Guid.Empty));
        Assert.False(_speicher.Schluessel.ContainsKey(Schluesselzweck.Admin));
        KeineGeheimenDateien();
    }

    [Fact]
    public void GesperrterInstaller_VerhindertDenEntzugNicht()
    {
        Richte(Role.Admin);
        var liste = _kunde.ListeBytes(nummer: 2, beitritt: [_kunde.BeitrittUser.Fingerabdruck]);

        Assert.Throws<EinrichtungsException>(() => Richte(Role.User, liste: liste));
        Assert.False(_speicher.Schluessel.ContainsKey(Schluesselzweck.Admin));
        Assert.Equal(liste, _ablage.LadeVertrauensliste());
    }

    [Fact]
    public void AndereKundengruppe_OderGeraeteId_BekommtNeueAusweise()
    {
        Richte(Role.Admin);
        Richte(Role.Admin, id: Guid.NewGuid());
        Assert.NotNull(Pruefe(Schluesselzweck.Geraet));
        var andere = new VertrauenTestUmgebung();
        Richte(Role.Admin, andere);

        Assert.Null(Pruefe(Schluesselzweck.Geraet, kunde: andere));
        Assert.Null(Pruefe(Schluesselzweck.Admin, kunde: andere));
        Assert.NotNull(Pruefe(Schluesselzweck.Admin));
    }

    [Fact]
    public void AeltererInstaller_ErsetztNeuereVertrauenslisteNicht()
    {
        var neu = _kunde.ListeBytes(nummer: 5, epoche: 2);
        Richte(Role.User, liste: neu);
        Richte(Role.User, liste: _kunde.ListeBytes(nummer: 4));

        Assert.Equal(neu, _ablage.LadeVertrauensliste());
    }

    [Fact]
    public void GesperrterBeitrittsschluessel_WirdAbgelehnt_NeuerInstallerHeilt()
    {
        Richte(Role.User);
        var liste = _kunde.ListeBytes(nummer: 2, beitritt: [_kunde.BeitrittUser.Fingerabdruck]);

        var fehler = Assert.Throws<EinrichtungsException>(() => Richte(Role.User, liste: liste));
        Assert.Contains("neuen Installer anfordern", fehler.Message);
        KeineGeheimenDateien();

        Richte(Role.User, liste: liste, user: _kunde.Zwischenstelle(Role.User));
        Assert.Null(Pruefe(Schluesselzweck.Geraet, Role.User));
        Assert.Equal(1, _speicher.Erzeugt);
    }

    [Fact]
    public void FremdeVertrauensliste_OderFalscheRolleDesBeitrittsschluessels_WirdAbgelehnt()
    {
        Assert.Throws<EinrichtungsException>(() => Richte(Role.User, liste: new VertrauenTestUmgebung(_kunde.Anker.Kundengruppe).ListeBytes()));
        Assert.Throws<EinrichtungsException>(() => Richte(Role.User, user: _kunde.BeitrittAdmin));
        Assert.Null(_ablage.Lade(Schluesselzweck.Geraet));
        KeineGeheimenDateien();
    }

    [Fact]
    public void FehlerImSchluesselspeicher_NenntLoesungsweg_UndLoeschtDieBeitrittsschluessel()
    {
        _speicher.Gesperrt = true;

        var fehler = Assert.Throws<EinrichtungsException>(() => Richte(Role.Admin));
        Assert.Contains("Bitte den Installer noch einmal ausführen", fehler.Message);
        KeineGeheimenDateien();
    }

    /// <summary>Fehlendes Recht sieht wie ein fehlender Schlüssel aus und darf nie zu einem neuen führen.</summary>
    [Fact]
    public void Eigenpruefung_MeldetGesperrtenSchluessel_UndLegtKeinenAn()
    {
        Richte(Role.User);
        _speicher.Gesperrt = true;

        Assert.NotNull(Pruefe(Schluesselzweck.Geraet, Role.User));
        Assert.Equal(1, _speicher.Erzeugt);
    }

    [Fact]
    public void Eigenpruefung_ErkenntEinenAnderenSchluessel()
    {
        Richte(Role.User);
        _speicher.Schluessel[Schluesselzweck.Geraet] = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.Contains(nameof(Ablehnungsgrund.SignaturUngueltig), Pruefe(Schluesselzweck.Geraet, Role.User));
    }

    [Fact]
    public void Zugriffsliste_AdminNurFuerDasKonto_UndNurMitEchterSid()
    {
        Assert.Equal("D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GR;;;IU)", WindowsSchluesselverwaltung.Zugriffsliste(Schluesselzweck.Geraet, null));
        Assert.Equal($"D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GR;;;{Sid})", WindowsSchluesselverwaltung.Zugriffsliste(Schluesselzweck.Admin, Sid));
        Assert.ThrowsAny<ArgumentException>(() => WindowsSchluesselverwaltung.Zugriffsliste(Schluesselzweck.Admin, "WD)(A;;GA;;;WD"));
        Assert.ThrowsAny<ArgumentException>(() => WindowsSchluesselverwaltung.Zugriffsliste(Schluesselzweck.Admin, null));
    }

    [Theory]
    [InlineData("O:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)(A;OICIIO;GA;;;CO)", true)]
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;OICI;0x1301bf;;;BU)", false)]
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;FW;;;AU)", false)]
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;GA;;;CO)", false)]
    [InlineData("O:BUD:P(A;OICI;FA;;;BA)", false)]
    public void Ordnerrechte_ErkennenSchreibrechteNormalerNutzer(string sddl, bool sicher)
    {
        var rechte = new DirectorySecurity();
        rechte.SetSecurityDescriptorSddlForm(sddl);

        Assert.Equal(sicher, Ordnerrechte.FindeSchwachstelle(rechte) is null);
    }

    private sealed class Speicher : ISchluesselverwaltung
    {
        public Dictionary<Schluesselzweck, ECDsa> Schluessel { get; } = [];

        public Dictionary<Schluesselzweck, string?> Konten { get; } = [];

        public int Erzeugt { get; private set; }

        public bool Gesperrt { get; set; }

        public ECDsa Oeffne(Schluesselzweck zweck) => !Gesperrt && Schluessel.TryGetValue(zweck, out var schluessel)
            ? ECDsa.Create(schluessel.ExportParameters(true))
            : throw new CryptographicException("Keyset does not exist");

        public void StelleBereit(Schluesselzweck zweck, string? kontoSid)
        {
            if (Gesperrt)
            {
                throw new CryptographicException("Access denied");
            }

            Konten[zweck] = kontoSid;
            if (!Schluessel.ContainsKey(zweck))
            {
                Schluessel[zweck] = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                Erzeugt++;
            }
        }

        public void Entferne(Schluesselzweck zweck) => Schluessel.Remove(zweck);
    }
}
