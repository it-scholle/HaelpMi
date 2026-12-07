using HaelpMi.InstallCreator.Controls;
using HaelpMi.InstallCreator.Licensing;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Was ein Import gegenüber dem Stand im Tresor ändert. Grundlage für Vorschau und Prüfung.</summary>
internal sealed class ImportErgebnis
{
    public int NeueKunden { get; set; }
    public int NeueTestKunden { get; set; }
    public int NeueLizenzen { get; set; }
    public int NeueSchluesselpaare { get; set; }
    public int SchonVorhanden { get; set; }

    /// <summary>Einträge, die im Tresor anders lauten; der Tresor gilt, der alte Wert wird nicht übernommen.</summary>
    public int Abweichend { get; set; }
    public int NaechsteKundennummer { get; set; }
    public List<string> Warnungen { get; } = [];

    public bool NichtsNeu => NeueKunden + NeueTestKunden + NeueLizenzen + NeueSchluesselpaare == 0;
}

/// <param name="Fehler">Leer, wenn alles übernommen und jeder Schlüssel verwendbar ist.</param>
internal sealed record ImportPruefung(int GepruefteSchluessel, IReadOnlyList<string> Fehler)
{
    public bool Ok => Fehler.Count == 0;
}

internal static class AltdatenImport
{
    /// <summary>Ergänzt <paramref name="ziel"/> um die alten Daten. Vorhandenes wird nie überschrieben.</summary>
    public static ImportErgebnis Zusammenfuehren(Altdaten alt, KundenDaten ziel)
    {
        var ergebnis = new ImportErgebnis();
        ergebnis.NeueKunden = KundenUebernehmen(alt.Kunden, ziel, istTest: false, ergebnis);
        ergebnis.NeueTestKunden = KundenUebernehmen(alt.TestKunden, ziel, istTest: true, ergebnis);
        LizenzenUebernehmen(alt, ziel, ergebnis);
        SchluesselpaareUebernehmen(alt, ziel, ergebnis);

        ziel.Produktiv.NaechsteKundennummer = Math.Max(ziel.Produktiv.NaechsteNummer(), alt.Zaehler ?? 0);
        ziel.Test.NaechsteKundennummer = ziel.Test.NaechsteNummer();
        ergebnis.NaechsteKundennummer = ziel.Produktiv.NaechsteNummer();

        BestandPruefen(alt, ziel, istTest: false, ergebnis.Warnungen);
        BestandPruefen(alt, ziel, istTest: true, ergebnis.Warnungen);
        return ergebnis;
    }

    /// <summary>Vergleicht den neu geladenen Tresor-Stand mit den alten Dateien und signiert mit jedem Schlüssel zur Probe.</summary>
    public static ImportPruefung Pruefen(Altdaten alt, KundenDaten geladen)
    {
        List<string> fehler = [];
        var rest = Zusammenfuehren(alt, geladen.Kopie());
        if (!rest.NichtsNeu)
        {
            fehler.Add($"Im Tresor fehlen {rest.NeueKunden + rest.NeueTestKunden} Kunden, {rest.NeueLizenzen} Lizenzen und {rest.NeueSchluesselpaare} Schlüsselpaare.");
        }
        if (rest.NaechsteKundennummer != geladen.Produktiv.NaechsteNummer())
        {
            fehler.Add("Die nächste Kundennummer wurde nicht übernommen.");
        }

        var schluessel = alt.Schluesselpaare.Distinct().ToList();
        fehler.AddRange(schluessel.Where(s => !TestsignaturGueltig(s))
            .Select(s => $"Testsignatur fehlgeschlagen: {Bezeichnung(geladen, s.CustomerGroupId)}."));
        return new ImportPruefung(schluessel.Count, fehler);
    }

