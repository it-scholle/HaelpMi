using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>Was die Fenster über einen PC anzeigen, wenn ein Admin ihn mit der Anzeige am PC vergleicht. Keine Sicherheitsdaten, nur Anzeige.</summary>
public sealed record GeraeteAnzeige(
    Guid GeraeteId,
    string Name,
    string Raum,
    string Nutzer,
    string Adresse,
    DateTimeOffset? ErsterKontakt,
    DateTimeOffset? ZuletztGesehen,
    string SoftwareStand)
{
    public static GeraeteAnzeige Aus(DeviceEntry geraet) => new(
        geraet.DeviceId,
        GeraeteZulassung.Bereinige(geraet.ComputerName),
        string.IsNullOrWhiteSpace(geraet.RoomName) ? "kein Raum" : GeraeteZulassung.Bereinige($"{geraet.RoomName} ({geraet.RoomNumber})"),
        GeraeteZulassung.Bereinige(geraet.User),
        GeraeteZulassung.Bereinige(geraet.IpAddress),
        geraet.FirstSeenUtc == default ? null : geraet.FirstSeenUtc,
        geraet.LastSeenUtc == default ? null : geraet.LastSeenUtc,
        string.IsNullOrWhiteSpace(geraet.ProgramVersion) ? "unbekannt" : geraet.ProgramVersion);
}

/// <summary>Zustand der Spalte „Zulassung“ je Gerät und Hilfen für Hinweis und Sammelzulassung.</summary>
public static class GeraeteFreigabe
{
    /// <param name="gemeldet">
    /// Prüfnummer, die das Gerät bei der letzten Abfrage seines Ausweises gemeldet hat; <c>null</c>, wenn es nicht antwortete oder keinen
    /// Ausweis der Rolle User zeigte.
    /// </param>
    public static FreigabeZustand Ermittle(SharedConfig konfiguration, DeviceEntry geraet, Fingerabdruck? gemeldet, bool istEigenerPc)
    {
        if (konfiguration.DeviceStatus.TryGetValue(geraet.DeviceId, out var status) && status.Blocked)
        {
            return FreigabeZustand.Gesperrt;
        }

        if (istEigenerPc)
        {
            return FreigabeZustand.AdminGeraet;
        }

        if (konfiguration.DeviceDirectory.TryGetValue(geraet.DeviceId, out var zugelassen))
        {
            return gemeldet is { } jetzt && !string.Equals(jetzt.ToString(), zugelassen, StringComparison.Ordinal)
                ? FreigabeZustand.GeraetVeraendert
                : FreigabeZustand.Zugelassen;
        }

        // Die Rolle ist nur Selbstauskunft: Ein Gerät, das einen User-Ausweis zeigt, zählt trotz „Admin“ als zulassungspflichtig.
        return geraet.Role == Role.Admin && gemeldet is null ? FreigabeZustand.AdminGeraet : FreigabeZustand.NochNichtZugelassen;
    }

    /// <summary>„Alle angezeigten zulassen“ gibt es nur bei mindestens einem und höchstens fünf offenen Geräten.</summary>
    public static bool SammelzulassungAngeboten(int offen) => offen is >= 1 and <= FreigabeTexte.MaxSammelzulassung;

    /// <summary>Der Satz statt des Sammelknopfs bei mehr als fünf offenen Geräten; sonst <c>null</c>.</summary>
    public static string? SammelHinweis(int offen) => offen > FreigabeTexte.MaxSammelzulassung ? FreigabeTexte.SammelNurBisFuenf : null;
}

/// <summary>Antwort auf „Stimmt die Prüfanzeige mit der Anzeige am PC überein?“. Es gibt keine Vorauswahl.</summary>
public enum PruefVergleich
{
    Offen,
    Ja,
    Nein,
    NichtSehen,
}

/// <summary>
/// Gemeinsame Logik der Dialoge „PC zulassen“ und „Gesperrten PC wieder zulassen“: Zugelassen wird nur nach „Ja, sie stimmt überein.“;
/// „Nein“ und „Ich kann den PC gerade nicht ansehen“ führen nur zu „Später entscheiden“ bzw. „PC gesperrt lassen“. Es gibt keinen
/// Weg am Vergleich vorbei.
/// </summary>
public abstract class VergleichsDialog
{
    private PruefVergleich _vergleich;

    protected VergleichsDialog(GeraeteAnzeige geraet, Fingerabdruck gemeldet)
    {
        Geraet = geraet;
        Gemeldet = gemeldet;
    }

