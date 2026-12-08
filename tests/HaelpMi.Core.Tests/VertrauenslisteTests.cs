using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

public class VertrauenslisteTests
{
    private const string Leer = "\"gesperrteAusweise\":[],\"gesperrteBeitrittsschluessel\":[],\"gueltigeAdminAusweise\":[]";

    private readonly VertrauenTestUmgebung _kunde = new();

    private Ablehnungsgrund? Lies(string json) => Vertrauensliste.Pruefe(_kunde.ListeRoh(json), _kunde.Anker, null).Grund;

    private Geraeteverzeichnis Verzeichnis(TestGeraet admin, Vertrauensliste liste, params TestGeraet[] geraete)
    {
        var umschlag = UmschlagPruefer.Pruefe(_kunde.Signiere(UmschlagArt.Konfiguration, admin), UmschlagArt.Konfiguration, liste, null);
        Assert.Null(umschlag.Grund);
        return new Geraeteverzeichnis(umschlag.Wert!, geraete.ToDictionary(g => g.Id, g => g.Fingerabdruck));
    }

    private Pruefergebnis<GepruefterUmschlag> Meldung(TestGeraet geraet, Vertrauensliste liste, Geraeteverzeichnis? verzeichnis) =>
        UmschlagPruefer.Pruefe(_kunde.Signiere(UmschlagArt.Updatemeldung, geraet), UmschlagArt.Updatemeldung, liste, verzeichnis);

