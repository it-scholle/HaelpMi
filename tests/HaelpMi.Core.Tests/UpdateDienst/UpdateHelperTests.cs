using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>
/// Ablauf von Vorbereitung, Installation, Selbsttest und Rückweg gegen eine nachgestellte Umgebung. Der wichtigste Test bricht
/// an jeder Stelle ab (auch während des Rückwegs) und verlangt danach einen vollständigen alten oder neuen Stand.
/// </summary>
public sealed class UpdateHelperTests : IDisposable
{
    private static readonly UpdateJob Job = new("1.0.1", "0.48.28", new string('a', 64), 100);

    private readonly UpdateKit _kit = new();
    private readonly FakeUpdateEnvironment _env = new();
    private readonly UpdateJournalStore _journal;
    private readonly AgentHandshake _handshake;

    public UpdateHelperTests()
    {
        _journal = new UpdateJournalStore(_kit.Paths.JournalFile, _kit.Paths.ResultFile);
        _handshake = new AgentHandshake(_kit.Paths.ExpectedAgentsFile, _kit.Paths.ReadyAgentsFile);
    }

    public void Dispose() => _kit.Dispose();

    private UpdatePreparer Preparer(IUpdateEnvironment? env = null) => new(_kit.Paths, env ?? _env, _journal, _kit.Audit);

    private UpdateHelper Helper(IUpdateEnvironment? env = null) =>
        new(_kit.Paths, env ?? _env, _journal, _kit.State, _handshake, _kit.Audit, new HelperOptions(), _kit.Clock, _kit.Clock.Advance);

    [Fact]
    public void Erfolg_SichertErst_InstalliertDann_StartetAgentsInJederSitzung()
    {
        Preparer().Prepare(Job);
        var outcome = Helper().Run(afterRestart: false);

        Assert.Equal(HelperOutcome.Succeeded, outcome);
        Assert.Equal("neu", _env.ProgramFolder);
        Assert.Equal("neu", _env.Registry);
        Assert.Equal([1001, 1002], _env.StartedAgents.Select(a => a.ProcessId));
        Assert.False(_env.ResumeTask);
        Assert.Null(_journal.Load());
        Assert.Equal(new UpdateResult("1.0.1", true, "OK", _kit.Clock.GetUtcNow()), _journal.LoadResult());
        var calls = _env.Calls;
        Assert.True(calls.IndexOf("BackupProgramFolder") < calls.IndexOf("CreateResumeTask"));
        Assert.True(calls.IndexOf("CreateResumeTask") < calls.IndexOf("RunInstaller"));
    }

    [Fact]
    public void Agents_BekommenEinenEinmaligenWert_DerNurAlsHashAufDerPlatteSteht()
    {
        Preparer().Prepare(Job);
        Helper().Run(afterRestart: false);

        Assert.NotNull(_env.LastToken);
        Assert.DoesNotContain(_env.LastToken, File.ReadAllText(_kit.Paths.ExpectedAgentsFile));
        Assert.Equal(2, _handshake.Expected().Count);
    }

    [Fact]
    public void FehlerhaftesPaket_InstallerFehlschlag_StelltDenAltenStandWiederHer()
    {
        _env.InstallerExit = 1603;
        Preparer().Prepare(Job);

        Assert.Equal(HelperOutcome.RolledBack, Helper().Run(afterRestart: false));
        AssertOldStateRunning();
        Assert.Equal("InstallerExit1603", _journal.LoadResult()!.Code);
        Assert.Contains("1.0.1", _kit.State.Load().FailedVersions);
    }

    [Fact]
    public void InstallerZeitueberschreitung_FuehrtZumRueckweg()
    {
        _env.InstallerExit = -1;
        Preparer().Prepare(Job);

        Assert.Equal(HelperOutcome.RolledBack, Helper().Run(afterRestart: false));
        Assert.Equal("InstallerZeitueberschreitung", _journal.LoadResult()!.Code);
        AssertOldStateRunning();
    }

    [Fact]
    public void SelbsttestScheitertNachZweiMinuten_FuehrtZumRueckweg_AlteAgentsLaufenWieder()
    {
        _env.SelfTestPasses = false;
        Preparer().Prepare(Job);

        Assert.Equal(HelperOutcome.RolledBack, Helper().Run(afterRestart: false));
        Assert.Equal("SelbsttestFehlgeschlagen", _journal.LoadResult()!.Code);
        AssertOldStateRunning();
        Assert.True(_kit.Clock.GetUtcNow() >= new DateTimeOffset(2026, 12, 8, 12, 2, 0, TimeSpan.Zero));
        Assert.Equal([1, 2], _env.StartedAgents.Select(a => a.SessionId));
    }

