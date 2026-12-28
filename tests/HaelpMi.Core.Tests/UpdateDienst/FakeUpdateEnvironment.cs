using HaelpMi.Core.UpdateService;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>
/// Windows aus Sicht des Ablaufs: Der Programmordner ist „alt“, „halb“ (Installer läuft) oder „neu“. Der Test bricht an
/// jeder Stelle ab und prüft, dass nach dem Wiederanlauf nie „halb“ übrig bleibt.
/// </summary>
internal sealed class FakeUpdateEnvironment : IUpdateEnvironment
{
    public string ProgramFolder { get; set; } = "alt";

    public string Backup { get; set; } = "";

    public string Registry { get; set; } = "alt";

    public string RegistryBackup { get; set; } = "";

    public bool ResumeTask { get; set; }

    public bool ServiceRunning { get; set; } = true;

    public List<string> Calls { get; } = [];

    public List<int> AgentSessionsNow { get; set; } = [1, 2];

    public List<int> PresentSessions { get; set; } = [];

    public long Free { get; set; } = 10_000_000;

    public long ProgramBytes { get; set; } = 1_000;

    public int InstallerExit { get; set; }

    public bool InstallerWritesNewVersion { get; set; } = true;

    public bool PackageOk { get; set; } = true;

    public bool FailServiceStart { get; set; }

    public bool FailAgentStartInSession2 { get; set; }

    public bool FailBackup { get; set; }

    public bool FailRestoreOnce { get; set; }

    public bool SelfTestPasses { get; set; } = true;

    /// <summary>Wirft an der n-ten Stelle (1-basiert) eine Ausnahme, die einen Absturz nachstellt.</summary>
    public int CrashAtCall { get; set; }

    public List<StartedAgent> StartedAgents { get; } = [];

    public string? LastToken { get; private set; }

    private int _callCount;

    public long FreeBytes(string folder) => Free;

    public long ProgramFolderBytes() => ProgramBytes;

    public IReadOnlyList<int> SessionsWithAgent() => AgentSessionsNow;

    public IReadOnlyList<int> SessionsStillPresent(IReadOnlyList<int> sessions) => [.. PresentSessions.Intersect(sessions)];

    public void BackupProgramFolder()
    {
        Step(nameof(BackupProgramFolder));
        if (FailBackup)
        {
            throw new IOException("Platte voll");
        }

        Backup = ProgramFolder;
    }

    public void BackupRegistry()
    {
        Step(nameof(BackupRegistry));
        RegistryBackup = Registry;
    }

    public void RestoreProgramFolder()
    {
        Step(nameof(RestoreProgramFolder));
        if (FailRestoreOnce)
        {
            FailRestoreOnce = false;
            throw new IOException("Datei gesperrt");
        }

        ProgramFolder = Backup;
    }

    public void RestoreRegistry()
    {
        Step(nameof(RestoreRegistry));
        Registry = RegistryBackup;
    }

    public void CreateResumeTask()
    {
        Step(nameof(CreateResumeTask));
        ResumeTask = true;
    }

    public void RemoveResumeTask()
    {
        Step(nameof(RemoveResumeTask));
        ResumeTask = false;
    }

    public void StartHelper() => Step(nameof(StartHelper));

    public void StopAgentsAndService()
    {
        Step(nameof(StopAgentsAndService));
        ServiceRunning = false;
        StartedAgents.Clear();
    }

    public void StartService()
    {
        Step(nameof(StartService));
        if (FailServiceStart)
        {
            throw new InvalidOperationException("Dienst startet nicht");
        }

        ServiceRunning = true;
    }

    public StartedAgent? StartAgent(int sessionId, string? readyToken)
    {
        Step($"{nameof(StartAgent)}:{sessionId}");
        if (FailAgentStartInSession2 && sessionId == 2)
        {
            throw new InvalidOperationException("Agent startet nicht");
        }

        LastToken = readyToken;
        var agent = new StartedAgent(1000 + sessionId, sessionId);
        StartedAgents.Add(agent);
        return agent;
    }

    public bool PackageMatches(string file, string sha256Hex) => PackageOk;

    public int RunInstaller(string packageFile, TimeSpan timeout)
    {
        Step(nameof(RunInstaller));
        ProgramFolder = "halb";
        Step("Installer.Mitte");
        if (InstallerExit == 0 && InstallerWritesNewVersion)
        {
            ProgramFolder = "neu";
            Registry = "neu";
        }

        return InstallerExit;
    }

    public SelfTestResult SelfTest(string version, IReadOnlyList<StartedAgent> started, IReadOnlyList<ReadyAgent> ready)
    {
        Step(nameof(SelfTest));
        var ok = SelfTestPasses && ProgramFolder == "neu" && ServiceRunning;
        return new SelfTestResult(ok, ok, ok, ok);
    }

    private void Step(string name)
    {
        Calls.Add(name);
        if (++_callCount == CrashAtCall)
        {
            throw new CrashException();
        }
    }

    /// <summary>Stellt Absturz oder Stromausfall dar. Erbt von OutOfMemoryException, weil der Ablauf nur diese Art nie als Fehler behandelt, sondern durchlässt.</summary>
    internal sealed class CrashException : OutOfMemoryException;
}