    [Fact]
    public void NurDieKundenwurzelDarfSignieren()
    {
        var admin = _kunde.Geraet(Role.Admin);
        const string json = "{\"nummer\":1,\"epoche\":1," + Leer + "}";
        Assert.Null(Lies(json));

        byte[][] gefaelscht =
        [
            _kunde.SigniereRoh(UmschlagArt.Vertrauensliste, admin.Schluessel, null, json),
            _kunde.SigniereRoh(UmschlagArt.Vertrauensliste, _kunde.BeitrittAdmin.Schluessel, null, json),
            new VertrauenTestUmgebung(_kunde.Anker.Kundengruppe).ListeRoh(json),
        ];
        Assert.All(gefaelscht, b => Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Vertrauensliste.Pruefe(b, _kunde.Anker, null).Grund));
        Assert.Equal(
            Ablehnungsgrund.FalscheRolle,
            Vertrauensliste.Pruefe(_kunde.SigniereRoh(UmschlagArt.Vertrauensliste, admin.Schluessel, admin.Ausweis, json), _kunde.Anker, null).Grund);
        Assert.Throws<ArgumentException>(() => _kunde.Signiere(UmschlagArt.Vertrauensliste, admin, json));
    }

    [Fact]
    public void ListeEinerAnderenKundengruppe_WirdAbgelehnt()
    {
        var bytes = _kunde.SigniereRoh(UmschlagArt.Vertrauensliste, _kunde.Wurzel.Schluessel, null, "{}", Guid.NewGuid());

        Assert.Equal(Ablehnungsgrund.FalscheKundengruppe, Vertrauensliste.Pruefe(bytes, _kunde.Anker, null).Grund);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"nummer\":1,\"epoche\":1}")]
    [InlineData("{\"epoche\":1," + Leer + "}")]
    [InlineData("{\"nummer\":0,\"epoche\":1," + Leer + "}")]
    [InlineData("{\"nummer\":1,\"epoche\":-1," + Leer + "}")]
    [InlineData("{\"nummer\":1,\"nummer\":2,\"epoche\":1," + Leer + "}")]
    [InlineData("{\"nummer\":99999999999999999999,\"epoche\":1," + Leer + "}")]
    [InlineData("{\"nummer\":1,\"epoche\":1,\"pflicht\":null," + Leer + "}")]
    [InlineData("{\"nummer\":1,\"epoche\":1,\"gesperrteAusweise\":null,\"gesperrteBeitrittsschluessel\":[],\"gueltigeAdminAusweise\":[]}")]
    [InlineData("{\"nummer\":1,\"epoche\":1,\"gesperrteAusweise\":[null],\"gesperrteBeitrittsschluessel\":[],\"gueltigeAdminAusweise\":[]}")]
    [InlineData("{\"nummer\":1,\"epoche\":1,\"gesperrteAusweise\":[\"abc\"],\"gesperrteBeitrittsschluessel\":[],\"gueltigeAdminAusweise\":[]}")]
    public void UngueltigerInhalt_WirdAuchMitEchterSignaturAbgelehnt(string json) => Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Lies(json));

    [Fact]
    public void UnbekanntePflichtangabe_WirdAbgelehnt_FreiwilligeIgnoriert()
    {
        Assert.Null(Lies("{\"nummer\":1,\"epoche\":1,\"neu\":{\"a\":1}," + Leer + "}"));
        Assert.Equal(Ablehnungsgrund.UnbekanntePflichtangabe, Lies("{\"nummer\":1,\"epoche\":1,\"neu\":{\"a\":1},\"pflicht\":[\"neu\"]," + Leer + "}"));
    }

    [Fact]
    public void NurEineHoehereNummerErsetztDieBekannteListe()
    {
        var bekannt = _kunde.Liste(nummer: 5, epoche: 3);
        Pruefergebnis<Vertrauensliste> Pruefe(byte[] bytes) => Vertrauensliste.Pruefe(bytes, _kunde.Anker, bekannt);

        Assert.Equal(6, Pruefe(_kunde.ListeBytes(nummer: 6, epoche: 3)).Wert!.Nummer);
        Assert.Equal(4, Pruefe(_kunde.ListeBytes(nummer: 6, epoche: 4)).Wert!.Epoche);
        Assert.Same(bekannt, Pruefe(_kunde.ListeBytes(nummer: 5, epoche: 3)).Wert);
        Assert.Equal(Ablehnungsgrund.Veraltet, Pruefe(_kunde.ListeBytes(nummer: 4, epoche: 9)).Grund);
        Assert.Equal(Ablehnungsgrund.Widerspruch, Pruefe(_kunde.ListeBytes(nummer: 5, epoche: 4)).Grund);
        Assert.Equal(Ablehnungsgrund.EpocheVeraltet, Pruefe(_kunde.ListeBytes(nummer: 6, epoche: 2)).Grund);
    }

    [Fact]
    public void NeuGeladenerGleicherAnker_PasstZurBekanntenListe_EinAndererNicht()
    {
        var bekannt = _kunde.Liste();
        var neu = _kunde.ListeBytes(nummer: 2);

        Assert.Equal(2, Vertrauensliste.Pruefe(neu, Vertrauensanker.Lade(_kunde.Anker.Kundengruppe, _kunde.Wurzel.Der), bekannt).Wert!.Nummer);
        Assert.Throws<ArgumentException>(() => Vertrauensliste.Pruefe(neu, new VertrauenTestUmgebung(_kunde.Anker.Kundengruppe).Anker, bekannt));
    }

    [Fact]
    public void GesperrterBeitrittAdmin_NurVonDerWurzelGenannteAdminsBleiben()
    {
        var bleibt = _kunde.Geraet(Role.Admin);
        var angreifer = _kunde.Geraet(Role.Admin);
        var liste = _kunde.Liste(beitritt: [_kunde.BeitrittAdmin.Fingerabdruck], admins: [bleibt.Fingerabdruck]);
        Ablehnungsgrund? Grund(TestGeraet g, Geraeteverzeichnis? v = null) =>
            UmschlagPruefer.Pruefe(_kunde.Signiere(UmschlagArt.Freigabe, g), UmschlagArt.Freigabe, liste, v).Grund;

        Assert.Null(Grund(bleibt));
        Assert.Equal(Ablehnungsgrund.AusstellerGesperrt, Grund(angreifer));

        // Weder das eigene Verzeichnis noch das eines gültigen Admins macht ihn wieder zum Admin.
        Assert.Equal(Ablehnungsgrund.AusstellerGesperrt, Grund(angreifer, Verzeichnis(angreifer, _kunde.Liste(), angreifer)));
        Assert.Equal(Ablehnungsgrund.AusstellerGesperrt, Grund(angreifer, Verzeichnis(bleibt, liste, angreifer)));

        var neuerBeitritt = _kunde.Zwischenstelle(Role.Admin);
        Assert.Null(Grund(_kunde.Geraet(Role.Admin, beitritt: neuerBeitritt)));
    }

    [Fact]
    public void EinzelsperreGehtVorAusnahmeUndVerzeichnis()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var gesperrterAdmin = _kunde.Geraet(Role.Admin);
        var user = _kunde.Geraet(Role.User);
        var liste = _kunde.Liste(ausweise: [gesperrterAdmin.Fingerabdruck, user.Fingerabdruck], admins: [gesperrterAdmin.Fingerabdruck]);

        Assert.Equal(
            Ablehnungsgrund.AusweisGesperrt,
            UmschlagPruefer.Pruefe(_kunde.Signiere(UmschlagArt.Freigabe, gesperrterAdmin), UmschlagArt.Freigabe, liste, null).Grund);
        Assert.Equal(Ablehnungsgrund.AusweisGesperrt, Meldung(user, liste, Verzeichnis(admin, liste, user)).Grund);
    }

    [Fact]
    public void GesperrterBeitrittUser_NurVonGueltigemAdminBestaetigteGeraeteBleiben()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var bestaetigt = _kunde.Geraet(Role.User);
        var unbekannt = _kunde.Geraet(Role.User);
        var liste = _kunde.Liste(beitritt: [_kunde.BeitrittUser.Fingerabdruck]);
        var verzeichnis = Verzeichnis(admin, liste, bestaetigt);

        Assert.True(Meldung(bestaetigt, liste, verzeichnis).Wert!.Bestaetigt);
        Assert.Equal(Ablehnungsgrund.AusstellerGesperrt, Meldung(bestaetigt, liste, null).Grund);
        Assert.Equal(Ablehnungsgrund.AusstellerGesperrt, Meldung(unbekannt, liste, verzeichnis).Grund);
    }

    [Fact]
    public void VerzeichnisEinesGesperrtenAdmins_ZaehltNicht()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var user = _kunde.Geraet(Role.User);
        var vorher = _kunde.Liste();
        var verzeichnis = Verzeichnis(admin, vorher, user);
        Assert.True(Meldung(user, vorher, verzeichnis).Wert!.Bestaetigt);

        var nachher = _kunde.Liste(nummer: 2, epoche: 2, ausweise: [admin.Fingerabdruck], beitritt: [_kunde.BeitrittUser.Fingerabdruck]);
        Assert.Equal(Ablehnungsgrund.AusstellerGesperrt, Meldung(user, nachher, verzeichnis).Grund);
    }

    [Fact]
    public void FremderAusweisFuerBekannteGeraeteId_WirdAbgelehnt()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var echt = _kunde.Geraet(Role.User);
        var nachgemacht = _kunde.Geraet(Role.User, echt.Id);
        var liste = _kunde.Liste();
        var verzeichnis = Verzeichnis(admin, liste, echt);

        Assert.True(Meldung(echt, liste, verzeichnis).Wert!.Bestaetigt);
        Assert.Equal(Ablehnungsgrund.AndererSchluesselImVerzeichnis, Meldung(nachgemacht, liste, verzeichnis).Grund);

        // Neue Geräte gelten, aber als nicht bestätigt.
        Assert.False(Meldung(_kunde.Geraet(Role.User), liste, verzeichnis).Wert!.Bestaetigt);
    }

    [Fact]
    public void SperreDesAdmins_MachtNachgemachtenAusweisNichtGueltig()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var echt = _kunde.Geraet(Role.User);
        var nachgemacht = _kunde.Geraet(Role.User, echt.Id);
        var verzeichnis = Verzeichnis(admin, _kunde.Liste(), echt);

        var nachher = _kunde.Liste(nummer: 2, epoche: 2, ausweise: [admin.Fingerabdruck]);

        Assert.Equal(Ablehnungsgrund.AndererSchluesselImVerzeichnis, Meldung(nachgemacht, nachher, verzeichnis).Grund);
        Assert.False(Meldung(echt, nachher, verzeichnis).Wert!.Bestaetigt);
    }

    [Fact]
    public void VerzeichnisEinerAnderenKundengruppe_IstEinProgrammfehler()
    {
        var andere = new VertrauenslisteTests();
        var user = _kunde.Geraet(Role.User);
        var verzeichnis = andere.Verzeichnis(andere._kunde.Geraet(Role.Admin), andere._kunde.Liste(), user);

        Assert.Throws<ArgumentException>(() => Meldung(user, _kunde.Liste(), verzeichnis));
    }

    [Fact]
    public void Verzeichnis_NurAusEinerKonfiguration()
    {
        var liste = _kunde.Liste();
        var freigabe = UmschlagPruefer.Pruefe(_kunde.Signiere(UmschlagArt.Freigabe, _kunde.Geraet(Role.Admin)), UmschlagArt.Freigabe, liste, null).Wert!;

        Assert.Throws<ArgumentException>(() => new Geraeteverzeichnis(freigabe, new Dictionary<Guid, Fingerabdruck>()));
    }

    [Fact]
    public void LetzteKonfigurationEinesGesperrtenAdmins_BleibtInBetrieb_WirdAberNichtMehrEmpfangen()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var bytes = _kunde.Signiere(UmschlagArt.Konfiguration, admin);
        Assert.False(UmschlagPruefer.PruefeGespeicherteKonfiguration(bytes, _kunde.Liste()).Wert!.UnterzeichnerGesperrt);

        Vertrauensliste[] sperren =
        [
            _kunde.Liste(ausweise: [admin.Fingerabdruck]),
            _kunde.Liste(beitritt: [_kunde.BeitrittAdmin.Fingerabdruck]),
        ];
        Assert.All(sperren, liste =>
        {
            Assert.True(UmschlagPruefer.PruefeGespeicherteKonfiguration(bytes, liste).Wert!.UnterzeichnerGesperrt);
            Assert.NotNull(UmschlagPruefer.Pruefe(bytes, UmschlagArt.Konfiguration, liste, null).Grund);
        });
    }

    [Fact]
    public void GespeicherteKonfiguration_VeraendertOderVomUser_WirdAbgelehnt()
    {
        var user = _kunde.Geraet(Role.User);
        var veraendert = _kunde.Signiere(UmschlagArt.Konfiguration, _kunde.Geraet(Role.Admin));
        veraendert[^1] ^= 1;

        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, UmschlagPruefer.PruefeGespeicherteKonfiguration(veraendert, _kunde.Liste()).Grund);
        Assert.Equal(
            Ablehnungsgrund.FalscheRolle,
            UmschlagPruefer.PruefeGespeicherteKonfiguration(
                _kunde.SigniereRoh(UmschlagArt.Konfiguration, user.Schluessel, user.Ausweis), _kunde.Liste()).Grund);
    }
}
