namespace HaelpMi.Core.UpdateService;

public enum HelperOutcome
{
    NothingToDo,

    /// <summary>Nichts war verändert; das Update wurde nicht begonnen.</summary>
    Aborted,

    Succeeded,
    RolledBack,

    /// <summary>Der Rückweg ist nach mehreren Versuchen gescheitert. Das Journal bleibt, die Aufgabe ist entfernt; der Status nennt das Ergebnis, ein Admin muss reparieren.</summary>
    RollbackFailed,
}

public sealed class HelperOptions
{
    public TimeSpan InstallerTimeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Plan: Selbsttest binnen 2 Minuten.</summary>
    public TimeSpan SelfTestTimeout { get; init; } = TimeSpan.FromMinutes(2);

    public TimeSpan SelfTestPollInterval { get; init; } = TimeSpan.FromMilliseconds(500);

    public int MaxRollbackAttempts { get; init; } = 3;
}

/// <summary>
/// Führt ein Update aus dem Journal aus oder macht es rückgängig: Installer starten, Dienst und Agents starten, Selbsttest,
/// bei jedem Fehler, jeder Zeitüberschreitung und nach jedem Absturz den alten Stand zurückspielen. Läuft aus der Sicherung der
/// bisherigen Dienst-Version, damit der Austausch des Programmordners den Helfer nicht trifft.
/// Der Rückweg nutzt nur die lokale, geschützte Sicherung; er ist kein Downgrade von außen.
/// </summary>
public sealed class UpdateHelper(
    UpdateServicePaths paths,
    IUpdateEnvironment env,
    UpdateJournalStore journal,
    ServiceStateStore state,
    AgentHandshake handshake,
    ServiceAuditLog audit,
    HelperOptions options,
    TimeProvider clock,
    Action<TimeSpan> sleep)
{
    private const string Module = "UpdateHelper";

    /// <param name="afterRestart"><c>true</c>, wenn die Aufgabe „beim Hochfahren fortsetzen“ den Helfer startet; <c>false</c> bei der direkten Übergabe vom Dienst.</param>
    public HelperOutcome Run(bool afterRestart)
    {
        if (journal.Load() is not { } data)
        {
            return HelperOutcome.NothingToDo;
        }

        return data.Phase switch
        {
            // Bis hierher ist am Programmordner nichts verändert. Nach einem Neustart nicht blind installieren: Die Prüfung
            // des Dienstes ist Stunden alt, das Update läuft nur nach einer neuen Anfrage.
            UpdatePhase.Prepared => Abort(data),
            UpdatePhase.BackedUp when afterRestart => Abort(data),
            UpdatePhase.BackedUp => Install(data),
            UpdatePhase.Installing => Rollback(data, "InstallationUnterbrochen"),
            UpdatePhase.Installed or UpdatePhase.Started => Continue(data, afterRestart),
            UpdatePhase.RollingBack => Rollback(data, data.FailureCode ?? "RueckwegUnterbrochen"),
            UpdatePhase.Succeeded => Finish(data, success: true),
            UpdatePhase.RolledBack => Finish(data, success: false),
            _ => Rollback(data, "UnbekannteStufe"),
        };
    }

    private HelperOutcome Install(UpdateJournalData data)
    {
        var packageFile = PackageFileFor(data);
        if (!env.PackageMatches(packageFile, data.PackageSha256))
        {
            audit.Append(Module, "update.aborted", data.Version, data.FromVersion, data.FromVersion, "PaketVeraendert");
            return Abort(data, "PaketVeraendert");
        }

        Advance(data, UpdatePhase.Installing);
        env.StopAgentsAndService();

        var exitCode = env.RunInstaller(packageFile, options.InstallerTimeout);
        if (exitCode != 0)
        {
            return Rollback(data, exitCode == -1 ? "InstallerZeitueberschreitung" : $"InstallerExit{exitCode}");
        }

        Advance(data, UpdatePhase.Installed);
        return Continue(data, afterRestart: false);
    }

    private HelperOutcome Continue(UpdateJournalData data, bool afterRestart)
    {
        try
        {
            env.StartService();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            audit.Append(Module, "update.step.failed", data.Version, "-", "-", $"DienstStart:{ex.GetType().Name}");
            return Rollback(data, "DienstStartFehlgeschlagen");
        }

        // Nach einem Neustart gibt es die alten Sitzungen meist nicht mehr; dann startet die Autostart-Aufgabe die Agents bei der
        // Anmeldung, und es gibt nichts zu erwarten.
        var sessions = afterRestart ? env.SessionsStillPresent(data.AgentSessions) : data.AgentSessions;
        var tokens = sessions.ToDictionary(s => s, _ => AgentHandshake.NewToken());
        handshake.Expect([.. tokens.Select(t => new ExpectedAgent(t.Key, AgentHandshake.HashOf(t.Value)))]);

        var started = new List<StartedAgent>();
        foreach (var (session, token) in tokens)
        {
            try
            {
                if (env.StartAgent(session, token) is { } agent)
                {
                    started.Add(agent);
                    audit.Append(Module, "update.agent.started", data.Version, "-", "-", $"Sitzung {agent.SessionId}, Prozess {agent.ProcessId}");
                }
                else
                {
                    audit.Append(Module, "update.agent.started", data.Version, "-", "-", $"Sitzung {session}: kein Agent gestartet");
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                audit.Append(Module, "update.step.failed", data.Version, "-", "-", $"AgentStart:{session}:{ex.GetType().Name}");
                return Rollback(data, "AgentStartFehlgeschlagen");
            }
        }

        Advance(data, UpdatePhase.Started);
        return WaitForSelfTest(data, started);
    }

    private HelperOutcome WaitForSelfTest(UpdateJournalData data, IReadOnlyList<StartedAgent> started)
    {
        var begin = clock.GetTimestamp();
        SelfTestResult result;
        while (!(result = env.SelfTest(data.Version, started, handshake.Ready())).Passed)
        {
            if (clock.GetElapsedTime(begin) > options.SelfTestTimeout)
            {
                audit.Append(Module, "update.selftest.failed", data.Version, "-", "-", result.ToString());
                return Rollback(data, "SelbsttestFehlgeschlagen");
            }

            sleep(options.SelfTestPollInterval);
        }

        Advance(data, UpdatePhase.Succeeded);
        audit.Append(Module, "update.installed", data.Version, data.FromVersion, data.Version, "OK");
        return Finish(data, success: true);
    }

    private HelperOutcome Rollback(UpdateJournalData data, string code)
    {
        data.FailureCode = code;
        data.RollbackAttempts++;
        Advance(data, UpdatePhase.RollingBack);
        if (data.RollbackAttempts > options.MaxRollbackAttempts)
        {
            // Der Rückweg ist mehrfach gescheitert. Weitere Versuche beim nächsten Start würden nur wieder Agents beenden.
            audit.Append(Module, "update.rollback.failed", data.Version, data.Version, data.FromVersion, $"{code}:ZuvieleVersuche");
            env.RemoveResumeTask();
            journal.SaveResult(new UpdateResult(data.Version, false, $"{code}:RueckwegGescheitert", clock.GetUtcNow()));
            return HelperOutcome.RollbackFailed;
        }

        try
        {
            env.StopAgentsAndService();
            env.RestoreProgramFolder();
            env.RestoreRegistry();
            state.RecordFailedVersion(data.Version);
            env.StartService();
            foreach (var session in data.AgentSessions)
            {
                env.StartAgent(session, readyToken: null);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            audit.Append(Module, "update.rollback.failed", data.Version, data.Version, data.FromVersion, $"{code}:{ex.GetType().Name}");
            return HelperOutcome.RollbackFailed;
        }

        Advance(data, UpdatePhase.RolledBack);
        audit.Append(Module, "update.rolledback", data.Version, data.Version, data.FromVersion, code);
        return Finish(data, success: false);
    }

    private HelperOutcome Abort(UpdateJournalData data, string code = "Abgebrochen")
    {
        env.RemoveResumeTask();
        journal.SaveResult(new UpdateResult(data.Version, false, code, clock.GetUtcNow()));
        journal.Delete();
        return HelperOutcome.Aborted;
    }

    private HelperOutcome Finish(UpdateJournalData data, bool success)
    {
        journal.SaveResult(new UpdateResult(data.Version, success, success ? "OK" : data.FailureCode ?? "Rueckweg", clock.GetUtcNow()));
        env.RemoveResumeTask();
        journal.Delete();
        return success ? HelperOutcome.Succeeded : HelperOutcome.RolledBack;
    }

    private void Advance(UpdateJournalData data, UpdatePhase phase)
    {
        data.Phase = phase;
        journal.Save(data);
    }

    private string PackageFileFor(UpdateJournalData data)
    {
        if (!UpdateApproval.IsVersion(data.Version))
        {
            throw new InvalidDataException("Die Version im Journal ist ungültig.");
        }

        return paths.PackageFile(data.Version);
    }
}
