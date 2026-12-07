using System.IO;
using System.Text.Json;
using HaelpMi.InstallCreator.Controls;
using HaelpMi.InstallCreator.Kundendaten;
using HaelpMi.InstallCreator.Licensing;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

/// <summary>Alle Kunden, Lizenzen und Schlüssel sind erfunden und entstehen erst im Test.</summary>
public sealed class AltdatenImportTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("haelpmi-altdaten-").FullName;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private static CustomerRegistryEntry Kunde(int nummer, string name, int jahr = 2026) =>
        new(nummer, Guid.NewGuid(), name, new DateTime(jahr, 1, 2, 3, 4, 5, DateTimeKind.Local), null);

    private static LicenseRegistryEntry Lizenz(Guid kreis) =>
        new(Guid.NewGuid(), kreis, LicenseTier.M, 75, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2027, 2, 1), "HAELPMI1.erfunden");

    private static LicenseKeyPairEntry Schluessel(Guid kreis)
    {
        var (privat, oeffentlich) = LicenseFileSigner.GenerateKeyPair();
        return new LicenseKeyPairEntry(kreis, Convert.ToBase64String(privat), oeffentlich, new DateTime(2026, 1, 2));
    }

    private void Schreiben<T>(string name, params T[] eintraege) =>
        File.WriteAllText(Path.Combine(_ordner, name), JsonSerializer.Serialize(eintraege));

    private (CustomerRegistryEntry Kunde, CustomerRegistryEntry Test) VollstaendigenBestandSchreiben()
    {
        var kunde = Kunde(10007, "Musterwerk");
        var test = Kunde(3, "TG0.46.1");
        Schreiben(Altdaten.KundenDatei, kunde);
        Schreiben(Altdaten.TestKundenDatei, test);
        Schreiben(Altdaten.LizenzenDatei, Lizenz(kunde.CustomerGroupId), Lizenz(test.CustomerGroupId));
        Schreiben(Altdaten.SchluesselDatei, Schluessel(kunde.CustomerGroupId), Schluessel(test.CustomerGroupId));
        return (kunde, test);
    }

    [Fact]
    public void Vorschau_ZaehltAlles_UndTrenntTestVonProduktiv()
    {
        var (kunde, test) = VollstaendigenBestandSchreiben();
        var ziel = new KundenDaten();

        var ergebnis = AltdatenImport.Zusammenfuehren(Altdaten.Lesen(_ordner), ziel);

        Assert.Equal((1, 1, 2, 2), (ergebnis.NeueKunden, ergebnis.NeueTestKunden, ergebnis.NeueLizenzen, ergebnis.NeueSchluesselpaare));
        Assert.Empty(ergebnis.Warnungen);
        Assert.Equal(10008, ergebnis.NaechsteKundennummer);
        Assert.Equal(4, ziel.Test.NaechsteNummer());
        Assert.Equal(kunde, Assert.Single(ziel.Produktiv.Kunden));
        Assert.Equal(kunde.CustomerGroupId, Assert.Single(ziel.Produktiv.Lizenzen).CustomerGroupId);
        Assert.Equal(test.CustomerGroupId, Assert.Single(ziel.Test.Lizenzen).CustomerGroupId);
        Assert.Equal(test.CustomerGroupId, Assert.Single(ziel.Test.Schluesselpaare).CustomerGroupId);
        Assert.Empty(ziel.Produktiv.Builds);
    }

    [Fact]
    public void Vorschau_WarntVorLuecken()
    {
        var ohneSchluessel = Kunde(10001, "Beispielamt");
        Schreiben(Altdaten.KundenDatei, ohneSchluessel);
        Schreiben(Altdaten.LizenzenDatei, Lizenz(Guid.NewGuid()));
        Schreiben(Altdaten.SchluesselDatei, Schluessel(Guid.NewGuid()));

        var ergebnis = AltdatenImport.Zusammenfuehren(Altdaten.Lesen(_ordner), new KundenDaten());

        Assert.Equal(3, ergebnis.Warnungen.Count);
        Assert.Contains(ergebnis.Warnungen, w => w.Contains("„Beispielamt“ (10001) hat kein Schlüsselpaar"));
        Assert.Contains(ergebnis.Warnungen, w => w.Contains("1 Lizenz(en) gehören zu keinem bekannten Kunden"));
        Assert.Contains(ergebnis.Warnungen, w => w.Contains("1 Schlüsselpaar(e) gehören zu keinem bekannten Kunden"));
    }

    [Fact]
    public void Vorschau_WarntVorDoppelterKundennummer_UndBehaeltBeideKundenkreise()
    {
        var a = Kunde(10001, "Musterwerk", 2025);
        var b = Kunde(10001, "Musterwerk Neu");
        Schreiben(Altdaten.KundenDatei, b, a);
        Schreiben(Altdaten.SchluesselDatei, Schluessel(a.CustomerGroupId), Schluessel(b.CustomerGroupId));
        var ziel = new KundenDaten();

        var ergebnis = AltdatenImport.Zusammenfuehren(Altdaten.Lesen(_ordner), ziel);

        Assert.Contains("Kundennummer 10001 ist doppelt vergeben", Assert.Single(ergebnis.Warnungen));
        Assert.Equal([a, b], ziel.Produktiv.KundenMitNummer(10001));
    }

    [Fact]
    public void MehrereBuildsDesselbenKunden_WerdenZuEinemKundenMitDemAeltestenDatum()
    {
        var alt = Kunde(10001, "Musterwerk", 2025);
        Schreiben(Altdaten.KundenDatei, alt with { ErstelltAm = alt.ErstelltAm.AddYears(1), Kontakt = "Zentrale" }, alt);
        Schreiben(Altdaten.SchluesselDatei, Schluessel(alt.CustomerGroupId));
        var ziel = new KundenDaten();

        var ergebnis = AltdatenImport.Zusammenfuehren(Altdaten.Lesen(_ordner), ziel);

        Assert.Equal(1, ergebnis.NeueKunden);
        Assert.Empty(ergebnis.Warnungen);
        Assert.Equal(alt with { Kontakt = "Zentrale" }, Assert.Single(ziel.Produktiv.Kunden));
    }

    [Fact]
    public void ZweiterImport_AendertNichts()
    {
        VollstaendigenBestandSchreiben();
        var alt = Altdaten.Lesen(_ordner);
        var ziel = new KundenDaten();
        AltdatenImport.Zusammenfuehren(alt, ziel);
        var vorher = ziel.AlsJson();

        var ergebnis = AltdatenImport.Zusammenfuehren(alt, ziel);

        Assert.True(ergebnis.NichtsNeu);
        Assert.Equal(6, ergebnis.SchonVorhanden);
        Assert.Equal(vorher, ziel.AlsJson());
    }

    [Fact]
    public void AbweichenderStandImTresor_BleibtErhalten_UndWirdGemeldet()
    {
        var (kunde, _) = VollstaendigenBestandSchreiben();
        var imTresor = kunde with { Kundenname = "Musterwerk AG" };
        var andererSchluessel = Schluessel(kunde.CustomerGroupId);
        var ziel = new KundenDaten();
        ziel.Produktiv.Kunden.Add(imTresor);
        ziel.Produktiv.Schluesselpaare.Add(andererSchluessel);

        var ergebnis = AltdatenImport.Zusammenfuehren(Altdaten.Lesen(_ordner), ziel);

        Assert.Equal(1, ergebnis.Abweichend);
        Assert.Equal(imTresor, Assert.Single(ziel.Produktiv.Kunden));
        Assert.Equal(andererSchluessel, ziel.Produktiv.Schluesselpaar(kunde.CustomerGroupId));
        Assert.Equal(2, ziel.Produktiv.Schluesselpaare.Count);
        Assert.Contains(ergebnis.Warnungen, w => w.Contains("Der Stand im Tresor bleibt"));
        Assert.Contains(ergebnis.Warnungen, w => w.Contains("2 verschiedene Schlüsselpaare"));
    }

    [Theory]
    [InlineData(10020, 10020)]
    [InlineData(10002, 10008)]
    public void Zaehler_WirdUebernommen_AberNieZurueckgesetzt(int zaehler, int erwartet)
    {
        VollstaendigenBestandSchreiben();
        File.WriteAllText(Path.Combine(_ordner, Altdaten.ZaehlerDatei), $"{zaehler}\r\n");
        var ziel = new KundenDaten();

        var ergebnis = AltdatenImport.Zusammenfuehren(Altdaten.Lesen(_ordner), ziel);

        Assert.Equal(erwartet, ergebnis.NaechsteKundennummer);
        Assert.Equal(erwartet, ziel.Kopie().Produktiv.NaechsteNummer());
    }

    [Fact]
    public async Task Import_UeberDenTresor_BestehtDiePruefungAufEinemAnderenRechner()
    {
        VollstaendigenBestandSchreiben();
        var alt = Altdaten.Lesen(_ordner);
        var server = new TresorServer();
        var rechner = await TestRechner.AnmeldenAsync(server);
        await rechner.Speicher.AendernAsync(d => AltdatenImport.Zusammenfuehren(alt, d));

        var andererRechner = await TestRechner.AnmeldenAsync(server);
        var pruefung = AltdatenImport.Pruefen(alt, andererRechner.Speicher.Daten);

        Assert.Empty(pruefung.Fehler);
        Assert.Equal(2, pruefung.GepruefteSchluessel);
    }

    [Fact]
    public void Pruefung_SchlaegtFehl_WennImTresorEtwasFehlt()
    {
        VollstaendigenBestandSchreiben();
        var alt = Altdaten.Lesen(_ordner);
        var ziel = new KundenDaten();
        AltdatenImport.Zusammenfuehren(alt, ziel);
        ziel.Produktiv.Lizenzen.Clear();

        Assert.Contains("1 Lizenzen", Assert.Single(AltdatenImport.Pruefen(alt, ziel).Fehler));
    }

    [Fact]
    public void UnpassendesSchluesselpaar_FaelltInVorschauUndPruefungAuf()
    {
        var kunde = Kunde(10001, "Musterwerk");
        var kaputt = Schluessel(kunde.CustomerGroupId) with { PublicKeyHex = Schluessel(kunde.CustomerGroupId).PublicKeyHex };
        Schreiben(Altdaten.KundenDatei, kunde);
        Schreiben(Altdaten.SchluesselDatei, kaputt, kaputt with { PrivateKeyBase64 = "kein base64!" }, kaputt with { PrivateKeyBase64 = "AAAA" });
        var alt = Altdaten.Lesen(_ordner);
        var ziel = new KundenDaten();

        var ergebnis = AltdatenImport.Zusammenfuehren(alt, ziel);
        var pruefung = AltdatenImport.Pruefen(alt, ziel);

        Assert.Equal(3, ergebnis.Warnungen.Count(w => w.Contains("unbrauchbar")));
        Assert.Equal(3, pruefung.Fehler.Count(f => f.Contains("Testsignatur fehlgeschlagen")));
    }

    [Fact]
    public void Lesen_VerstehtDieAeltestenFormate()
    {
        // Register vor der Trennung in Test und Produktiv, Lizenzen vor den Text-Lizenzschlüsseln.
        var kreis = Guid.NewGuid();
        File.WriteAllText(Path.Combine(_ordner, Altdaten.KundenDatei),
            $$"""[{"Kundennummer":10001,"CustomerGroupId":"{{kreis}}","Kundenname":"Musterwerk","IstTestInstaller":false,"ErstelltAm":"2026-08-24T10:00:00+02:00","LizenzAblauf":null,"Kontakt":null}]""");
        File.WriteAllText(Path.Combine(_ordner, Altdaten.LizenzenDatei),
            $$"""[{"LizenzId":"{{Guid.NewGuid()}}","CustomerGroupId":"{{kreis}}","Tier":1,"UserLimit":25,"ErstelltAm":"2026-08-24T10:00:00Z","Ablaufdatum":"2027-08-24T00:00:00"}]""");

        var alt = Altdaten.Lesen(_ordner);

        Assert.Equal(kreis, Assert.Single(alt.Kunden).CustomerGroupId);
        Assert.Equal(string.Empty, Assert.Single(alt.Lizenzen).KeyText);
    }

    [Theory]
    [InlineData("""[{"Kundenname":"Geheimkunde" """, "beschädigt")]
    [InlineData("""null""", "beschädigt")]
    [InlineData("""[{"Kundennummer":1,"Kundenname":"Geheimkunde"}]""", "Eintrag 1 ist unvollständig")]
    [InlineData("""[null]""", "Eintrag 1 ist unvollständig")]
    public void Lesen_BrichtBeiBeschaedigterDateiAb_OhneInhaltZuNennen(string inhalt, string erwartet)
    {
        File.WriteAllText(Path.Combine(_ordner, Altdaten.KundenDatei), inhalt);

        var ex = Assert.Throws<AltdatenException>(() => Altdaten.Lesen(_ordner));

        Assert.Contains(erwartet, ex.Message);
        Assert.DoesNotContain("Geheimkunde", ex.ToString());
    }

    [Fact]
    public void Lesen_MeldetLeerenOrdner()
    {
        Assert.False(Altdaten.Vorhanden(_ordner));
        Assert.Throws<AltdatenException>(() => Altdaten.Lesen(_ordner));
    }

    [Fact]
    public void Loeschen_EntferntNurDieEingelesenenDateien()
    {
        VollstaendigenBestandSchreiben();
        var fremd = Path.Combine(_ordner, "notizen.txt");
        File.WriteAllText(fremd, "bleibt");

        var fehler = SicheresLoeschen.Loeschen(Altdaten.Lesen(_ordner).Dateien);

        Assert.Empty(fehler);
        Assert.Equal([fremd], Directory.GetFiles(_ordner));
    }

    [Fact]
    public void Loeschen_LaesstSichWiederholen_WennNurDasUeberschreibenGelang()
    {
        VollstaendigenBestandSchreiben();
        var alt = Altdaten.Lesen(_ordner);
        File.WriteAllText(alt.Dateien[0].Pfad, "überschrieben");
        alt.Dateien[0].Ueberschrieben = true;

        Assert.Empty(SicheresLoeschen.Loeschen(alt.Dateien));
        Assert.Empty(Directory.GetFiles(_ordner));
    }

    [Fact]
    public void Loeschen_LaesstSeitdemGeaenderteDateienUnveraendertLiegen()
    {
        VollstaendigenBestandSchreiben();
        var alt = Altdaten.Lesen(_ordner);
        var pfad = Path.Combine(_ordner, Altdaten.KundenDatei);
        File.WriteAllText(pfad, "[]");

        var fehler = SicheresLoeschen.Loeschen(alt.Dateien);

        Assert.Contains("geändert", Assert.Single(fehler));
        Assert.Equal("[]", File.ReadAllText(pfad));
        Assert.Single(Directory.GetFiles(_ordner));
    }
}