    public GeraeteAnzeige Geraet { get; }

    public Fingerabdruck Gemeldet { get; }

    /// <summary><c>true</c>, solange ein Speichern läuft; verhindert Doppelklicks.</summary>
    public bool Laeuft { get; set; }

    /// <summary>Meldung nach einem Fehlschlag, im Dialog über den Knöpfen; <c>null</c> ohne Fehler.</summary>
    public string? Fehler { get; set; }

    public PruefVergleich Vergleich
    {
        get => _vergleich;
        set
        {
            _vergleich = value;
            Fehler = null;
        }
    }

    protected abstract string FolgeHinweisText { get; }

    /// <summary>Erklärt, warum der Knopf zum Zulassen ausgegraut ist; <c>null</c>, solange nichts gewählt ist oder „Ja“ gewählt wurde.</summary>
    public string? VergleichHinweis => Vergleich is PruefVergleich.Nein or PruefVergleich.NichtSehen ? FolgeHinweisText : null;

    public virtual bool ZulassenErlaubt => Vergleich == PruefVergleich.Ja && !Laeuft;

    /// <summary>Der Begründungstext für ausgegraute Knöpfe, den der Screenreader mitliest.</summary>
    public string? ZulassenGrund
    {
        get
        {
            if (Laeuft)
            {
                return "Bitte warten, der Vorgang läuft.";
            }

            return Vergleich switch
            {
                PruefVergleich.Offen => "Wählen Sie zuerst, ob die Prüfwörter mit der Anzeige am PC übereinstimmen.",
                PruefVergleich.Nein or PruefVergleich.NichtSehen => FolgeHinweisText,
                _ => null,
            };
        }
    }
}

/// <summary>Dialog „PC zulassen“ (Mockup Abschnitt 3).</summary>
public sealed class ZulassenDialog : VergleichsDialog
{
    public ZulassenDialog(GeraeteAnzeige geraet, Fingerabdruck gemeldet) : base(geraet, gemeldet)
    {
    }

    public string Titel => FreigabeTexte.ZulassenTitel(Geraet.Name);

    public string ZulassenKnopf => Titel;

    protected override string FolgeHinweisText => FreigabeTexte.VergleichFolgeHinweis;

    public GeraeteZulassungAnfrage Anfrage() =>
        new(DeviceApprovalAction.Approve, Geraet.GeraeteId, Geraet.Name, Gemeldet, false, Guid.Empty, string.Empty, string.Empty);
}

/// <summary>Dialog „Gesperrten PC wieder zulassen“ (Mockup Abschnitt 4a).</summary>
public sealed class WiederZulassenDialog : VergleichsDialog
{
    public WiederZulassenDialog(GeraeteAnzeige geraet, Fingerabdruck gemeldet, Fingerabdruck? beimSperrenGemeldet, DateTimeOffset? gesperrtAm, string? gesperrtVon)
        : base(geraet, gemeldet)
    {
        BeimSperrenGemeldet = beimSperrenGemeldet;
        GesperrtAm = gesperrtAm;
        GesperrtVon = gesperrtVon;
    }

    public Fingerabdruck? BeimSperrenGemeldet { get; }

    public DateTimeOffset? GesperrtAm { get; }

    public string? GesperrtVon { get; }

    /// <summary>Hat sich der Ausweis seit dem Sperren geändert, verlangt der Dialog zusätzlich die Bestätigung „neu aufgesetzt“.</summary>
    public bool AusweisGeaendert => BeimSperrenGemeldet is not { } vorher || vorher != Gemeldet;

    public bool NeuAufgesetztBestaetigt { get; set; }

    public string Kopfzeile => FreigabeTexte.GesperrtVon(Geraet.Name, Geraet.Raum, GesperrtAm, GesperrtVon);

    public string ZulassenKnopf => FreigabeTexte.WiederZulassenKnopf(Geraet.Name);

    protected override string FolgeHinweisText => FreigabeTexte.WiederZulassenFolgeHinweis;

    public override bool ZulassenErlaubt => base.ZulassenErlaubt && (!AusweisGeaendert || NeuAufgesetztBestaetigt);

    public GeraeteZulassungAnfrage Anfrage() =>
        new(DeviceApprovalAction.Unblock, Geraet.GeraeteId, Geraet.Name, Gemeldet, AusweisGeaendert && NeuAufgesetztBestaetigt, Guid.Empty, string.Empty, string.Empty);
}

