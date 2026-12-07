namespace HaelpMi.Core.Licensing;

/// <summary>
/// Wann der Agent den Lizenzstand ohne Neustart erneut prüft: zur Warnschwelle, kurz nach dem
/// Ablauf und sonst spätestens nach <see cref="MaxInterval"/> (neue Tageszählung; Standby und
/// Uhrumstellung meldet Windows dem Agent zusätzlich). Rein lokal, kein Netzwerkverkehr.
/// </summary>
public static class LicenseRecheckSchedule
{
    public static readonly TimeSpan MaxInterval = TimeSpan.FromDays(1);

    /// <summary>Beide Schwellen gelten erst echt danach (<see cref="LicenseReader"/>: "Ablauf &lt; jetzt", Evaluator: abgerundete Resttage), deshalb knapp danach prüfen.</summary>
    private static readonly TimeSpan AfterThresholdMargin = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Abstand, wenn die Lizenzdatei nicht lesbar war oder die Lizenz beim Lesen noch gültig war und seitdem
    /// abgelaufen ist. Nicht sofort: Scheitert das Neulesen dauerhaft (Datei gesperrt, Platte voll), liefe die Prüfung sonst ohne Pause auf dem UI-Thread.
    /// </summary>
    public static readonly TimeSpan StaleRetryDelay = TimeSpan.FromMinutes(1);

    public static DateTime NextCheckUtc(LicenseCheckResult result, DateTime utcNow)
    {
        if (result.ReadFailedSinceUtc is not null || result.PendingSwitchUndecided)
        {
            return utcNow + StaleRetryDelay;
        }

        var next = utcNow + MaxInterval;
        if (result.Status != LicenseStatus.Valid || result.License is not { } license)
        {
            return next;
        }

        // LicenseWarningEvaluator rundet die Resttage ab: "bald ab" gilt schon ab weniger als WarningWindowDays + 1 Tagen.
        var warningAt = license.ExpiryDateUtc.AddDays(-(LicenseWarningEvaluator.WarningWindowDays + 1)) + AfterThresholdMargin;
        var expiredAt = license.ExpiryDateUtc + AfterThresholdMargin;
        if (expiredAt <= utcNow)
        {
            return utcNow + StaleRetryDelay;
        }

        foreach (var candidate in new[] { warningAt, expiredAt })
        {
            if (candidate > utcNow && candidate < next)
            {
                next = candidate;
            }
        }

        return next;
    }
}
