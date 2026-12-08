using HaelpMi.Core.UpdateService;
using HaelpMi.Core.UpdateService.Windows;

namespace HaelpMi.UpdateService;

/// <summary>
/// Einstieg des Helfers (<c>--helper</c>, <c>--resume</c>). Läuft aus der Sicherung der bisherigen Dienst-Version, nie aus dem
/// Programmordner, den der Installer gerade ersetzt.
/// </summary>
internal static class HelperRunner
{
    public static int Run(bool afterRestart)
    {
        var paths = UpdateServicePaths.ForThisMachine();
        var composition = new ServiceComposition(paths);
        try
        {
            ProcessHardening.EnableRedirectionGuard();
            var environment = new WindowsUpdateEnvironment(paths, () => QueryStatus());
            var outcome = composition.CreateHelper(environment, TimeProvider.System).Run(afterRestart);
            composition.Log.Info("Helfer", $"Ergebnis: {outcome}");
            return outcome is HelperOutcome.RollbackFailed ? 3 : 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Das Journal bleibt; die Aufgabe „beim Hochfahren fortsetzen“ versucht es beim nächsten Start erneut.
            composition.Log.Error("Helfer", "Der Helfer ist abgebrochen.", ex);
            return 2;
        }
    }

    private static ServiceStatus? QueryStatus()
    {
        try
        {
            return new UpdateServiceClient().GetStatusAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
