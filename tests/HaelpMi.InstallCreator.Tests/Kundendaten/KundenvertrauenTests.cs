using System.Security.Cryptography;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

/// <summary>Was der InstallCreator erzeugt, muss der Vertrauenskern der Geräte (HaelpMi.Core) annehmen.</summary>
public class KundenvertrauenTests
{
    private readonly Guid _gruppe = Guid.NewGuid();

    private Kundenvertrauen Neu() => Kundenvertrauen.Erzeugen(_gruppe, DateTime.Now);

    [Fact]
    public void Vertrauensliste_GiltFuerDieseKundengruppe_MitNummerUndEpocheEins()
    {
        var daten = Neu().FuerInstaller();

        var liste = Vertrauensliste.Pruefe(daten.Vertrauensliste, Vertrauensanker.Lade(_gruppe, daten.Kundenwurzel), bekannt: null);

        Assert.Null(liste.Grund);
        Assert.Equal((1, 1), (liste.Wert!.Nummer, liste.Wert.Epoche));
        var fremd = Vertrauensanker.Lade(Guid.NewGuid(), daten.Kundenwurzel);
        Assert.NotNull(Vertrauensliste.Pruefe(daten.Vertrauensliste, fremd, bekannt: null).Grund);
    }

    /// <summary>Ein Ausweis des User-Beitrittsschlüssels darf nie eine Konfiguration signieren.</summary>
    [Theory]
    [InlineData(Role.Admin, UmschlagArt.Konfiguration, UmschlagArt.Updatemeldung)]
    [InlineData(Role.User, UmschlagArt.Updatemeldung, UmschlagArt.Konfiguration)]
    public void Beitrittsschluessel_StelltNurAusweiseSeinerRolleAus(Role rolle, UmschlagArt erlaubt, UmschlagArt verboten)
    {
        var daten = Neu().FuerInstaller();
        var anker = Vertrauensanker.Lade(_gruppe, daten.Kundenwurzel);
        var beitritt = rolle == Role.Admin ? daten.Admin : daten.User;
        using var beitrittsschluessel = ECDsa.Create();
        beitrittsschluessel.ImportPkcs8PrivateKey(beitritt.Privat, out _);
        using var geraet = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        var ausweis = AusweisAussteller.StelleAus(anker, beitritt.Zertifikat, beitrittsschluessel, geraet, Guid.NewGuid());
        var ersteller = new UmschlagErsteller(anker, new Ablage(geraet));

        Assert.NotEmpty(ersteller.Erstelle(erlaubt, "{}"u8, ausweis));
        Assert.Throws<CryptographicException>(() => ersteller.Erstelle(verboten, "{}"u8, ausweis));
    }

    [Fact]
    public void JederKunde_BekommtEigeneSchluessel()
    {
        var a = Neu();
        var b = Neu();

        Assert.Equal(6, new[] { a.Wurzel, a.BeitrittUser, a.BeitrittAdmin, b.Wurzel, b.BeitrittUser, b.BeitrittAdmin }
            .Select(s => s.Privat).Distinct().Count());
    }

    public static TheoryData<string> Schaeden => ["vertauscht", "fremdeWurzel", "fremderSchluessel", "fremdeListe", "andereGruppe", "kurzeListe", "keinBase64"];

    [Theory]
    [MemberData(nameof(Schaeden))]
    public void FuerInstaller_LehntUnpassendeSchluesselAb_OhneInhaltPreiszugeben(string schaden)
    {
        var gut = Neu();
        var fremd = Neu();
        var kaputt = schaden switch
        {
            "vertauscht" => gut with { BeitrittUser = gut.BeitrittAdmin, BeitrittAdmin = gut.BeitrittUser },
            "fremdeWurzel" => gut with { Wurzel = fremd.Wurzel },
            "fremderSchluessel" => gut with { BeitrittUser = gut.BeitrittUser with { Privat = fremd.BeitrittUser.Privat } },
            "fremdeListe" => gut with { Vertrauensliste = fremd.Vertrauensliste },
            "andereGruppe" => gut with { CustomerGroupId = Guid.NewGuid() },
            "kurzeListe" => gut with { Vertrauensliste = "AAAA" },
            _ => gut with { Wurzel = gut.Wurzel with { Privat = "kein Base64!" } },
        };

        var ex = Assert.Throws<TresorException>(kaputt.FuerInstaller);

        Assert.Contains("beschädigt", ex.Message);
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public void Textausgaben_EnthaltenKeinenSchluessel()
    {
        var daten = new KundenDaten();
        var kreis = daten.KundenkreisSichern(false, 10001, "Musterwerk", null, DateTime.Now);
        var vertrauen = Assert.Single(daten.Produktiv.Vertrauen);

        var text = $"{vertrauen} {vertrauen.Wurzel} {kreis} {kreis.Beitritt} {kreis.Beitritt.Admin}";

        Assert.All([vertrauen.Wurzel, vertrauen.BeitrittUser, vertrauen.BeitrittAdmin], s => Assert.DoesNotContain(s.Privat, text));
    }

    private sealed class Ablage(ECDsa schluessel) : ISchluesselablage
    {
        public ECDsa Oeffne(Schluesselzweck zweck) => ECDsa.Create(schluessel.ExportParameters(includePrivateParameters: true));
    }
}
