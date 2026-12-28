using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>
/// Die Windows-Umsetzung von <see cref="IUpdateEnvironment"/>. Enthält keine Entscheidungen, nur Handgriffe; die Reihenfolge und
/// jede Fehlerbehandlung liegen in <see cref="UpdateHelper"/> und <see cref="UpdatePreparer"/>, die ohne Windows prüfbar sind.
/// Außerhalb des Programmordners und des Ordners des Dienstes wird nie gelesen oder geschrieben.
/// </summary>
public sealed class WindowsUpdateEnvironment(UpdateServicePaths paths, Func<ServiceStatus?> serviceStatus) : IUpdateEnvironment
{
    private static readonly string[] OtherProgramNames = ["HaelpMi.Config", "HaelpMi.Notify"];
    private static readonly TimeSpan ProcessExitWait = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ServiceWait = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan AgentSurviveWait = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan AgentRestartPause = TimeSpan.FromSeconds(1);
    private const int MaxAgentStarts = 3;
    private readonly RegistryBackup _registry = new(paths.BackupRegistryFile, RegistryBackup.AppUninstallKey);

    public long FreeBytes(string folder)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(folder)) ?? throw new InvalidOperationException("Laufwerk unbekannt.");
        return new DriveInfo(root).AvailableFreeSpace;
    }

    public long ProgramFolderBytes() => DirectoryMirror.Size(paths.ProgramFolder);

    public IReadOnlyList<int> SessionsWithAgent() =>
        UserSessions.WithRunningProgram(Path.GetFileNameWithoutExtension(UpdateServicePaths.AgentExeName), paths.ProgramFolder);

    public IReadOnlyList<int> SessionsStillPresent(IReadOnlyList<int> sessions) => [.. UserSessions.WithUser().Intersect(sessions)];

    public void BackupProgramFolder() => DirectoryMirror.Mirror(paths.ProgramFolder, paths.BackupFolder);

    public void BackupRegistry() => _registry.Save();

    public void RestoreProgramFolder() => DirectoryMirror.Mirror(paths.BackupFolder, paths.ProgramFolder);

    public void RestoreRegistry() => _registry.Restore();

    public void CreateResumeTask()
    {
        var command = $"\"{paths.HelperExe}\" --helper --resume";
        Check(SystemTools.Run(
            SystemTools.System32("schtasks.exe"),
            ["/Create", "/TN", UpdateServicePaths.ResumeTaskName, "/SC", "ONSTART", "/RU", "SYSTEM", "/RL", "HIGHEST", "/F", "/TR", command],
            TimeSpan.FromSeconds(30)), "schtasks /Create");
    }

    public void RemoveResumeTask()
    {
        // Fehlt die Aufgabe, ist das Ziel schon erreicht; deshalb wird der Exit-Code nicht geprüft.
        SystemTools.Run(SystemTools.System32("schtasks.exe"), ["/Delete", "/TN", UpdateServicePaths.ResumeTaskName, "/F"], TimeSpan.FromSeconds(30));
    }

    public void StartHelper()
    {
        var start = new ProcessStartInfo(paths.HelperExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = paths.BackupFolder,
        };
        start.ArgumentList.Add("--helper");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Der Helfer ließ sich nicht starten.");
    }

    public void StopAgentsAndService()
    {
        foreach (var name in new[] { Path.GetFileNameWithoutExtension(UpdateServicePaths.AgentExeName) }.Concat(OtherProgramNames))
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    try
                    {
                        process.Kill();
                        process.WaitForExit(ProcessExitWait);
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                    {
                        // Schon beendet oder nicht erreichbar: Ob der Austausch gelingt, zeigt der Installer.
                    }
                }
            }
        }

        // Fehler 1062: Der Dienst läuft nicht. Das ist beim Rückweg und bei Wiederholungen normal.
        SystemTools.Run(SystemTools.System32("sc.exe"), ["stop", UpdateServicePaths.ServiceName], TimeSpan.FromSeconds(30));
        WaitForService(running: false);
    }

    public void StartService()
    {
        var code = SystemTools.Run(SystemTools.System32("sc.exe"), ["start", UpdateServicePaths.ServiceName], TimeSpan.FromSeconds(30));
        if (code is not (0 or 1056))
        {
            throw new InvalidOperationException($"sc start endete mit {code}.");
        }

        if (!WaitForService(running: true))
        {
            throw new InvalidOperationException("Der Update-Dienst läuft nach dem Start nicht.");
        }
    }

    public StartedAgent? StartAgent(int sessionId, string? readyToken)
    {
        var extra = readyToken is null
            ? null
            : new Dictionary<string, string> { [UpdateEnvironmentVariables.ReadyToken] = readyToken };
        var exe = Path.Combine(paths.ProgramFolder, UpdateServicePaths.AgentExeName);
        var pid = AgentStartRetry.Start(
            () => UserSessions.Start(sessionId, exe, paths.ProgramFolder, extra),
            id => TraceAgentStart(sessionId, readyToken is not null, id),
            () => Thread.Sleep(AgentRestartPause),
            MaxAgentStarts,
            (attempt, id) => WriteAgentTrace(sessionId, readyToken is not null, $"pid={id} verschwunden, Neustart nach Versuch {attempt}"));
        return pid is { } started ? new StartedAgent(started, sessionId) : null;
    }

    private void WriteAgentTrace(int sessionId, bool withToken, string text)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(paths.DataFolder, "agent-start-helper.log"),
                $"{DateTimeOffset.Now:yyyy-MM-dd'T'HH:mm:ss.fffzzz}\tsession={sessionId}\tmitEinmalwert={withToken}\t{text}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"WriteAgentTrace: {ex.GetType().Name}");
        }
    }

    // Wartet kurz auf das Ende des gestarteten Agents und hält fest, welche Agents sonst laufen.
    private bool TraceAgentStart(int sessionId, bool withToken, int id)
    {
        WriteAgentTrace(sessionId, withToken, $"gestartet pid={id}");
        bool alive;
        string exit;
        try
        {
            using var started = Process.GetProcessById(id);
            alive = !started.WaitForExit(AgentSurviveWait);
            exit = alive ? "läuft" : "beendet";
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            alive = false;
            exit = $"nicht mehr vorhanden ({ex.GetType().Name})";
        }

        var others = new List<string>();
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(UpdateServicePaths.AgentExeName)))
        {
            using (p)
            {
                var begin = "?";
                try
                {
                    begin = p.StartTime.ToString("HH:mm:ss.fff");
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // Prozess endet gerade oder ist nicht lesbar.
                }

                others.Add($"{p.Id}@{begin}/S{p.SessionId}");
            }
        }

        WriteAgentTrace(sessionId, withToken, $"pid={id}: {exit} nach {AgentSurviveWait.TotalSeconds:0} s; Agents jetzt: [{string.Join(", ", others)}]");
        return alive;
    }

    public bool PackageMatches(string file, string sha256Hex)
    {
        if (!File.Exists(file))
        {
            return false;
        }

        using var stream = File.OpenRead(file);
        return string.Equals(Convert.ToHexStringLower(SHA256.HashData(stream)), sha256Hex, StringComparison.Ordinal);
    }

    public int RunInstaller(string packageFile, TimeSpan timeout) =>
        SystemTools.Run(
            packageFile,
            ["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", $"/LOG={paths.InstallerLogFile}"],
            timeout,
            paths.DataFolder);

    public SelfTestResult SelfTest(string version, IReadOnlyList<StartedAgent> started, IReadOnlyList<ReadyAgent> ready)
    {
        var versionOk = RegistryBackup.ReadDisplayVersion() == version && AgentFileMatches(version);
        var status = serviceStatus();
        var serviceOk = status is not null && status.ServiceVersion == version && status.InstalledVersion == version;
        var portsOk = started.Count == 0 || IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(l => l.Port == AppConstants.AlarmTcpPort);
        var agentsReady = started.All(a => ready.Any(r => r.ProcessId == a.ProcessId && r.SessionId == a.SessionId && r.Version == version));
        return new SelfTestResult(versionOk, serviceOk, portsOk, agentsReady);
    }

    private bool AgentFileMatches(string version)
    {
        var info = FileVersionInfo.GetVersionInfo(Path.Combine(paths.ProgramFolder, UpdateServicePaths.AgentExeName));
        return $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}" == version;
    }

    private static bool WaitForService(bool running)
    {
        var begin = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(begin) < ServiceWait)
        {
            var isRunning = QueryServiceRunning();
            if (isRunning == running)
            {
                return true;
            }

            Thread.Sleep(500);
        }

        return false;
    }

    private static bool QueryServiceRunning()
    {
        var start = new ProcessStartInfo(SystemTools.System32("sc.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            WorkingDirectory = Environment.SystemDirectory,
        };
        start.ArgumentList.Add("query");
        start.ArgumentList.Add(UpdateServicePaths.ServiceName);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("sc.exe ließ sich nicht starten.");
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output.Contains("RUNNING", StringComparison.Ordinal);
    }

    private static void Check(int exitCode, string what)
    {
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"{what} endete mit {exitCode}.");
        }
    }
}

/// <summary>Namen von Umgebungsvariablen zwischen Helfer und Agent.</summary>
public static class UpdateEnvironmentVariables
{
    /// <summary>Einmalwert für „Bereit“. Als Umgebungsvariable statt als Argument, damit er nicht in Prozesslisten steht.</summary>
    public const string ReadyToken = "HAELPMI_UPDATE_READY";
}
