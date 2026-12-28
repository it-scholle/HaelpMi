namespace HaelpMi.Core.Licensing;

/// <summary>
/// Das Ablaufdatum, das Menschen sehen und eingeben, ist der LETZTE gültige Tag (Ortszeit). Gespeichert und
/// geprüft wird im Dateiformat unverändert ein Zeitpunkt: der Beginn des Folgetags, ab dem die Lizenz
/// abgelaufen ist (<see cref="LicenseReader"/>: Ablauf &lt; jetzt). Nur diese Klasse übersetzt zwischen beiden.
/// </summary>
public static class LicenseExpiry
{
    /// <summary>Zeitpunkt (UTC), ab dem die Lizenz abgelaufen ist, wenn <paramref name="lastValidDay"/> der letzte gültige Tag ist.</summary>
    public static DateTime ToExpiryUtc(DateTime lastValidDay, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var nextDayStart = DateTime.SpecifyKind(lastValidDay.Date.AddDays(1), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(nextDayStart, zone);
    }

    /// <summary>Letzter Tag (Ortszeit), an dem die Lizenz mit dem gespeicherten Zeitpunkt <paramref name="expiryUtc"/> noch gilt.</summary>
    public static DateTime ToLastValidDay(DateTime expiryUtc, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var utc = DateTime.SpecifyKind(expiryUtc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc.AddTicks(-1), zone).Date;
    }
}
