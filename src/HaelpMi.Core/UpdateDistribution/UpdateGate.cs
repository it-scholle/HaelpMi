using HaelpMi.Core.Models;

namespace HaelpMi.Core.UpdateDistribution;

public sealed class UpdateGateOptions
{
    /// <summary>Sperrzeit nach dem Ende eines Alarms: Nachalarme und Quittungen folgen oft kurz danach.</summary>
    public TimeSpan QuietAfterAlarm { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>Zufällige Wartezeit vor dem Abruf, damit nicht alle PCs gleichzeitig laden.</summary>
    public (int MinSeconds, int MaxSeconds) Jitter { get; init; } = AppConstants.UpdatePullJitter;
}

public enum GateStep
{
    /// <summary>Es läuft ein Alarm oder die Sperrzeit danach. Das Update beginnt erst danach (<see cref="GateDecision.Until"/>, sonst bei <see cref="UpdateCoordinator.OnAlarmEnded"/>).</summary>
    WaitForAlarmEnd,

    Proceed,
}

/// <param name="Until">Ende der Sperrzeit nach einem Alarm; <c>null</c>, solange der Alarm selbst noch läuft.</param>
public sealed record GateDecision(GateStep Step, DateTimeOffset? Until = null);

/// <summary>
/// Entscheidet, ob ein Update jetzt beginnen darf: nie während eines Alarms und nicht in der Sperrzeit danach. Es gibt keinen Hinweis
/// und keine Auswahl am PC; der Admin hat das Update ausgelöst.
/// </summary>
public sealed class UpdateGate(Func<bool> alarmActive, TimeProvider clock, UpdateGateOptions options)
{
    private readonly object _lock = new();
    private DateTimeOffset? _lastAlarmEnd;

    /// <summary>Wird gemeldet, wenn ein Alarm endet; ab da läuft die Sperrzeit.</summary>
    public void NoteAlarmEnded()
    {
        lock (_lock)
        {
            _lastAlarmEnd = clock.GetUtcNow();
        }
    }

    public GateDecision Decide()
    {
        if (alarmActive())
        {
            return new GateDecision(GateStep.WaitForAlarmEnd);
        }

        lock (_lock)
        {
            return _lastAlarmEnd is { } end && end + options.QuietAfterAlarm is var until && until > clock.GetUtcNow()
                ? new GateDecision(GateStep.WaitForAlarmEnd, until)
                : new GateDecision(GateStep.Proceed);
        }
    }

    /// <summary>Die letzte Frage vor dem Beenden des Agents (der Dienst fragt per Pipe).</summary>
    public bool AlarmBlocked() => Decide().Step == GateStep.WaitForAlarmEnd;

    public TimeSpan NextJitter(Random? random = null) =>
        TimeSpan.FromSeconds((random ?? Random.Shared).Next(options.Jitter.MinSeconds, options.Jitter.MaxSeconds + 1));
}
