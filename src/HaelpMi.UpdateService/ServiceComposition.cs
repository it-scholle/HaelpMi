using System.Reflection;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.UpdateService.Windows;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.UpdateService;

/// <summary>Setzt die Bausteine des Dienstes und des Helfers zusammen. Beide arbeiten auf denselben Dateien im geschützten Ordner.</summary>
internal sealed class ServiceComposition
{
    public ServiceComposition(UpdateServicePaths paths)
    {
        Paths = paths;
        Log = new ServiceLog(paths.ServiceLogFile);
        Audit = new ServiceAuditLog(paths.AuditLogFile);
        State = new ServiceStateStore(paths.StateFile);
        Journal = new UpdateJournalStore(paths.JournalFile, paths.ResultFile);
        Handshake = new AgentHandshake(paths.ExpectedAgentsFile, paths.ReadyAgentsFile);
    }

    public UpdateServicePaths Paths { get; }

    public ServiceLog Log { get; }

    public ServiceAuditLog Audit { get; }

    public ServiceStateStore State { get; }

    public UpdateJournalStore Journal { get; }

    public AgentHandshake Handshake { get; }

    public static string ServiceVersion { get; } = FormatVersion(Assembly.GetExecutingAssembly().GetName().Version);

    /// <summary>
    /// Bereitet den Ordner des Dienstes vor und prüft die Rechte beider Ordner.
    /// </summary>
    /// <returns>Grund, warum der Dienst keine Updates annehmen darf; <c>null</c>, wenn alles stimmt.</returns>
    public string? PrepareAndCheck()
    {
        try
        {
            ProtectedFolder.EnsureCreated(Paths.DataFolder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Start", "Der Ordner des Dienstes ließ sich nicht anlegen oder schützen.", ex);
            return "Datenordner";
        }

        foreach (var folder in new[] { Paths.DataFolder, Paths.ProgramFolder })
        {
            if (!Directory.Exists(folder))
            {
                Log.Error("Start", $"Der Ordner {folder} fehlt, Updates werden verweigert.");
                return "Programmordner";
            }

            if (Ordnerrechte.FindeSchwachstelle(folder) is { } weakness)
            {
                // Pfad und Konto stehen im Fund; beides ist kein Geheimnis, hilft aber bei der Reparatur.
                Log.Error("Start", $"Ordnerrechte unsicher, Updates werden verweigert: {weakness}");
                return "Ordnerrechte";
            }
        }

        return null;
    }

    public Vertrauensanker? LoadAnchor() => new AnchorStore(Paths, Ordnerrechte.FindeSchwachstelle).Load();

    public TrustListStore CreateTrustListStore(Vertrauensanker? anchor) =>
        new(Paths.TrustListFile, Path.Combine(Paths.ProgramFolder, "vertrauensliste.bin"), anchor);

    public UpdateChecker CreateChecker(TrustListStore trustList, Vertrauensanker? anchor, TimeProvider clock) =>
        new(trustList.Current, () => ReadDevice(anchor), State, new FreshnessVerifier(clock, TimeSpan.FromSeconds(60)), Audit, UpdateDeviceReader.ReadProviderKeys(Paths));

    public string InstalledVersion() => RegistryBackup.ReadDisplayVersion() ?? "0.0.0";

    public UpdateDevice ReadDevice(Vertrauensanker? anchor) =>
        UpdateDeviceReader.Read(Paths, anchor ?? throw new InvalidOperationException("Kein Vertrauensanker."), InstalledVersion());

    public UpdateHelper CreateHelper(IUpdateEnvironment environment, TimeProvider clock) =>
        new(Paths, environment, Journal, State, Handshake, Audit, new HelperOptions(), clock, Thread.Sleep);

    private static string FormatVersion(Version? version) => version is null ? "0.0.0" : $"{version.Major}.{version.Minor}.{version.Build}";
}
