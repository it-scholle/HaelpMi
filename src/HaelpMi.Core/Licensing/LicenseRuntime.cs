using HaelpMi.Core.Storage;

namespace HaelpMi.Core.Licensing;

/// <summary>
/// Issue #94: bündelt "einen fälligen Paketwechsel anwenden, falls vorhanden" (siehe
/// <see cref="PendingLicenseSwitch"/>) mit dem eigentlichen Lesen des aktiven Lizenzstands
/// - jede Stelle, die <see cref="LicenseReader.Load(Guid, byte[])"/> für den LIVE-Stand
/// aufruft (nicht die reinen Test-/Peer-Adoptionspfade), ruft stattdessen diese Methode auf.
/// </summary>
public static class LicenseRuntime
{
    /// <summary>So lange gilt bei einer nicht lesbaren Lizenzdatei der zuletzt bekannte Stand; danach zählt sie als fehlend.</summary>
    public static readonly TimeSpan ReadFailureGracePeriod = TimeSpan.FromMinutes(10);

    /// <summary>Rund 3 s: Beim Start gibt es keinen bekannten Stand, auf den sich zurückgreifen ließe.</summary>
    private const int FirstReadAttempts = 60;

    /// <param name="lastKnown">Ergebnis der vorigen Prüfung in diesem Prozess; <c>null</c> beim ersten Lesen.</param>
    public static LicenseCheckResult LoadCurrent(Guid ownCustomerGroupId, byte[] publicKeyBytes, LicenseCheckResult? lastKnown = null) =>
        LoadCurrent(ownCustomerGroupId, publicKeyBytes, lastKnown, DateTime.UtcNow);

    internal static LicenseCheckResult LoadCurrent(Guid ownCustomerGroupId, byte[] publicKeyBytes, LicenseCheckResult? lastKnown, DateTime utcNow)
    {
        PendingLicenseSwitch.ApplyIfDue(ownCustomerGroupId, publicKeyBytes, out var pendingUndecided);
        var result = LicenseReader.Load(
            AppPaths.LicenseFilePath, ownCustomerGroupId, publicKeyBytes, lastKnown is null ? FirstReadAttempts : LicenseReader.DefaultReadAttempts)
            with { PendingSwitchUndecided = pendingUndecided };
        if (result.ReadFailedSinceUtc is null || lastKnown?.License is not { } license)
        {
            return result;
        }

        var failedSince = lastKnown.ReadFailedSinceUtc ?? utcNow;
        // Duration(): Eine zurückgestellte Uhr darf die Frist nicht verlängern.
        return (utcNow - failedSince).Duration() < ReadFailureGracePeriod
            ? LicenseReader.Classify(license, ownCustomerGroupId) with { ReadFailedSinceUtc = failedSince }
            : result;
    }
}