    private static int KundenUebernehmen(List<CustomerRegistryEntry> alte, KundenDaten ziel, bool istTest, ImportErgebnis ergebnis)
    {
        var neu = 0;
        // Das alte Register enthielt einen Eintrag je gebautem Installer, nicht je Kunde.
        foreach (var gruppe in alte.GroupBy(k => k.CustomerGroupId))
        {
            var aeltester = gruppe.MinBy(k => k.ErstelltAm)!;
            var kunde = aeltester with { Kontakt = gruppe.OrderBy(k => k.ErstelltAm).Select(k => k.Kontakt).LastOrDefault(k => !string.IsNullOrEmpty(k)) };
            if (gruppe.Any(k => k.Kundenname != kunde.Kundenname || k.Kundennummer != kunde.Kundennummer))
            {
                ergebnis.Warnungen.Add($"{Anzeige(kunde, istTest)} steht in den alten Dateien mit verschiedenen Namen oder Nummern. Der älteste Eintrag gilt.");
            }

            var imAnderenBereich = ziel.Bereich(!istTest).Kunden.Any(k => k.CustomerGroupId == kunde.CustomerGroupId);
            var vorhanden = ziel.Bereich(istTest).Kunden.FirstOrDefault(k => k.CustomerGroupId == kunde.CustomerGroupId);
            if (imAnderenBereich)
            {
                ergebnis.Abweichend++;
                ergebnis.Warnungen.Add($"{Anzeige(kunde, istTest)} ist schon als {(istTest ? "Produktivkunde" : "Testkunde")} erfasst und bleibt dort.");
            }
            else if (vorhanden is null)
            {
                ziel.Bereich(istTest).Kunden.Add(kunde);
                neu++;
            }
            else if (vorhanden == kunde)
            {
                ergebnis.SchonVorhanden++;
            }
            else
            {
                ergebnis.Abweichend++;
                ergebnis.Warnungen.Add($"{Anzeige(kunde, istTest)} steht im Tresor mit anderen Angaben als {Anzeige(vorhanden, istTest)}. Der Stand im Tresor bleibt.");
            }
        }
        return neu;
    }

    private static void LizenzenUebernehmen(Altdaten alt, KundenDaten ziel, ImportErgebnis ergebnis)
    {
        foreach (var lizenz in alt.Lizenzen.Distinct())
        {
            var vorhanden = ziel.Produktiv.Lizenzen.Concat(ziel.Test.Lizenzen).FirstOrDefault(l => l.LizenzId == lizenz.LizenzId);
            if (vorhanden is null)
            {
                ZielBereich(ziel, lizenz.CustomerGroupId).Lizenzen.Add(lizenz);
                ergebnis.NeueLizenzen++;
            }
            else if (vorhanden == lizenz)
            {
                ergebnis.SchonVorhanden++;
            }
            else
            {
                ergebnis.Abweichend++;
                ergebnis.Warnungen.Add($"Die Lizenz {lizenz.LizenzId} gibt es mehrfach mit verschiedenem Inhalt. Der zuerst gespeicherte Stand bleibt.");
            }
        }
    }

    private static void SchluesselpaareUebernehmen(Altdaten alt, KundenDaten ziel, ImportErgebnis ergebnis)
    {
        foreach (var paar in alt.Schluesselpaare.Distinct())
        {
            var bereich = ZielBereich(ziel, paar.CustomerGroupId);
            if (bereich.Schluesselpaare.Contains(paar))
            {
                ergebnis.SchonVorhanden++;
                continue;
            }
            // Auch ein zweiter Schlüssel wird aufbewahrt: Ein verlorener privater Schlüssel ist nicht wiederherstellbar.
            bereich.Schluesselpaare.Add(paar);
            ergebnis.NeueSchluesselpaare++;
        }
    }

    /// <summary>Die alten Dateien trennten Lizenzen und Schlüssel nicht nach Test und Produktiv; maßgeblich ist der Kunde.</summary>
    private static KundenBereich ZielBereich(KundenDaten ziel, Guid customerGroupId) =>
        ziel.Bereich(ziel.Test.Kunden.Any(k => k.CustomerGroupId == customerGroupId));

