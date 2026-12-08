using System.Security.Principal;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;

namespace HaelpMi.Core.Runtime;

/// <summary>
/// Issue #10: das Admin-Dashboard darf ausschließlich bei dem Windows-Nutzer sichtbar/
/// startbar sein, der im Admin-Installer bestätigt wurde (<c>installed-by.json</c>, vom
/// Installer zur Installationszeit geschrieben) - unabhängig von Fast User Switching auf
/// derselben Maschine (Issue #9 lässt den Agent-Prozess bewusst für jede Windows-Sitzung
/// laufen, betrifft aber nicht das Dashboard). Verglichen wird die SID; nur Installationen vor 1.0
/// kennen allein den Namen.
/// </summary>
public static class DashboardAccessGuard
{
    /// <param name="deployment">
    /// Einzige verbindliche Quelle der Rolle. Die Kopie in settings.json bleibt stehen, wenn ein Admin-Setup über
    /// ein User-Setup installiert wird (oder umgekehrt).
    /// </param>
    public static bool CurrentUserMayOpenDashboard(DeploymentInfo deployment)
    {
        using var identitaet = WindowsIdentity.GetCurrent();
        return CurrentUserMayOpenDashboard(deployment.Role, InstalledByInfoStore.TryLoad(), Environment.UserName, identitaet.User?.Value);
    }

    /// <summary>Testbarer Kern ohne Dateizugriff/Environment-Abhängigkeit.</summary>
    public static bool CurrentUserMayOpenDashboard(Role role, InstalledByInfo? installedBy, string currentUserName, string? currentUserSid)
    {
        // Ohne installed-by.json bleibt das Dashboard zu: Ein fremder Nutzer sähe sonst personenbezogene Daten.
        if (role != Role.Admin || installedBy is null)
        {
            return false;
        }

        return string.IsNullOrEmpty(installedBy.InstallingUserSid)
            ? string.Equals(installedBy.InstallingUserName, currentUserName, StringComparison.OrdinalIgnoreCase)
            : string.Equals(installedBy.InstallingUserSid, currentUserSid, StringComparison.OrdinalIgnoreCase);
    }
}
