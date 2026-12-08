namespace HaelpMi.Core.Networking;

/// <summary>Reihenfolge von Konfigurationsständen: erst die Epoche, dann der Zähler. Epoche 0 steht für „unsigniert“ (0.46.1).</summary>
internal static class ConfigStand
{
    /// <returns>Kleiner als 0, wenn der erste Stand älter ist, 0 bei Gleichstand, sonst größer als 0.</returns>
    public static int Vergleiche(long epoche, long zaehler, long andereEpoche, long andererZaehler) =>
        (epoche, zaehler).CompareTo((andereEpoche, andererZaehler));
}
