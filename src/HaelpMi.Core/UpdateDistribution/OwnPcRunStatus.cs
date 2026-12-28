using HaelpMi.Core.UpdateService;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>
/// Wie lange und wie sauber dieser PC das freigegebene Update schon betreibt. Der Admin sieht das vor „Für alle PCs freigeben“.
/// Alles wird lokal berechnet (Ergebnis des Update-Dienstes und Betriebs-Log), es geht nichts über das Netz. Nur ein Hinweis:
/// <see cref="ApprovalIssuer"/> verlangt nur, dass dieser PC die neueste Version betreibt, nie eine Mindestlaufzeit.
/// </summary>
/// <param name="Version">Die auf diesem PC installierte Version.</param>
/// <param name="RunningSince">Zeitpunkt des erfolgreichen Selbsttests; <c>null</c>, wenn er nicht bekannt ist (z. B. manuell installiert).</param>
/// <param name="Runtime">Laufzeit seit <paramref name="RunningSince"/>; <c>null</c>, wenn unbekannt.</param>
/// <param name="ErrorCount">FEHLER-Einträge im Betriebs-Log seit <paramref name="RunningSince"/>; 0, wenn die Laufzeit unbekannt ist.</param>
/// <param name="MinimumReached">Die Laufzeit hat <see cref="MinimumRuntime"/> erreicht.</param>
public sealed record OwnPcRunStatus(string Version, DateTimeOffset? RunningSince, TimeSpan? Runtime, int ErrorCount, bool MinimumReached)
{
    /// <summary>Empfohlene Mindestlaufzeit vor der Freigabe für alle PCs; nur ein Hinweis, kein Zwang.</summary>
    public static readonly TimeSpan MinimumRuntime = TimeSpan.FromMinutes(30);

    /// <summary>Der Dialog soll zur Vorsicht raten: zu kurze oder unbekannte Laufzeit oder Fehler seit dem Start.</summary>
    public bool ShouldWarn => !MinimumReached || ErrorCount > 0;

    /// <param name="installedVersion">Version, die dieser PC betreibt.</param>
    /// <param name="lastResult">Letztes Ergebnis des Update-Dienstes (<see cref="ServiceStatus.LastResult"/>).</param>
    /// <param name="countErrors">Zählt FEHLER-Einträge seit dem übergebenen Zeitpunkt.</param>
    public static OwnPcRunStatus Build(
        string installedVersion, UpdateResult? lastResult, DateTimeOffset now, Func<DateTimeOffset, int> countErrors, TimeSpan? minimum = null)
    {
        if (lastResult is not { Success: true } result || result.Version != installedVersion)
        {
            return new OwnPcRunStatus(installedVersion, null, null, 0, false);
        }

        var runtime = now > result.Time ? now - result.Time : TimeSpan.Zero;
        return new OwnPcRunStatus(installedVersion, result.Time, runtime, countErrors(result.Time), runtime >= (minimum ?? MinimumRuntime));
    }
}
