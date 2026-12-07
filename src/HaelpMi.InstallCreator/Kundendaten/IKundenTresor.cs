namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Verschlüsselte Ablage der Kundendaten; in Tests durch eine Attrappe ersetzt.</summary>
internal interface IKundenTresor
{
    /// <returns>null, wenn der Tresor noch keine Kundendaten enthält.</returns>
    Task<KundenDaten?> LadenAsync();

    /// <summary>Schreibt und liest zur Kontrolle zurück.</summary>
    /// <param name="erwarteteSchreibId">Stand, auf dem die Änderung beruht; null, wenn es noch keinen Eintrag gab.</param>
    /// <exception cref="TresorKonfliktException">Im Tresor liegt inzwischen ein anderer Stand.</exception>
    Task SpeichernAsync(KundenDaten daten, Guid? erwarteteSchreibId);
}

/// <summary>Meldung ist für die Oberfläche bestimmt und enthält nie Passwörter, Schlüssel oder Tresorinhalte.</summary>
internal class TresorException(string meldung) : Exception(meldung);

internal sealed class TresorKonfliktException()
    : TresorException("Die Kundendaten wurden gleichzeitig auf einem anderen Rechner geändert. Bitte noch einmal versuchen.");

/// <summary>Das Konto verlangt einen zweiten Faktor, und es wurde kein Code mitgegeben.</summary>
internal sealed class ZweiterFaktorException()
    : TresorException("Dein Konto verlangt einen zweiten Faktor. Bitte den Code eingeben und erneut anmelden.");