    [Fact]
    public void DienstStartScheitert_UndAgentStartScheitert_FuehrenZumRueckweg()
    {
        _env.FailServiceStart = true;
        Preparer().Prepare(Job);
        Assert.Equal(HelperOutcome.RollbackFailed, Helper().Run(afterRestart: false));
        Assert.Equal(UpdatePhase.RollingBack, _journal.Load()!.Phase);
    }

    [Fact]
    public void AgentStartScheitert_RueckwegStelltDenAltenStandHer()
    {
        _env.FailAgentStartInSession2 = true;
        Preparer().Prepare(Job);

        Assert.Equal(HelperOutcome.RollbackFailed, Helper().Run(afterRestart: false));
        // Der Rückweg scheitert hier ebenfalls im Start des Agents in Sitzung 2; das Journal bleibt für den nächsten Versuch.
        Assert.Equal("alt", _env.ProgramFolder);
        Assert.NotNull(_journal.Load());
    }

    [Fact]
    public void PaketVeraendertNachDerPruefung_WirdNichtInstalliert()
    {
        _env.PackageOk = false;
        Preparer().Prepare(Job);

        Assert.Equal(HelperOutcome.Aborted, Helper().Run(afterRestart: false));
        Assert.Equal("alt", _env.ProgramFolder);
        Assert.DoesNotContain("RunInstaller", _env.Calls);
    }

    [Fact]
    public void RueckwegScheitertEinmal_NaechsterStartVersuchtEsErneut_NachDreiVersuchenIstSchluss()
    {
        _env.InstallerExit = 1;
        _env.FailRestoreOnce = true;
        Preparer().Prepare(Job);

        Assert.Equal(HelperOutcome.RollbackFailed, Helper().Run(afterRestart: false));
        Assert.Equal(HelperOutcome.RolledBack, Helper().Run(afterRestart: true));
        AssertOldStateRunning();

        // Gegenprobe der Obergrenze: Ein Rückweg, der immer scheitert, endet nach drei Versuchen und lässt die Aufgabe nicht ewig laufen.
        var always = new FakeUpdateEnvironment { InstallerExit = 1 };
        var failing = new FailingRestoreEnvironment(always);
        Preparer(failing).Prepare(Job);
        HelperOutcome last = default;
        for (var i = 0; i < 6; i++)
        {
            last = Helper(failing).Run(afterRestart: i > 0);
        }

        Assert.False(always.ResumeTask);
        Assert.Contains("RueckwegGescheitert", _journal.LoadResult()!.Code);
        Assert.Equal(HelperOutcome.RollbackFailed, last);
    }

    [Fact]
    public void NachNeustart_OhneAngemeldeteNutzer_BrauchtKeinBereitUndGeltenderSelbsttestEntscheidet()
    {
        Preparer().Prepare(Job);
        var data = _journal.Load()!;
        data.Phase = UpdatePhase.Installed;
        _journal.Save(data);
        _env.ProgramFolder = "neu";
        _env.PresentSessions = [];

        Assert.Equal(HelperOutcome.Succeeded, Helper().Run(afterRestart: true));
        Assert.Empty(_env.StartedAgents);
    }

    [Fact]
    public void NachNeustart_VorDemInstaller_WirdNichtBlindInstalliert()
    {
        Preparer().Prepare(Job);

        Assert.Equal(HelperOutcome.Aborted, Helper().Run(afterRestart: true));
        Assert.DoesNotContain("RunInstaller", _env.Calls);
        Assert.Equal("alt", _env.ProgramFolder);
        Assert.False(_env.ResumeTask);
    }

    [Fact]
    public void KeinJournal_IstNichtsZuTun() => Assert.Equal(HelperOutcome.NothingToDo, Helper().Run(afterRestart: true));

    [Theory]
    [InlineData(UpdatePhase.Prepared, "alt", false)]
    [InlineData(UpdatePhase.BackedUp, "alt", false)]
    [InlineData(UpdatePhase.Installing, "halb", false)]
    [InlineData(UpdatePhase.Installing, "neu", false)]
    [InlineData(UpdatePhase.Installed, "neu", true)]
    [InlineData(UpdatePhase.Started, "neu", true)]
    [InlineData(UpdatePhase.Succeeded, "neu", true)]
    [InlineData(UpdatePhase.RollingBack, "halb", false)]
    [InlineData(UpdatePhase.RolledBack, "alt", false)]
    public void Wiederanlauf_AusJedemJournalZustand_EndetMitVollstaendigemStand(UpdatePhase phase, string folder, bool endsNew)
    {
        // Vorbereitung ehrlich durchlaufen, dann den Zustand so setzen, wie ihn ein Absturz in dieser Stufe hinterlässt.
        Preparer().Prepare(Job);
        var data = _journal.Load()!;
        data.Phase = phase;
        _journal.Save(data);
        _env.ProgramFolder = folder;
        _env.Registry = folder == "neu" ? "neu" : "alt";
        _env.ResumeTask = true;

        Helper().Run(afterRestart: true);

        Assert.Null(_journal.Load());
        Assert.False(_env.ResumeTask);
        Assert.Equal(endsNew ? "neu" : "alt", _env.ProgramFolder);
        Assert.Equal(endsNew ? "neu" : "alt", _env.Registry);
    }

