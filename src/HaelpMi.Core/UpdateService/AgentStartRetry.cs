namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Startet einen Agent und startet ihn neu, wenn der Prozess in den ersten Sekunden verschwindet. Auf Testgeräten verschwand der
/// vom Update-Helfer gestartete Agent gelegentlich binnen 0,5 s ohne Log; ohne Wiederholung scheiterte dann der ganze Selbsttest
/// und das Update wurde zurückgenommen.
/// </summary>
public static class AgentStartRetry
{
    /// <param name="start">Startet den Agent, liefert die Prozess-ID oder <c>null</c> (niemand angemeldet).</param>
    /// <param name="survives">Wartet die Frist ab und sagt, ob der Prozess mit dieser ID noch läuft.</param>
    /// <param name="pause">Pause vor einem erneuten Start.</param>
    /// <param name="onRetry">Wird vor jedem erneuten Start mit der Nummer des gescheiterten Versuchs gerufen (Protokoll).</param>
    /// <returns>Die ID des laufenden Prozesses; nach dem letzten Versuch die zuletzt gestartete ID, auch wenn sie nicht überlebt hat.</returns>
    public static int? Start(Func<int?> start, Func<int, bool> survives, Action pause, int maxAttempts, Action<int, int>? onRetry = null)
    {
        int? pid = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            pid = start();
            if (pid is not { } id || survives(id) || attempt == maxAttempts)
            {
                return pid;
            }

            onRetry?.Invoke(attempt, id);
            pause();
        }

        return pid;
    }
}
