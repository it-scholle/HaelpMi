using HaelpMi.Core.Models;

namespace HaelpMi.Core.Storage;

/// <summary>
/// Resolves where local device state lives. Machine-wide under
/// %ProgramData%\HaelpMi, not %AppData% (Teil 2, FR-34: Machine-Scope-Installation für
/// alle Windows-Konten eines Geräts). Eine Geräte-ID/ein Raum gehört zum physischen
/// Gerät, nicht zum jeweils angemeldeten Windows-Konto (FR-3/FR-38) - läge das unter
/// %AppData%, bekäme jedes Windows-Konto auf demselben PC seine eigene, neue Geräte-ID.
/// Der Installer legt den Ordner an und vergibt Schreibrechte für normale Nutzerkonten
/// (users-modify), da die App selbst rechtelos im User-Kontext läuft (CLAUDE.md).
/// </summary>
public static class AppPaths
{
    public static string RootFolder => _rootOverride ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        AppConstants.AppDataFolderName);

    private static string? _rootOverride;

    /// <summary>Test-only hook to redirect all storage to a temp folder instead of the real %AppData%.</summary>
    public static IDisposable UseRootForTests(string folder)
    {
        var previous = _rootOverride;
        _rootOverride = folder;
        Directory.CreateDirectory(folder);
        return new RestoreOnDispose(() => _rootOverride = previous);
    }

    public static string SettingsFilePath => Path.Combine(RootFolder, "settings.json");

    /// <summary>Stufe des Betriebs-Logs, siehe <see cref="Diagnostics.BetriebsLog.LeseStufe"/>; von Hand angelegt, fehlt normalerweise.</summary>
    public static string BetriebsLogEinstellungenPath => Path.Combine(RootFolder, "betriebslog.json");

    public static string DevicesFilePath => Path.Combine(RootFolder, "devices.json");

    /// <summary>Siehe <see cref="RemovedDeviceStore"/> (Issue #61-Nachtrag "Löschen deaktiviert nicht wirklich").</summary>
    public static string RemovedDevicesFilePath => Path.Combine(RootFolder, "removed-devices.json");

    public static string SharedConfigFilePath => Path.Combine(RootFolder, "shared-config.json");

    /// <summary>Signierter Umschlag der Konfiguration (Art 1). Existiert er, gilt <see cref="SharedConfigFilePath"/> nie wieder.</summary>
    public static string SignedConfigFilePath => Path.Combine(RootFolder, "shared-config.signiert");

    public static string ConfigHistoryFilePath => Path.Combine(RootFolder, "config-history.json");

    /// <summary>
    /// Written by the installer (from the Install-Creator's payload) into the install
    /// directory, not %AppData% - it describes the build, not this user's runtime state,
    /// and must survive independently of any %AppData% cleanup (Teil 2, Abschnitt 1/6).
    /// </summary>
    public static string DeploymentInfoFilePath => Path.Combine(AppContext.BaseDirectory, "deployment.json");

    /// <summary>
    /// Wie <see cref="DeploymentInfoFilePath"/> vom Installer geschrieben, aber erst zur
    /// tatsächlichen Installationszeit bekannt (welcher Windows-Nutzer Setup.exe ausführt),
    /// nicht beim Bauen im Install-Creator - siehe Issue #10, DashboardAccessGuard.
    /// </summary>
    public static string InstalledByInfoFilePath => Path.Combine(AppContext.BaseDirectory, "installed-by.json");

    /// <summary>
    /// Inno-Setup-Standardname des Uninstallers im Installationsverzeichnis (Issue #61-
    /// Nachtrag "Jetzt deinstallieren"-Button) - siehe installer/HaelpMiCommon.iss.inc,
    /// keine eigene Konfiguration nötig, Inno Setup legt ihn immer so an. Null, falls die
    /// Datei (aus welchem Grund auch immer) fehlt - der Aufrufer zeigt dann einen
    /// manuellen Hinweis statt Process.Start gegen einen nicht existierenden Pfad zu werfen.
    /// </summary>
    public static string? FindUninstallerExecutable()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "unins000.exe");
        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// Root-Bugfix (Fehlerbericht "Lizenz einspielen gibt keine Rückmeldung", 02.09.2026):
    /// eine Lizenz beschreibt zwar wie <see cref="DeploymentInfoFilePath"/> die
    /// Installation, MUSS aber - anders als deployment.json, das nur
    /// der (elevierte) Installer je schreibt - vom rechtelos im User-Kontext laufenden
    /// Programm selbst SCHREIBBAR sein (Lizenz einspielen/erneuern ohne Neuinstallation,
    /// siehe #51/#56). Das Installationsverzeichnis ({app}) bekommt anders als
    /// {commonappdata}\HaelpMi keine users-modify-Berechtigung (siehe [Dirs] in
    /// HaelpMiCommon.iss.inc) - ein Schreibversuch dorthin warf bisher eine ungefangene
    /// UnauthorizedAccessException, die genau wie die in #55 gefundene Ed25519-Exception
    /// bis zum globalen UI-Handler durchriss: der "Einspielen"-Button wirkte wirkungslos,
    /// ohne jede Fehlermeldung. RootFolder statt AppContext.BaseDirectory behebt das.
    /// </summary>
    public static string LicenseFilePath => Path.Combine(RootFolder, "lizenz.json");

    /// <summary>
    /// Issue #94: eine per "Lizenz einspielen" eingespielte, aber wegen eines Downgrades
    /// noch nicht aktive Lizenz - siehe HaelpMi.Core.Licensing.PendingLicenseSwitch. Neben,
    /// nicht anstelle von <see cref="LicenseFilePath"/>, damit die bisherige, noch laufende
    /// Lizenz bis zu ihrem eigenen Ablaufdatum unangetastet aktiv bleibt.
    /// </summary>
    public static string PendingLicenseFilePath => Path.Combine(RootFolder, "lizenz-pending.json");

    /// <summary>Issue #20-Nacharbeit (Systemstart-Erinnerung): "Später erinnern" - siehe HaelpMi.Core.Licensing.LicenseReminderStateStore.</summary>
    public static string LicenseReminderStateFilePath => Path.Combine(RootFolder, "license-reminder.json");

    public static void EnsureRootExists() => Directory.CreateDirectory(RootFolder);

    private sealed class RestoreOnDispose(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
