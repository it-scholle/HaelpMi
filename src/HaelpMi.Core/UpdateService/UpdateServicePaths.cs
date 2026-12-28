namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Feste Orte und Namen des Update-Dienstes. Alles liegt unter „Programme“ und ist nur für SYSTEM und Administratoren
/// beschreibbar; der Dienst und der Helfer fassen <c>%ProgramData%\HaelpMi</c> nie an, weil normale Nutzer dort Umleitungen
/// anlegen können. Die Namen sind fest, weil Installer, Dienst und Aufgabenplanung sie gemeinsam brauchen.
/// </summary>
public sealed class UpdateServicePaths(string programFilesRoot)
{
    public const string ServiceName = "HaelpMiUpdateService";
    public const string ResumeTaskName = "HaelpMiUpdateResume";
    public const string ProgramFolderName = "HaelpMi";
    public const string DataFolderName = "HaelpMi-Update";
    public const string ServiceExeName = "HaelpMi.UpdateService.exe";
    public const string AgentExeName = "HaelpMi.Agent.exe";

    public static UpdateServicePaths ForThisMachine() => new(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

    /// <summary>Der Programmordner, den der Installer ersetzt.</summary>
    public string ProgramFolder { get; } = Path.Combine(programFilesRoot, ProgramFolderName);

    /// <summary>Alles, was ein Update überleben muss: Journal, Zähler, Anker, Sicherung, Paket.</summary>
    public string DataFolder { get; } = Path.Combine(programFilesRoot, DataFolderName);

    public string AnchorFile => Path.Combine(DataFolder, "anchor.json");

    public string TrustListFile => Path.Combine(DataFolder, "trustlist.bin");

    public string StateFile => Path.Combine(DataFolder, "state.json");

    public string JournalFile => Path.Combine(DataFolder, "journal.json");

    /// <summary>Vom Helfer geschrieben, wenn ein Update zu Ende ist; der Agent liest es über „Status“.</summary>
    public string ResultFile => Path.Combine(DataFolder, "result.json");

    /// <summary>Vom Helfer geschrieben: welche Agents er gestartet hat und welchen Einmalwert jeder bekam (nur als Hash).</summary>
    public string ExpectedAgentsFile => Path.Combine(DataFolder, "expected-agents.json");

    /// <summary>Vom Dienst geschrieben, wenn ein vom Helfer gestarteter Agent „bereit“ meldet.</summary>
    public string ReadyAgentsFile => Path.Combine(DataFolder, "ready-agents.json");

    public string BackupFolder => Path.Combine(DataFolder, "backup");

    public string BackupRegistryFile => Path.Combine(DataFolder, "backup-registry.json");

    public string PackageFolder => Path.Combine(DataFolder, "package");

    public string InstallerLogFile => Path.Combine(DataFolder, "installer.log");

    public string ServiceLogFile => Path.Combine(DataFolder, "service.log");

    public string AuditLogFile => Path.Combine(DataFolder, "audit.log");

    /// <summary>Der Helfer ist die gesicherte Kopie der bisherigen Dienst-Version samt Laufzeit; er lädt nichts aus dem Programmordner.</summary>
    public string HelperExe => Path.Combine(BackupFolder, ServiceExeName);

    /// <summary>Dateiname des Pakets. Entsteht nur aus einer geprüften Version, nie aus einer Angabe des Aufrufers.</summary>
    public string PackageFile(string version) => Path.Combine(PackageFolder, $"HaelpMi-Update-{version}.exe");
}
