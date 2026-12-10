using System.ServiceProcess;

namespace HaelpMi.UpdateService;

/// <summary>Die Anbindung an den Dienststeuerungs-Manager. <see cref="OnStart"/> kehrt sofort zurück, die Arbeit läuft auf einem eigenen Thread.</summary>
internal sealed class UpdateServiceHost : ServiceBase
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(10);

    private readonly DateTimeOffset _entered;
    private readonly CancellationTokenSource _stop = new();
    private Task? _run;
    private volatile bool _stoppedByError;

    public UpdateServiceHost(DateTimeOffset entered)
    {
        _entered = entered;
        // Der Name ist eine Konstante und wird eingesetzt, lädt also Core noch nicht. Er muss zu Installer und UpdateServicePaths passen.
        ServiceName = HaelpMi.Core.UpdateService.UpdateServicePaths.ServiceName;
        CanStop = true;
        // Der Dienst führt ein eigenes Log; die Quelle im Ereignisprotokoll anzulegen wäre ein weiterer Zugriff vor „läuft“.
        AutoLog = false;
    }

    protected override void OnStart(string[] args) => _run = Task.Run(RunAsync);

    protected override void OnStop()
    {
        _stop.Cancel();
        if (_stoppedByError)
        {
            // Der Stopp kommt aus RunAsync selbst; auf diesen Task zu warten würde nur bis zum Zeitlimit blockieren.
            return;
        }

        try
        {
            _run?.Wait(StopWait);
        }
        catch (AggregateException)
        {
            // Der Fehler steht schon in RunAsync im Log.
        }
    }

    private async Task RunAsync()
    {
        var exitCode = await ServiceRunner.RunAsync(_entered, _stop.Token);
        if (!_stop.IsCancellationRequested)
        {
            // Die Arbeit endete von selbst (Fehler): Dienst mit Fehlercode beenden, statt untätig als „läuft“ stehenzubleiben.
            _stoppedByError = true;
            ExitCode = exitCode == 0 ? 1 : exitCode;
            Stop();
        }
    }
}
