namespace HaelpMi.Core.Vertrauen;

/// <summary>Reihenfolge signierter Konfigurationen: (Epoche, Zähler), bei Gleichstand signierter Zeitpunkt, dann Geräte-ID.</summary>
/// <param name="Zeitpunkt">Signierte Angabe des Admin-Geräts; wird nie mit der eigenen Uhr verglichen.</param>
/// <param name="GeraeteId">Aus dem Ausweis des Unterzeichners, nicht aus dem Inhalt.</param>
public readonly record struct KonfigurationsStand(long Epoche, long Zaehler, DateTimeOffset Zeitpunkt, Guid GeraeteId) : IComparable<KonfigurationsStand>
{
    public int CompareTo(KonfigurationsStand anderer) =>
        (Epoche, Zaehler, Zeitpunkt, GeraeteId).CompareTo((anderer.Epoche, anderer.Zaehler, anderer.Zeitpunkt, anderer.GeraeteId));

    /// <param name="bekannt">Stand der geltenden signierten Konfiguration, falls vorhanden.</param>
    /// <returns><c>null</c>, wenn dieser Stand den bekannten ersetzt; <see cref="Ablehnungsgrund.Veraltet"/> auch bei gleichem Stand.</returns>
    public Ablehnungsgrund? PruefeUebernahme(KonfigurationsStand? bekannt, Vertrauensliste liste)
    {
        if (Epoche < 1 || Zaehler < 1)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (Epoche > liste.Epoche)
        {
            return Ablehnungsgrund.EpocheZuHoch;
        }

        return bekannt is { } alt && CompareTo(alt) <= 0 ? Ablehnungsgrund.Veraltet : null;
    }
}
