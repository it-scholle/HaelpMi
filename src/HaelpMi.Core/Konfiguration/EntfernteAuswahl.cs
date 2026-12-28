namespace HaelpMi.Core.Konfiguration;

/// <summary>Ein ausgewählter Eintrag kann verschwinden, ohne dass jemand die Auswahl wechselt (Rückgängig, Stand eines anderen Admin-PCs).</summary>
public static class EntfernteAuswahl
{
    /// <summary>Gibt die Bearbeitungssperre eines verschwundenen Eintrags frei.</summary>
    /// <returns>Ist der ausgewählte Eintrag verschwunden? Dann darf er bzw. sein Nachrücker nicht ohne neue Sperre bearbeitbar sein.</returns>
    public static bool Verwerfen(Guid? auswahl, ref Guid? sperre, IEnumerable<Guid> vorhanden, Action<Guid> freigeben)
    {
        var ids = vorhanden.ToHashSet();
        if (sperre is { } gehalten && !ids.Contains(gehalten))
        {
            freigeben(gehalten);
            sperre = null;
        }

        return auswahl is { } gewaehlt && !ids.Contains(gewaehlt);
    }
}