/// <summary>Dialog „Gerät hat sich verändert“ (Mockup Abschnitt 4): sicherer Standard ist „Gerät sperren“.</summary>
public sealed class GeraetVeraendertDialog
{
    public GeraetVeraendertDialog(GeraeteAnzeige geraet, Fingerabdruck zugelassen, Fingerabdruck gemeldet, DateTimeOffset? erstmalsBemerkt)
    {
        Geraet = geraet;
        Zugelassen = zugelassen;
        Gemeldet = gemeldet;
        ErstmalsBemerkt = erstmalsBemerkt;
    }

    public GeraeteAnzeige Geraet { get; }

    public Fingerabdruck Zugelassen { get; }

    public Fingerabdruck Gemeldet { get; }

    public DateTimeOffset? ErstmalsBemerkt { get; }

    public bool Laeuft { get; set; }

    public string? Fehler { get; set; }

    public string Kopfzeile => $"{Geraet.Name} ({Geraet.Raum}) meldet sich anders als bei der Zulassung.";

    public string SeitWann => ErstmalsBemerkt is { } z ? $"Seit wann: erstmals bemerkt am {z.ToLocalTime():dd.MM.yyyy} um {z.ToLocalTime():HH:mm}." : "Seit wann: gerade eben bemerkt.";

    public const string WasSichGeaendert = "Was sich geändert hat: der Ausweis des PCs (seine Prüfwörter).";

    public const string SolangeSieNichtsTun =
        "Der Alarm läuft auf diesem PC weiter und er bekommt weiter Einstellungen. Wenn der PC nicht der ist, für den Sie ihn halten, " +
        "kann ein fremder PC Einstellungen oder Alarme empfangen.";

    public const string WennSieSperren =
        "Dieser PC bekommt keine Alarme und keine Einstellungen mehr. Sie können ihn später wieder zulassen.";

    public string Rueckfrage => FreigabeTexte.SperrRueckfrage;

    public bool SperrenErlaubt => !Laeuft;

    public GeraeteZulassungAnfrage SperrAnfrage() =>
        new(DeviceApprovalAction.Block, Geraet.GeraeteId, Geraet.Name, Gemeldet, false, Guid.Empty, string.Empty, string.Empty);

    public NeuesGeraetDialog NeuesGeraet() => new(Geraet, Zugelassen, Gemeldet);
}

/// <summary>Zweite Rückfrage von „Neues Gerät zulassen …“: ein Haken, ohne den es nicht weitergeht.</summary>
public sealed class NeuesGeraetDialog
{
    public NeuesGeraetDialog(GeraeteAnzeige geraet, Fingerabdruck bisher, Fingerabdruck neu)
    {
        Geraet = geraet;
        Bisher = bisher;
        Neu = neu;
    }

    public GeraeteAnzeige Geraet { get; }

    public Fingerabdruck Bisher { get; }

    public Fingerabdruck Neu { get; }

    public bool NeuAufgesetztBestaetigt { get; set; }

    public bool Laeuft { get; set; }

    public string? Fehler { get; set; }

    public bool ZulassenErlaubt => NeuAufgesetztBestaetigt && !Laeuft;

    public GeraeteZulassungAnfrage Anfrage() =>
        new(DeviceApprovalAction.ApproveNewKey, Geraet.GeraeteId, Geraet.Name, Neu, NeuAufgesetztBestaetigt, Guid.Empty, string.Empty, string.Empty);
}

/// <summary>Sammelzulassung (Mockup Abschnitt 3): höchstens fünf Geräte, Liste Gerät für Gerät sichtbar, kein Haken, keine Zahl zum Abtippen.</summary>
public sealed class SammelzulassungDialog
{
    public SammelzulassungDialog(IReadOnlyList<(GeraeteAnzeige Geraet, Fingerabdruck Gemeldet)> geraete)
    {
        if (geraete.Count is 0 or > FreigabeTexte.MaxSammelzulassung)
        {
            throw new ArgumentException($"Die Sammelzulassung gilt für 1 bis {FreigabeTexte.MaxSammelzulassung} PCs. Bitte die PCs einzeln zulassen.", nameof(geraete));
        }

        Geraete = geraete;
    }

    public IReadOnlyList<(GeraeteAnzeige Geraet, Fingerabdruck Gemeldet)> Geraete { get; }

