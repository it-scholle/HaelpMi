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

    /// <summary>Das Geräteverzeichnis nennt für diese Geräte-ID einen anderen Schlüssel.</summary>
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

    /// <summary>Die Freigabe gilt nur für ein anderes Gerät.</summary>
    GeltungsbereichFremd,

    /// <summary>Das Paket steht nicht in der Liste der Freigabe, oder Version oder Hash weichen ab.</summary>
    PaketNichtFreigegeben,

    /// <summary>Keine oder eine unpassende Aktualitätsantwort (falsche oder verbrauchte Challenge, anderer Stand).</summary>
    AktualitaetFehlt,

    /// <summary>Die Aktualitätsantwort stammt von einem Gerät, das die Freigabe nicht als Verteiler nennt.</summary>
    KeinVerteiler,
}