    private static void BestandPruefen(Altdaten alt, KundenDaten ziel, bool istTest, List<string> warnungen)
    {
        var bereich = ziel.Bereich(istTest);
        foreach (var gruppe in bereich.Kunden.GroupBy(k => k.Kundennummer).Where(g => g.Count() > 1))
        {
            var namen = string.Join(", ", gruppe.Select(k => $"„{k.Kundenname}“"));
            warnungen.Add($"Kundennummer {KundenDaten.NummerAnzeigen(gruppe.Key, istTest)} ist doppelt vergeben: {namen}. Alle Kundenkreise bleiben erhalten.");
        }

        var mitSchluessel = bereich.Schluesselpaare.ToLookup(s => s.CustomerGroupId);
        warnungen.AddRange(bereich.Kunden.Where(k => !mitSchluessel.Contains(k.CustomerGroupId))
            .Select(k => $"{Anzeige(k, istTest)} hat kein Schlüsselpaar. Neue Lizenzen sind erst nach einem neuen Installer möglich."));
        warnungen.AddRange(mitSchluessel.Where(g => g.Count() > 1)
            .Select(g => $"{Bezeichnung(ziel, g.Key)} hat {g.Count()} verschiedene Schlüsselpaare. Verwendet wird das zuerst gespeicherte, die anderen bleiben aufbewahrt."));

        var bekannt = bereich.Kunden.Select(k => k.CustomerGroupId).ToHashSet();
        var lizenzenOhneKunde = bereich.Lizenzen.Count(l => !bekannt.Contains(l.CustomerGroupId));
        if (lizenzenOhneKunde > 0)
        {
            warnungen.Add($"{lizenzenOhneKunde} Lizenz(en) gehören zu keinem bekannten Kunden. Sie werden trotzdem aufbewahrt.");
        }
        var schluesselOhneKunde = mitSchluessel.Count(g => !bekannt.Contains(g.Key));
        if (schluesselOhneKunde > 0)
        {
            warnungen.Add($"{schluesselOhneKunde} Schlüsselpaar(e) gehören zu keinem bekannten Kunden. Sie werden trotzdem aufbewahrt.");
        }

        warnungen.AddRange(alt.Schluesselpaare.Distinct()
            .Where(s => ZielBereich(ziel, s.CustomerGroupId) == bereich && !TestsignaturGueltig(s))
            .Select(s => $"Das Schlüsselpaar von {Bezeichnung(ziel, s.CustomerGroupId)} ist unbrauchbar: Privater und öffentlicher Schlüssel passen nicht zusammen."));
    }

    private static bool TestsignaturGueltig(LicenseKeyPairEntry paar)
    {
        try
        {
            var probe = new License(paar.CustomerGroupId, LicenseTier.Trial, null, DateTime.UnixEpoch, DateTime.UnixEpoch, string.Empty);
            var signiert = LicenseFileSigner.CreateSigned(probe, Convert.FromBase64String(paar.PrivateKeyBase64));
            return LicenseFileSigner.Verify(signiert, Convert.FromHexString(paar.PublicKeyHex));
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or IndexOutOfRangeException)
        {
            return false;
        }
    }

    private static string Anzeige(CustomerRegistryEntry kunde, bool istTest) =>
        $"„{kunde.Kundenname}“ ({KundenDaten.NummerAnzeigen(kunde.Kundennummer, istTest)})";

    private static string Bezeichnung(KundenDaten daten, Guid customerGroupId)
    {
        foreach (var istTest in new[] { false, true })
        {
            if (daten.Bereich(istTest).Kunden.FirstOrDefault(k => k.CustomerGroupId == customerGroupId) is { } kunde)
            {
                return Anzeige(kunde, istTest);
            }
        }
        return $"Kundenkreis {customerGroupId}";
    }
}