    /// <summary>Wird von der Oberfläche gesetzt, sobald die Liste bis zum Ende sichtbar war.</summary>
    public bool ListeVollstaendigGesehen { get; set; }

    public bool Laeuft { get; set; }

    public string? Fehler { get; set; }

    public string Titel => FreigabeTexte.SammelTitel(Geraete.Count);

    public string ZulassenKnopf => FreigabeTexte.SammelBestaetigen(Geraete.Count);

    public bool ZulassenErlaubt => ListeVollstaendigGesehen && !Laeuft;

    public string? ZulassenGrund => Laeuft ? "Bitte warten, der Vorgang läuft." : ListeVollstaendigGesehen ? null : "Bitte gehen Sie zuerst die ganze Liste durch.";

    public IReadOnlyList<GeraeteZulassungAnfrage> Anfragen() =>
        Geraete.Select(g => new GeraeteZulassungAnfrage(DeviceApprovalAction.Approve, g.Geraet.GeraeteId, g.Geraet.Name, g.Gemeldet, false, Guid.Empty, string.Empty, string.Empty)).ToList();
}

/// <summary>Die fünf Listen der Erstbestätigung, jede muss einmal aufgeklappt worden sein.</summary>
public enum ErstbestaetigungListe
{
    Gruppen,
    Alarmarten,
    ZugeordneteGeraete,
    GesperrteGeraete,
    Aenderungen,
}

/// <summary>Eine Zeile der Änderungsliste in der Erstbestätigung.</summary>
public sealed record AenderungsZeile(DateTimeOffset ZeitpunktUtc, string Wer, string WelcherPc, string Was, bool VonAltemPc);

/// <summary>
/// Erstbestätigung der vorhandenen Einstellungen (Mockup Abschnitt 1). „Übernehmen“ ist erst bedienbar, wenn jede Liste einmal geöffnet war;
/// einen Haken „Listen geprüft“ gibt es nicht.
/// </summary>
public sealed class ErstbestaetigungDialog
{
    public const int Tage = 30;

    private readonly HashSet<ErstbestaetigungListe> _geoeffnet = [];

    private ErstbestaetigungDialog(
        IReadOnlyDictionary<ErstbestaetigungListe, IReadOnlyList<string>> listen, IReadOnlyList<AenderungsZeile> aenderungen, IReadOnlyList<string> alteGeraete)
    {
        Listen = listen;
        Aenderungen = aenderungen;
        AltePcsMitAenderungen = alteGeraete;
    }

    public IReadOnlyDictionary<ErstbestaetigungListe, IReadOnlyList<string>> Listen { get; }

    public IReadOnlyList<AenderungsZeile> Aenderungen { get; }

    /// <summary>Namen der PCs, die noch nicht auf die neue Version aktualisiert sind und trotzdem Änderungen gemacht haben.</summary>
    public IReadOnlyList<string> AltePcsMitAenderungen { get; }

    public bool Laeuft { get; set; }

    public static string Name(ErstbestaetigungListe liste) => liste switch
    {
        ErstbestaetigungListe.Gruppen => "Gruppen",
        ErstbestaetigungListe.Alarmarten => "Alarmarten",
        ErstbestaetigungListe.ZugeordneteGeraete => "Zugeordnete Geräte",
        ErstbestaetigungListe.GesperrteGeraete => "Gesperrte Geräte",
        _ => $"Änderungen der letzten {Tage} Tage",
    };

    public int Anzahl(ErstbestaetigungListe liste) => Listen[liste].Count;

    /// <summary>Kopfzeile je Liste, z. B. „Gruppen: 4“.</summary>
    public string Zeile(ErstbestaetigungListe liste) => $"{Name(liste)}: {Anzahl(liste)}";

    public bool IstGeoeffnet(ErstbestaetigungListe liste) => _geoeffnet.Contains(liste);

    /// <summary>Wird beim Aufklappen aufgerufen. Eine leere Liste zählt als geöffnet, sobald sie aufgeklappt wurde.</summary>
    public void Oeffne(ErstbestaetigungListe liste) => _geoeffnet.Add(liste);

    public bool UebernehmenErlaubt => _geoeffnet.Count == Listen.Count && !Laeuft;

    /// <summary>„Noch nicht geöffnet: …“; <c>null</c>, wenn alle Listen geöffnet waren.</summary>
    public string? NochNichtGeoeffnet
    {
        get
        {
            var fehlend = Listen.Keys.Where(l => !_geoeffnet.Contains(l)).OrderBy(l => (int)l).Select(Name).ToList();
            return fehlend.Count == 0 ? null : $"Noch nicht geöffnet: {string.Join(", ", fehlend)}.";
        }
    }

