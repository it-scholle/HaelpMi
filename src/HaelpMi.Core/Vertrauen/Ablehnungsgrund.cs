namespace HaelpMi.Core.Vertrauen;

/// <summary>Warum eine signierte Angabe nicht gilt. Für Protokoll und Tests; dem Absender wird der Grund nie mitgeteilt.</summary>
public enum Ablehnungsgrund
{
    ZuGross,
    Beschaedigt,
    UnbekannteFormatversion,
    FalscheArt,
    FalscheKundengruppe,
    AusweisUngueltig,
    SignaturUngueltig,
    FalscheRolle,
    AusweisGesperrt,
    AusstellerGesperrt,

    /// <summary>Das gültige Geräteverzeichnis nennt für diese Geräte-ID einen anderen Schlüssel.</summary>
    AndererSchluesselImVerzeichnis,

    InhaltUngueltig,
    UnbekanntePflichtangabe,

    /// <summary>Älter als der schon bekannte Stand (Replay).</summary>
    Veraltet,

    /// <summary>Gleiche Nummer wie der bekannte Stand, aber anderer Inhalt.</summary>
    Widerspruch,

    EpocheZuHoch,
    EpocheVeraltet,
    Gestoppt,
}
