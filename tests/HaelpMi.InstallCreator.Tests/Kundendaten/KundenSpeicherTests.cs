using HaelpMi.InstallCreator.Controls;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public class KundenSpeicherTests
{
    private readonly TresorServer _server = new();

    [Fact]
    public async Task Aendern_ErhoehtDieRevision_UndIstAufAnderemRechnerSichtbar()
    {
        var a = await TestRechner.AnmeldenAsync(_server);
        var kreis = await a.KundeAnlegenAsync(10001, "Musterwerk");
        await a.KundeAnlegenAsync(10002, "Beispielamt");

        var b = await TestRechner.AnmeldenAsync(_server);

        Assert.Equal(2, b.Speicher.Daten.Revision);
        Assert.Equal(kreis.CustomerGroupId, b.Speicher.Daten.Produktiv.Kunden[0].CustomerGroupId);
    }

    [Fact]
    public async Task Aendern_LaedtNeu_WennEinAndererRechnerInzwischenGespeichertHat()
    {
        var a = await TestRechner.AnmeldenAsync(_server);
        await a.KundeAnlegenAsync(10001, "Musterwerk");
        var b = await TestRechner.AnmeldenAsync(_server);
        await b.KundeAnlegenAsync(10002, "Beispielamt");

        await a.KundeAnlegenAsync(10003, "Testhausen");

        Assert.Equal([10001, 10002, 10003], a.Speicher.Daten.Produktiv.Kunden.Select(k => k.Kundennummer));
        Assert.Equal(3, a.Speicher.Daten.Revision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Aendern_VerliertNichts_WennDerAndereRechnerZwischenLesenUndSchreibenSpeichert(bool nachDemHochladen)
    {
        var a = await TestRechner.AnmeldenAsync(_server);
        await a.KundeAnlegenAsync(10001, "Musterwerk");
        var b = await TestRechner.AnmeldenAsync(_server);
        if (nachDemHochladen)
        {
            a.Bw.VorAendern = () => b.KundeAnlegenAsync(10002, "Beispielamt");
        }
        else
        {
            a.Bw.VorSchreiben = () => b.KundeAnlegenAsync(10002, "Beispielamt");
        }

        await a.KundeAnlegenAsync(10003, "Testhausen");

        Assert.Equal([10001, 10002, 10003], a.Speicher.Daten.Produktiv.Kunden.Select(k => k.Kundennummer).Order());
    }

    [Fact]
    public async Task Aendern_GibtNieDenKundenkreisEinesFremdenKundenZurueck()
    {
        var a = await TestRechner.AnmeldenAsync(_server);
        await a.KundeAnlegenAsync(10001, "Musterwerk");
        var b = await TestRechner.AnmeldenAsync(_server);
        await b.KundeAnlegenAsync(10002, "Beispielamt");

        var ex = await Assert.ThrowsAsync<TresorException>(() => a.KundeAnlegenAsync(10002, "Testhausen"));

        Assert.Contains("inzwischen", ex.Message);
    }

    [Fact]
    public async Task Aendern_LaesstDenStandUnveraendert_WennVaultwardenNichtErreichbarIst()
    {
        var a = await TestRechner.AnmeldenAsync(_server);
        await a.KundeAnlegenAsync(10001, "Musterwerk");
        _server.Erreichbar = false;

        var ex = await Assert.ThrowsAsync<TresorException>(() => a.KundeAnlegenAsync(10002, "Beispielamt"));

        Assert.Contains("nicht erreichbar", ex.Message);
        Assert.Single(a.Speicher.Daten.Produktiv.Kunden);
        Assert.Equal(1, a.Speicher.Daten.Revision);
    }

    [Fact]
    public async Task Aendern_LegtKeinenNeuenEintragAn_WennDerVorhandeneGeloeschtWurde()
    {
        var a = await TestRechner.AnmeldenAsync(_server);
        await a.KundeAnlegenAsync(10001, "Musterwerk");
        _server.Eintraege.Clear();

        await Assert.ThrowsAsync<TresorException>(() => a.KundeAnlegenAsync(10002, "Beispielamt"));

        Assert.Empty(_server.Eintraege);
        await Assert.ThrowsAsync<TresorException>(() => a.Speicher.LadenAsync());
        Assert.Single(a.Speicher.Daten.Produktiv.Kunden);
    }

    [Fact]
    public async Task Aendern_LegtOhneBestaetigungKeinenErstenEintragAn()
    {
        var speicher = new KundenSpeicher((await TestRechner.AnmeldenAsync(_server)).Tresor);
        await speicher.LadenAsync();

        Assert.False(speicher.EintragVorhanden);
        await Assert.ThrowsAsync<TresorException>(() => speicher.AendernAsync(_ => true));
        Assert.Empty(_server.Eintraege);
    }

    [Fact]
    public async Task Aendern_GibtNachMehrerenKonfliktenAuf()
    {
        var tresor = new ImmerKonflikt();

        var speicher = new KundenSpeicher(tresor);
        speicher.NeuanlageErlauben();

        await Assert.ThrowsAsync<TresorKonfliktException>(() => speicher.AendernAsync(_ => true));

        Assert.Equal(3, tresor.Versuche);
    }

    [Fact]
    public void KundenkreisSichern_VerwendetKreisUndSchluesselEinesBekanntenKundenWeiter()
    {
        var daten = new KundenDaten();
        var erster = daten.KundenkreisSichern(false, 10001, "Musterwerk", null, DateTime.Now);

        var zweiter = daten.KundenkreisSichern(false, 10001, "Anderer Name", erster.CustomerGroupId, DateTime.Now);

        Assert.Equal((erster.CustomerGroupId, erster.PublicKeyHex), (zweiter.CustomerGroupId, zweiter.PublicKeyHex));
        Assert.Equal("Musterwerk", zweiter.Kundenname);
        Assert.Single(daten.Produktiv.Kunden);
        Assert.Single(daten.Produktiv.Schluesselpaare);
    }

    [Fact]
    public void KundenkreisSichern_TrenntTestUndProduktiv()
    {
        var daten = new KundenDaten();
        var produktiv = daten.KundenkreisSichern(false, 1, "Musterwerk", null, DateTime.Now);
        var test = daten.KundenkreisSichern(true, 1, "TG1", null, DateTime.Now);

        Assert.NotEqual(produktiv.CustomerGroupId, test.CustomerGroupId);
        Assert.Null(daten.Test.Schluesselpaar(produktiv.CustomerGroupId));
        Assert.Null(daten.Produktiv.Schluesselpaar(test.CustomerGroupId));
    }

    [Fact]
    public void NaechsteNummer_BeginntJeReiheGetrennt_UndZaehltWeiter()
    {
        var daten = new KundenDaten();
        Assert.Equal((10001, 1), (daten.Produktiv.NaechsteNummer(), daten.Test.NaechsteNummer()));

        daten.KundenkreisSichern(false, 10005, "Musterwerk", null, DateTime.Now);

        Assert.Equal((10006, 1), (daten.Produktiv.NaechsteNummer(), daten.Test.NaechsteNummer()));
        Assert.Equal("T0001", KundenDaten.NummerAnzeigen(1, istTest: true));
    }

    [Fact]
    public void BuildEintragen_VerweistAufDieNeuesteLizenz_UndTraegtNichtsDoppeltEin()
    {
        var daten = new KundenDaten();
        var kreis = daten.KundenkreisSichern(false, 10001, "Musterwerk", null, DateTime.Now);
        var alt = new LicenseRegistryEntry(Guid.NewGuid(), kreis.CustomerGroupId, LicenseTier.S, 25, new DateTime(2026, 1, 1), new DateTime(2027, 1, 1), "alt");
        var neu = alt with { LizenzId = Guid.NewGuid(), ErstelltAm = new DateTime(2026, 6, 1) };
        daten.LizenzEintragen(false, neu);
        daten.LizenzEintragen(false, alt);
        daten.LizenzEintragen(false, alt);

        var datum = new DateTime(2026, 7, 1);
        daten.BuildEintragen(false, kreis, "1.0.0", datum);
        daten.BuildEintragen(false, kreis, "1.0.0", datum);

        Assert.Equal(2, daten.Produktiv.Lizenzen.Count);
        Assert.Equal(new InstallerBuild(kreis.CustomerGroupId, "1.0.0", datum, neu.LizenzId), Assert.Single(daten.Produktiv.Builds));
    }

    [Theory]
    [InlineData("""{"Version":3,"Produktiv":{},"Test":{}}""", "neuere Format 3")]
    [InlineData("""{"Version":1,"Produktiv":null,"Test":{}}""", "beschädigt")]
    [InlineData("""{"Version":1,"Produktiv":{"Kunden":null},"Test":{}}""", "beschädigt")]
    [InlineData("""{"Version":0,"Produktiv":{},"Test":{}}""", "beschädigt")]
    [InlineData("""{"Version":2,"Produktiv":{"Vertrauen":null},"Test":{}}""", "beschädigt")]
    [InlineData("""{"Version":2,"Produktiv":{"Vertrauen":[null]},"Test":{}}""", "beschädigt")]
    [InlineData("""{"Version":2,"Produktiv":{"Vertrauen":[{"Wurzel":null}]},"Test":{}}""", "beschädigt")]
    [InlineData("""{"Geheim":""", "beschädigt")]
    [InlineData("", "beschädigt")]
    public void AusJson_LehntUnlesbareStaendeAb_OhneInhaltPreiszugeben(string json, string erwartet)
    {
        var ex = Assert.Throws<TresorException>(() => KundenDaten.AusJson(json));

        Assert.Contains(erwartet, ex.Message);
        Assert.Null(ex.InnerException);
    }

    private sealed class ImmerKonflikt : IKundenTresor
    {
        public int Versuche { get; private set; }

        public Task<KundenDaten?> LadenAsync() => Task.FromResult<KundenDaten?>(new KundenDaten());

        public Task SpeichernAsync(KundenDaten daten, Guid? erwarteteSchreibId)
        {
            Versuche++;
            throw new TresorKonfliktException();
        }
    }
}
