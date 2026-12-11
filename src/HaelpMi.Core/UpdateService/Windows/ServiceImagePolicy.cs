using System.Security.AccessControl;
using System.Security.Principal;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>
/// Entscheidet, ob das Programm hinter einer Pipe der installierte Update-Dienst sein kann. Reine Pfad- und Rechteprüfung ohne
/// Zugriff auf das Token des Prozesses (das darf ein normaler Nutzer bei einem SYSTEM-Prozess nicht öffnen). Jede Unklarheit
/// ist eine Ablehnung.
/// </summary>
public sealed class ServiceImagePolicy(string trustedRoot, Func<string, string?> canonicalize, Func<string, bool> isWriteProtected)
{
    /// <param name="actualImage">Programmdatei des Prozesses am anderen Ende der Pipe, vom Betriebssystem gemeldet; <c>null</c>, wenn der Zugriff darauf verweigert wurde (dann gilt bei passender Prozess-ID das Programm aus der Dienstkonfiguration).</param>
    /// <param name="expectedImage">Programmdatei aus der Dienstkonfiguration; <c>null</c>, wenn sie nicht lesbar ist.</param>
    /// <param name="serverProcessId">Prozess-ID am anderen Ende der Pipe.</param>
    /// <param name="serviceProcessId">Prozess-ID, die die Dienstverwaltung für den laufenden Dienst meldet; <c>null</c>, wenn er nicht läuft.</param>
    /// <returns>Ob die Gegenstelle der Dienst ist; sonst der Grund für die Ablehnung.</returns>
    public (bool Trusted, string Reason) Check(string? actualImage, string? expectedImage, uint serverProcessId, uint? serviceProcessId)
    {
        // Ein anderer Nutzer könnte die unveränderte Programmdatei selbst starten (Pfad und Rechte stimmen dann): Nur der Prozess,
        // den die Dienstverwaltung als laufenden Dienst führt, ist es.
        if (serviceProcessId is null || serviceProcessId == 0 || serviceProcessId != serverProcessId)
        {
            return (false, "Der Prozess der Gegenstelle ist nicht der laufende Update-Dienst.");
        }

        if (string.IsNullOrWhiteSpace(expectedImage))
        {
            return (false, "Der Pfad des Update-Dienstes ist in der Dienstverwaltung nicht lesbar.");
        }

        // Ein normaler Nutzer darf den SYSTEM-Dienstprozess nicht einmal für Abfragen öffnen: Das Programm ist dann nicht lesbar.
        // Die Prozess-ID ist oben bereits mit der Dienstverwaltung abgeglichen, also ist es das Programm aus der Dienstkonfiguration.
        if (string.IsNullOrWhiteSpace(actualImage))
        {
            actualImage = expectedImage;
        }

        var expected = canonicalize(expectedImage);
        if (expected is null || !SamePath(expected, expectedImage))
        {
            return (false, "Der Dienstpfad ist nicht eindeutig (Verknüpfung, Kurzname oder Datei fehlt).");
        }

        var actual = canonicalize(actualImage);
        if (actual is null || !SamePath(actual, actualImage))
        {
            return (false, "Das Programm der Gegenstelle liegt hinter einer Verknüpfung oder einem Kurznamen.");
        }

        if (!SamePath(actual, expected))
        {
            return (false, "Die Gegenstelle ist nicht das installierte Dienstprogramm.");
        }

        var root = trustedRoot.TrimEnd('\\') + '\\';
        if (!expected.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Das Dienstprogramm liegt nicht im Programme-Ordner.");
        }

        for (var folder = Path.GetDirectoryName(expected); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (!isWriteProtected(folder))
            {
                return (false, $"Der Ordner {folder} ist für normale Nutzer beschreibbar.");
            }

            if (SamePath(folder, trustedRoot))
            {
                break;
            }
        }

        return isWriteProtected(expected) ? (true, "") : (false, "Die Dienstdatei ist für normale Nutzer beschreibbar.");
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static readonly FileSystemRights WriteLike =
        FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.WriteExtendedAttributes
        | FileSystemRights.WriteAttributes | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    // TrustedInstaller (Windows-Modulinstaller) besitzt viele Programme-Ordner.
    private static readonly SecurityIdentifier TrustedInstaller = new("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");

    /// <summary>Ob nur SYSTEM, Administratoren und TrustedInstaller die Datei oder den Ordner ändern, löschen oder umbesitzen können.</summary>
    public static bool OnlyAdministratorsCanWrite(string path)
    {
        try
        {
            FileSystemSecurity security = Directory.Exists(path)
                ? new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner)
                : new FileInfo(path).GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);

            var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
            if (owner is null || !IsTrusted(owner))
            {
                return false;
            }

            foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            {
                if (rule.AccessControlType == AccessControlType.Allow
                    && (rule.FileSystemRights & WriteLike) != 0
                    && rule.IdentityReference is SecurityIdentifier sid
                    && !IsTrusted(sid)
                    && !sid.IsWellKnown(WellKnownSidType.CreatorOwnerSid))
                {
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsTrusted(SecurityIdentifier sid) =>
        sid.IsWellKnown(WellKnownSidType.LocalSystemSid)
        || sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)
        || sid.Equals(TrustedInstaller);
}