    public string? AltePcsWarnung => AenderungenVonAltenPcs == 0
        ? null
        : $"Achtung: {AenderungenVonAltenPcs} dieser Änderungen kamen von PCs, die noch nicht auf die neue Version aktualisiert sind. Bitte besonders prüfen.";

    public int AenderungenVonAltenPcs => Aenderungen.Count(a => a.VonAltemPc);

    /// <param name="vorhanden">Die bisher unsignierte Konfiguration, die der Admin jetzt zum ersten Mal bestätigt.</param>
    /// <param name="verlauf">Änderungsverlauf dieses PCs.</param>
    /// <param name="geraete">Bekannte Geräte, für Raum und Stand der Software.</param>
    /// <param name="eigenerStand">Stand der Software dieses PCs; ältere oder unbekannte Stände gelten als „noch nicht aktualisiert“.</param>
    public static ErstbestaetigungDialog Aus(
        SharedConfig vorhanden, IReadOnlyList<ConfigHistoryEntry> verlauf, IReadOnlyList<DeviceEntry> geraete, DateTimeOffset jetzt, string eigenerStand)
    {
        var raumJeGeraet = geraete.ToDictionary(g => g.DeviceId, g => g);
        var gruppen = vorhanden.DeviceGroups.Where(g => g.Id != AppConstants.AllDevicesGroupId).Select(g => Bereinige(g.Name)).ToList();
        var alarmarten = vorhanden.AlarmProfiles.Select(p => Bereinige(p.Name)).ToList();
        var zugeordnet = vorhanden.DeviceAssignments
            .Select(a => $"{Bereinige(raumJeGeraet.GetValueOrDefault(a.Key)?.ComputerName ?? a.Key.ToString("D")[..8])}, {Bereinige(a.Value.RoomName)} {Bereinige(a.Value.RoomNumber)}".Trim())
            .ToList();
        var gesperrt = vorhanden.DeviceStatus
            .Where(s => s.Value.Blocked || s.Value.Removed || s.Value.LicenseOverride == LicenseOverride.ForceDisabled)
            .Select(s => Bereinige(raumJeGeraet.GetValueOrDefault(s.Key)?.ComputerName ?? s.Key.ToString("D")[..8]))
            .ToList();

        var grenze = jetzt.AddDays(-Tage);
        var aenderungen = verlauf
            .Where(e => e.ChangedAtUtc >= grenze)
            .OrderByDescending(e => e.ChangedAtUtc)
            .Select(e =>
            {
                var pc = raumJeGeraet.GetValueOrDefault(e.ChangedByDeviceId);
                return new AenderungsZeile(
                    e.ChangedAtUtc, Bereinige(e.ChangedByUser), Bereinige(pc?.ComputerName ?? e.ChangedByDeviceId.ToString("D")[..8]),
                    Bereinige(e.FieldPath), IstAelter(pc?.ProgramVersion, eigenerStand));
            })
            .ToList();

        var listen = new Dictionary<ErstbestaetigungListe, IReadOnlyList<string>>
        {
            [ErstbestaetigungListe.Gruppen] = gruppen,
            [ErstbestaetigungListe.Alarmarten] = alarmarten,
            [ErstbestaetigungListe.ZugeordneteGeraete] = zugeordnet,
            [ErstbestaetigungListe.GesperrteGeraete] = gesperrt,
            [ErstbestaetigungListe.Aenderungen] = aenderungen.Select(a => $"{a.ZeitpunktUtc.ToLocalTime():dd.MM.yyyy HH:mm} · {a.Wer} · {a.WelcherPc} · {a.Was}").ToList(),
        };
        var alte = aenderungen.Where(a => a.VonAltemPc).Select(a => a.WelcherPc).Distinct().ToList();
        return new ErstbestaetigungDialog(listen, aenderungen, alte);
    }

    /// <summary>Ob <paramref name="stand"/> älter als <paramref name="eigenerStand"/> oder unbekannt ist.</summary>
    public static bool IstAelter(string? stand, string eigenerStand) =>
        !Version.TryParse(stand, out var gesehen) || (Version.TryParse(eigenerStand, out var eigen) && gesehen < eigen);

    private static string Bereinige(string? text) => GeraeteZulassung.Bereinige(text);
}