    [Fact]
    public void Absturz_AnJederStelle_AuchImRueckweg_HinterlaesstNieEinenHalbenStand()
    {
        var total = CountCalls(crashAt: 0, installerExit: 0);
        var totalFailed = CountCalls(crashAt: 0, installerExit: 1);
        var combinations = 0;

        foreach (var (exit, calls) in new[] { (0, total), (1, totalFailed) })
        {
            for (var first = 1; first <= calls; first++)
            {
                // Beim Rückweg zusätzlich an jeder Stelle des Wiederanlaufs abbrechen.
                var recovery = RecoveryCalls(first, exit);
                for (var second = 0; second <= recovery; second++)
                {
                    RunWithCrashes(first, second, exit);
                    combinations++;
                }
            }
        }

        Assert.True(combinations > 100);
    }

    private int CountCalls(int crashAt, int installerExit)
    {
        using var kit = new UpdateKit();
        var env = new FakeUpdateEnvironment { InstallerExit = installerExit, CrashAtCall = crashAt };
        Run(kit, env);
        return env.Calls.Count;
    }

    private int RecoveryCalls(int crashAt, int installerExit)
    {
        using var kit = new UpdateKit();
        var env = new FakeUpdateEnvironment { InstallerExit = installerExit, CrashAtCall = crashAt };
        Crash(() => Run(kit, env));
        var before = env.Calls.Count;
        env.CrashAtCall = 0;
        HelperFor(kit, env).Run(afterRestart: true);
        return env.Calls.Count - before;
    }

    private void RunWithCrashes(int first, int second, int installerExit)
    {
        using var kit = new UpdateKit();
        var env = new FakeUpdateEnvironment { InstallerExit = installerExit, CrashAtCall = first };
        Crash(() => Run(kit, env));

        var crashed = env.Calls.Count;
        env.CrashAtCall = second == 0 ? 0 : crashed + second;
        Crash(() => HelperFor(kit, env).Run(afterRestart: true));

        env.CrashAtCall = 0;
        for (var i = 0; i < 4 && JournalFor(kit).Load() is not null; i++)
        {
            HelperFor(kit, env).Run(afterRestart: true);
        }

        var label = $"Absturz {first}/{second}, Installer-Exit {installerExit}";
        Assert.True(JournalFor(kit).Load() is null, $"{label}: Journal bleibt");
        Assert.False(env.ResumeTask, $"{label}: Aufgabe bleibt");
        Assert.True(env.ProgramFolder is "alt" or "neu", $"{label}: halber Stand ({env.ProgramFolder})");
        Assert.Equal(env.ProgramFolder, env.Registry);
        Assert.True(env.ServiceRunning, $"{label}: Dienst läuft nicht");
    }

    private static void Run(UpdateKit kit, FakeUpdateEnvironment env)
    {
        var journal = JournalFor(kit);
        new UpdatePreparer(kit.Paths, env, journal, kit.Audit).Prepare(Job);
        HelperFor(kit, env).Run(afterRestart: false);
    }

    private static UpdateJournalStore JournalFor(UpdateKit kit) => new(kit.Paths.JournalFile, kit.Paths.ResultFile);

    private static UpdateHelper HelperFor(UpdateKit kit, FakeUpdateEnvironment env) =>
        new(kit.Paths, env, JournalFor(kit), kit.State, new AgentHandshake(kit.Paths.ExpectedAgentsFile, kit.Paths.ReadyAgentsFile),
            kit.Audit, new HelperOptions(), kit.Clock, kit.Clock.Advance);

    private static void Crash(Action action)
    {
        try
        {
            action();
        }
        catch (FakeUpdateEnvironment.CrashException)
        {
            // So endet ein Prozess bei Stromausfall: ohne Aufräumen.
        }
    }

    private void AssertOldStateRunning()
    {
        Assert.Equal("alt", _env.ProgramFolder);
        Assert.Equal("alt", _env.Registry);
        Assert.True(_env.ServiceRunning);
        Assert.False(_env.ResumeTask);
        Assert.Null(_journal.Load());
    }

    private sealed class FailingRestoreEnvironment(FakeUpdateEnvironment inner) : IUpdateEnvironment
    {
        public long FreeBytes(string folder) => inner.FreeBytes(folder);

