namespace HaelpMi.Core.UpdateService;

public sealed record StartedAgent(int ProcessId, int SessionId);

/// <summary>Einzelne Prüfpunkte des Selbsttests; Namen und Wert landen im Protokoll, wenn der Rückweg beginnt.</summary>
public sealed record SelfTestResult(bool VersionOk, bool ServiceOk, bool PortsOk, bool AgentsReady)
{
    public bool Passed => VersionOk && ServiceOk && PortsOk && AgentsReady;

    public override string ToString() => $"Version={VersionOk}, Dienst={ServiceOk}, Ports={PortsOk}, Agents={AgentsReady}";
}

/// <summary>
/// Alles, was Windows berührt: Dateien, Registry, Dienste, Prozesse, Aufgabenplanung. Der Ablauf in <see cref="UpdateHelper"/>
/// und <see cref="UpdatePreparer"/> kennt nur diese Schnittstelle und ist damit aus jedem Journal-Zustand prüfbar.
/// Alle Methoden sind wiederholbar: Ein zweiter Aufruf nach einem Absturz muss dasselbe Ergebnis liefern.
/// </summary>
public interface IUpdateEnvironment
{
    long FreeBytes(string folder);

    long ProgramFolderBytes();

    /// <summary>Sitzungen mit einem laufenden Agent, auch getrennte („Benutzer wechseln“).</summary>
    IReadOnlyList<int> SessionsWithAgent();

    /// <summary>Welche der Sitzungen es noch gibt und in denen ein Nutzer angemeldet ist. Nach einem Neustart meist keine.</summary>
    IReadOnlyList<int> SessionsStillPresent(IReadOnlyList<int> sessions);

    void BackupProgramFolder();

    void BackupRegistry();

    void RestoreProgramFolder();

    void RestoreRegistry();

    void CreateResumeTask();

    void RemoveResumeTask();

    /// <summary>Startet den Helfer aus der Sicherung, losgelöst vom Dienst, der ihn aufruft.</summary>
    void StartHelper();

    /// <summary>Beendet Agents aller Sitzungen, Dashboard, Hinweisprogramm und den Dienst selbst.</summary>
    void StopAgentsAndService();

    void StartService();

    /// <summary>Startet einen Agent mit den Rechten des Nutzers der Sitzung. <c>null</c>, wenn es die Sitzung nicht mehr gibt.</summary>
    /// <param name="readyToken">Einmalwert für „Bereit“; <c>null</c> beim Rückweg, der keine Meldung erwartet.</param>
    StartedAgent? StartAgent(int sessionId, string? readyToken);

    bool PackageMatches(string file, string sha256Hex);

    /// <returns>Exit-Code des Installers, -1 bei Zeitüberschreitung (der Installer wird dann beendet).</returns>
    int RunInstaller(string packageFile, TimeSpan timeout);

    SelfTestResult SelfTest(string version, IReadOnlyList<StartedAgent> started, IReadOnlyList<ReadyAgent> ready);
}
