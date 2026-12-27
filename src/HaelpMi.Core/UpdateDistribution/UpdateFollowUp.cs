using HaelpMi.Core.UpdateService;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>Was der Agent beim Beginn eines Updates für den Neustart festhält. Ältere Versionen schreiben eine leere Markierung.</summary>
/// <param name="Session">Windows-Sitzung, in der <paramref name="DashboardOpen"/> ermittelt wurde.</param>
public sealed record UpdateStartMarker(string? Version = null, DateTimeOffset? At = null, bool? DashboardOpen = null, int? Session = null);

/// <summary>
/// Was nach einem Update zu tun ist. Beenden und Neustart macht der Helfer der bisherigen Version und öffnet dabei kein Dashboard;
/// das entscheidet der Agent, der danach läuft (neue Version nach Erfolg, alte nach Rückweg).
/// </summary>
public static class UpdateFollowUp
{
    /// <summary>Kommandozeilen-Schalter für Config: Dashboard mit dem Reiter „Geräte / Updates“ öffnen.</summary>
    public const string TabArgument = "--updates-reiter";

    /// <summary>Ältere Freigaben gehören nicht mehr zu einem Klick, nach dem jemand auf das Dashboard wartet.</summary>
    public static readonly TimeSpan MaxApprovalAge = TimeSpan.FromMinutes(15);

    /// <summary>Ältere Fehlschläge sind keine Neuigkeit mehr und werden am PC nicht gemeldet.</summary>
    public static readonly TimeSpan MaxFailureAge = TimeSpan.FromHours(24);

    /// <summary>Länger dauern Installation (10 Minuten), Selbsttest und Rückweg des Helfers zusammen nicht.</summary>
    public static readonly TimeSpan SilenceLimit = TimeSpan.FromMinutes(15);

    public static bool DashboardWasOpen(
        UpdateStartMarker? marker, UpdateApproval? approval, Guid self, string version, int session, DateTimeOffset now)
    {
        if (marker?.DashboardOpen is { } open)
        {
            return open && marker.Session == session && marker.Version == version;
        }

        // Beginnt das Update in einer Version, die sich das nicht merkt: Die Freigabe „nur dieser PC“ stellt allein das Dashboard
        // an genau diesem PC aus, es war also beim Klick offen.
        return approval is { Scope: ApprovalScope.ThisDevice, Stopped: false, IssuedAt: { } issued }
            && approval.DeviceId == self
            && now - issued <= MaxApprovalAge
            && approval.Packages.Any(p => p.Version == version);
    }

    public static bool ShouldReportFailure(UpdateResult result, string installedVersion, DateTimeOffset now) =>
        !result.Success && IsNewer(result.Version, installedVersion) && now - result.Time <= MaxFailureAge;

    /// <summary>Ein gemeldeter Beginn, zu dem weder die neue Version läuft noch der Dienst ein Ergebnis hat.</summary>
    public static bool IsSilentFailure(UpdateStartMarker marker, UpdateResult? last, string installedVersion, DateTimeOffset now) =>
        marker is { Version: { } version, At: { } at }
        && now - at >= SilenceLimit
        && last?.Version != version
        && IsNewer(version, installedVersion);

    private static bool IsNewer(string version, string installedVersion) =>
        UpdateApproval.IsVersion(version) && UpdateApproval.IsVersion(installedVersion)
        && VersionComparer.Instance.Compare(version, installedVersion) > 0;
}
