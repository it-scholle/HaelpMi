using System.ServiceProcess;

namespace HaelpMi.UpdateService;

/// <summary>
/// Startet Dienst, Helfer oder Konsolenbetrieb. Im Dienstbetrieb ist <see cref="ServiceBase.Run(ServiceBase)"/> der erste Aufruf: Windows gibt
/// einem Dienst nur 30 s vom Prozessstart bis zu dieser Meldung (Fehler 1053). Je mehr Dateien vorher geladen werden, desto mehr Zeit
/// geht auf PCs mit Echtzeitscan verloren; deshalb läuft alles Weitere erst nach <see cref="UpdateServiceHost.OnStart"/>.
/// </summary>
internal static class ServiceEntry
{
    public static int Run(string[] args)
    {
        var entered = DateTimeOffset.UtcNow;
        if (args.Contains("--helper"))
        {
            return RunHelper(afterRestart: args.Contains("--resume"));
        }

        if (Environment.UserInteractive)
        {
            return RunInConsole(entered);
        }

        ServiceBase.Run(new UpdateServiceHost(entered));
        return 0;
    }

    private static int RunHelper(bool afterRestart)
    {
        ServiceRunner.InstallCrashHooks();
        return HelperRunner.Run(afterRestart);
    }

    private static int RunInConsole(DateTimeOffset entered)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        return ServiceRunner.RunAsync(entered, stop.Token).GetAwaiter().GetResult();
    }
}
