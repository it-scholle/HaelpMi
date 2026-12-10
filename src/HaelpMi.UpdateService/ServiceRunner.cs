using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.UpdateService;

namespace HaelpMi.UpdateService;

/// <summary>Die eigentliche Arbeit des Dienstes, aufgerufen erst nach der Meldung „läuft“ (oder im Konsolenbetrieb).</summary>
internal static class ServiceRunner
{
    public static void InstallCrashHooks() =>
        // Läuft als SYSTEM: Ein unbehandelter Fehler legt sonst die Update-Prüfung lahm, ohne dass eine Spur bleibt.
        CrashLogger.InstallProcessWideHooks(nameof(HaelpMi.UpdateService), UpdateServicePaths.ForThisMachine().DataFolder);

    /// <returns>0 nach geordnetem Ende, sonst 1.</returns>
    public static async Task<int> RunAsync(DateTimeOffset entered, CancellationToken stop)
    {
        try
        {
            InstallCrashHooks();
            await new UpdateServiceWorker().RunAsync(entered, stop);
            return 0;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            return 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            CrashLogger.Log(nameof(HaelpMi.UpdateService), "Dienst", ex);
            return 1;
        }
    }
}
