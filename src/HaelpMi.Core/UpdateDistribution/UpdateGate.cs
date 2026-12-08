using System.Text.Json;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;

namespace HaelpMi.Core.UpdateDistribution;

public sealed class UpdateGateOptions
{
    /// <summary>Wie oft der Nutzer „Später“ wählen darf, bevor das Update trotzdem beginnt.</summary>
    public int MaxPostponements { get; init; } = 3;

    public TimeSpan PostponeFor { get; init; } = TimeSpan.FromHours(1);

    /// <summary>Zufällige Wartezeit vor dem Abruf, damit nicht alle PCs gleichzeitig laden.</summary>
    public (int MinSeconds, int MaxSeconds) Jitter { get; init; } = AppConstants.UpdatePullJitter;
}

public enum GateStep
{
    /// <summary>Es läuft ein Alarm. Nichts geschieht, bis er beendet ist (<see cref="UpdateCoordinator.OnAlarmEnded"/>).</summary>
    WaitForAlarmEnd,

    /// <summary>Hinweis „Update wird eingespielt“ mit „Jetzt“ und „Später“ zeigen.</summary>
    AskUser,

    /// <summary>Der Nutzer hat „Später“ gewählt.</summary>
    PostponedUntil,

    Proceed,
}

public sealed record GateDecision(GateStep Step, DateTimeOffset? Until = null, int PostponementsLeft = 0);

/// <summary>
/// Entscheidet, ob ein Update jetzt beginnen darf: nie während eines Alarms, vorher ein Hinweis mit „Später“ (begrenzt oft).
/// Nach Ablauf des letzten „Später“ beginnt das Update ohne weiteren Hinweis, damit ein PC nicht dauerhaft zurückbleibt. Ohne Nutzer am PC gibt es
/// keinen Hinweis; dann gilt die Wartezeit, nicht der Hinweis (<c>interactive</c>).
/// </summary>
public sealed class UpdateGate(Func<bool> alarmActive, TimeProvider clock, UpdateGateOptions options, string stateFile)
{
    private readonly object _lock = new();

    public GateDecision Decide(string version, bool interactive = true)
    {
        if (alarmActive())
        {
            return new GateDecision(GateStep.WaitForAlarmEnd);
        }

        lock (_lock)
        {
            var state = Load(version);
            var left = Math.Max(0, options.MaxPostponements - state.Postponements);
            if (state.PostponedUntil is { } until && until > clock.GetUtcNow() && !state.Accepted)
            {
                return new GateDecision(GateStep.PostponedUntil, until, left);
            }

            return state.Accepted || !interactive || left == 0
                ? new GateDecision(GateStep.Proceed)
                : new GateDecision(GateStep.AskUser, null, left);
        }
    }

    /// <summary>Der Nutzer wählt „Später“.</summary>
    public DateTimeOffset Postpone(string version)
    {
        lock (_lock)
        {
            var state = Load(version);
            state.Postponements++;
            state.PostponedUntil = clock.GetUtcNow() + options.PostponeFor;
            JsonFileStore.Save(stateFile, state);
            return state.PostponedUntil.Value;
        }
    }

    /// <summary>Der Nutzer wählt „Jetzt aktualisieren“.</summary>
    public void Accept(string version)
    {
        lock (_lock)
        {
            var state = Load(version);
            state.Accepted = true;
            JsonFileStore.Save(stateFile, state);
        }
    }

    public TimeSpan NextJitter(Random? random = null) =>
        TimeSpan.FromSeconds((random ?? Random.Shared).Next(options.Jitter.MinSeconds, options.Jitter.MaxSeconds + 1));

    private State Load(string version)
    {
        try
        {
            return JsonFileStore.Load<State>(stateFile) is { } state && state.Version == version ? state : new State { Version = version };
        }
        catch (JsonException)
        {
            return new State { Version = version };
        }
    }

    private sealed class State
    {
        public string Version { get; set; } = "";

        public int Postponements { get; set; }

        public DateTimeOffset? PostponedUntil { get; set; }

        public bool Accepted { get; set; }
    }
}