        public long ProgramFolderBytes() => inner.ProgramFolderBytes();

        public IReadOnlyList<int> SessionsWithAgent() => inner.SessionsWithAgent();

        public IReadOnlyList<int> SessionsStillPresent(IReadOnlyList<int> sessions) => inner.SessionsStillPresent(sessions);

        public void BackupProgramFolder() => inner.BackupProgramFolder();

        public void BackupRegistry() => inner.BackupRegistry();

        public void RestoreProgramFolder() => throw new IOException("immer gesperrt");

        public void RestoreRegistry() => inner.RestoreRegistry();

        public void CreateResumeTask() => inner.CreateResumeTask();

        public void RemoveResumeTask() => inner.RemoveResumeTask();

        public void StartHelper() => inner.StartHelper();

        public void StopAgentsAndService() => inner.StopAgentsAndService();

        public void StartService() => inner.StartService();

        public StartedAgent? StartAgent(int sessionId, string? readyToken) => inner.StartAgent(sessionId, readyToken);

        public bool PackageMatches(string file, string sha256Hex) => inner.PackageMatches(file, sha256Hex);

        public int RunInstaller(string packageFile, TimeSpan timeout) => inner.RunInstaller(packageFile, timeout);

        public SelfTestResult SelfTest(string version, IReadOnlyList<StartedAgent> started, IReadOnlyList<ReadyAgent> ready) =>
            inner.SelfTest(version, started, ready);
    }
}

public sealed class UpdatePreparerTests : IDisposable
{
    private static readonly UpdateJob Job = new("1.0.1", "0.48.28", new string('a', 64), 100);
    private readonly UpdateKit _kit = new();
    private readonly FakeUpdateEnvironment _env = new();
    private readonly UpdateJournalStore _journal;

    public UpdatePreparerTests() => _journal = new UpdateJournalStore(_kit.Paths.JournalFile, _kit.Paths.ResultFile);

    public void Dispose() => _kit.Dispose();

    private UpdatePreparer Preparer() => new(_kit.Paths, _env, _journal, _kit.Audit);

    [Fact]
    public void Dienststart_VerwirftEinVorbereitetesJournal_NachAbsturzInDerSicherung()
    {
        _journal.Save(new UpdateJournalData { Phase = UpdatePhase.Prepared, Version = "1.0.1", FromVersion = "0.48.28" });

        Preparer().DiscardStalePreparation();

        Assert.Null(_journal.Load());
        Preparer().Prepare(Job);
    }

    [Fact]
    public void Dienststart_LaesstEinJournalNachDerSicherungStehen_DerHelferBrauchtEs()
    {
        _journal.Save(new UpdateJournalData { Phase = UpdatePhase.BackedUp, Version = "1.0.1", FromVersion = "0.48.28" });

        Preparer().DiscardStalePreparation();

        Assert.Equal(UpdatePhase.BackedUp, _journal.Load()!.Phase);
    }

    [Fact]
    public void Vorbereitung_SichertAlleSitzungenMitAgent_AuchGetrennte_UndStartetDenHelfer()
    {
        Preparer().Prepare(Job);

        var data = _journal.Load()!;
        Assert.Equal(UpdatePhase.BackedUp, data.Phase);
        Assert.Equal([1, 2], data.AgentSessions);
        Assert.Equal("alt", _env.Backup);
        Assert.True(_env.ResumeTask);
        Assert.Equal("StartHelper", _env.Calls[^1]);
    }

    [Fact]
    public void ZuWenigPlatz_BrichtAbOhneEtwasZuVeraendern()
    {
        _env.Free = 100;

        var error = Assert.Throws<PreparationException>(() => Preparer().Prepare(Job));

        Assert.Equal("PlatzReichtNicht", error.Code);
        Assert.Null(_journal.Load());
        Assert.Empty(_env.Calls);
    }

    [Fact]
    public void LaeuftSchonEinUpdate_WirdKeinZweitesBegonnen()
    {
        Preparer().Prepare(Job);

        Assert.Equal("Beschaeftigt", Assert.Throws<PreparationException>(() => Preparer().Prepare(Job)).Code);
    }

    [Fact]
    public void SicherungScheitert_RaeumtAufUndLaesstDenProgrammordnerUnberuehrt()
    {
        _env.FailBackup = true;

        Assert.Equal("VorbereitungFehlgeschlagen", Assert.Throws<PreparationException>(() => Preparer().Prepare(Job)).Code);
        Assert.Null(_journal.Load());
        Assert.False(_env.ResumeTask);
        Assert.Equal("alt", _env.ProgramFolder);
        Assert.DoesNotContain("StartHelper", _env.Calls);
    }
}
