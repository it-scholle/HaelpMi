using HaelpMi.Core.Models;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>Eine Zeile der „Liste aller Änderungen“: Änderungen an Gruppen und Alarmarten sowie Zulassen und Sperren in einer Reihenfolge.</summary>
/// <param name="Wer">Klarname und PC der handelnden Person; Klarnamen nur hier (AGENTS.md Teil B, Datenschutz).</param>
/// <param name="Details">Prüfwörter und Prüfnummern bei Zulassen und Sperren; sonst leer.</param>
public sealed record AenderungsListeZeile(DateTimeOffset ZeitpunktUtc, string Wer, string Was, string Details, bool IstGeraeteaktion);

/// <summary>Führt Änderungsverlauf und Zulassen/Sperren-Protokoll zur Anzeige zusammen (Mockup Abschnitt 1 und „Protokoll in der Logik“).</summary>
public static class AenderungsListe
{
    public static IReadOnlyList<AenderungsListeZeile> Baue(SharedConfig konfiguration, IReadOnlyList<ConfigHistoryEntry> verlauf, IReadOnlyList<DeviceEntry> geraete)
    {
        var pcNamen = geraete.GroupBy(g => g.DeviceId).ToDictionary(g => g.Key, g => g.First().ComputerName);
        var zeilen = new List<AenderungsListeZeile>();

        foreach (var e in verlauf)
        {
            var pc = pcNamen.GetValueOrDefault(e.ChangedByDeviceId) ?? e.ChangedByDeviceId.ToString("D")[..8];
            zeilen.Add(new AenderungsListeZeile(
                e.ChangedAtUtc, $"{GeraeteZulassung.Bereinige(e.ChangedByUser)} ({GeraeteZulassung.Bereinige(pc)})",
                BeschreibeAenderung(e), string.Empty, false));
        }

        foreach (var z in GeraeteProtokoll.Anzeige(konfiguration))
        {
            var was = $"{FreigabeTexte.Aktionstext(z.Aktion)}: {z.Geraetename}"
                + (z.NeuesGeraetBestaetigt ? " (als neu aufgesetzt bestätigt)" : string.Empty);
            zeilen.Add(new AenderungsListeZeile(z.ZeitpunktUtc, $"{z.Benutzer} ({z.AdminPc})", was, Details(z), true));
        }

        return zeilen.OrderByDescending(z => z.ZeitpunktUtc).ToList();
    }

    private static string BeschreibeAenderung(ConfigHistoryEntry e)
    {
        var bereich = e.ScopeKind switch { EditScopeKind.Profile => "Alarmart", EditScopeKind.Group => "Gruppe", _ => "Einstellung" };
        var wert = string.IsNullOrEmpty(e.NewValue) ? string.Empty : $" → {GeraeteZulassung.Bereinige(e.NewValue)}";
        return $"{bereich}: {GeraeteZulassung.Bereinige(e.FieldPath)}{wert}";
    }

    private static string Details(GeraeteProtokollZeile z)
    {
        var text = $"Prüfwörter: {Woerter(z.Pruefnummer)} · Prüfnummer: {z.Pruefnummer.ToUpperInvariant()}";
        return z.VorherigePruefnummer is null
            ? text
            : $"{text} · bisher: {Woerter(z.VorherigePruefnummer)} · Prüfnummer: {z.VorherigePruefnummer.ToUpperInvariant()}";
    }

    private static string Woerter(string gruppierteNummer) =>
        Fingerabdruck.TryParse(gruppierteNummer.Replace(" ", string.Empty), out var f) ? Pruefdarstellung.Text(f, PruefAnsicht.Woerter) : "nicht lesbar";
}

/// <summary>Meldung nach Mockup Abschnitt 5: Einstellungen zu groß für PCs mit Version 0.46.1 (Wortlaut: <see cref="FreigabeTexte.NochNichtAktualisiert"/>).</summary>
public static class AltgeraeteGroesse
{
    /// <summary>Höchste Länge einer Antwortzeile, die 0.46.1-Geräte lesen (<c>BoundedLineReader.MaxLineBytes</c>).</summary>
    public const int MaxZeilenBytes = 8 * 1024;

    /// <summary>Ob die Einstellungen in der Form für 0.46.1 nicht mehr in eine Antwortzeile passen.</summary>
    public static bool ZuGross(SharedConfig konfiguration)
    {
        var antwort = new ConfigSyncPullResponseMessage(Guid.Empty, konfiguration.ToLegacyForm());
        return NetworkSerializer.Encoding.GetByteCount(NetworkSerializer.ToJsonLine(antwort)) > MaxZeilenBytes;
    }

    /// <summary>Die PCs, die die Änderung erst nach ihrem Update bekommen: alle, deren Stand der Software älter oder unbekannt ist.</summary>
    public static IReadOnlyList<DeviceEntry> Betroffene(IEnumerable<DeviceEntry> geraete, string eigenerStand) =>
        geraete.Where(g => ErstbestaetigungDialog.IstAelter(g.ProgramVersion, eigenerStand)).OrderBy(g => g.ComputerName, StringComparer.CurrentCultureIgnoreCase).ToList();
}
