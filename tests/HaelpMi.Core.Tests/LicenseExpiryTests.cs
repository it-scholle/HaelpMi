using HaelpMi.Core.Licensing;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Ablaufdatum = letzter gültiger Tag (Ortszeit), ungültig erst ab dem Folgetag.</summary>
public class LicenseExpiryTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private static readonly Guid Gruppe = Guid.NewGuid();

    private static DateTime Utc(int y, int m, int d, int h = 0, int min = 0, int s = 0) => new(y, m, d, h, min, s, DateTimeKind.Utc);

    private static License Lizenz(DateTime expiryUtc) =>
        new(Gruppe, LicenseTier.S, 10, Utc(2026, 1, 1), expiryUtc, "sig");

    private static LicenseStatus Status(DateTime expiryUtc, DateTime nowUtc) =>
        nowUtc > expiryUtc ? LicenseStatus.Expired : LicenseStatus.Valid;

    [Fact]
    public void ToExpiryUtc_Winter_IsStartOfNextLocalDay()
    {
        Assert.Equal(Utc(2026, 12, 31, 23), LicenseExpiry.ToExpiryUtc(new DateTime(2026, 12, 31), Berlin));
    }

    [Fact]
    public void ToExpiryUtc_Summer_IsStartOfNextLocalDay()
    {
        Assert.Equal(Utc(2026, 6, 30, 22), LicenseExpiry.ToExpiryUtc(new DateTime(2026, 6, 30), Berlin));
    }

    [Fact]
    public void ToExpiryUtc_IgnoresTimeOfDayOfInput()
    {
        Assert.Equal(Utc(2026, 12, 31, 23), LicenseExpiry.ToExpiryUtc(new DateTime(2026, 12, 31, 15, 30, 0), Berlin));
    }

    [Theory]
    [InlineData(2026, 3, 28)]
    [InlineData(2026, 3, 29)] // Umstellung auf Sommerzeit: 23-Stunden-Tag
    [InlineData(2026, 10, 24)]
    [InlineData(2026, 10, 25)] // Umstellung auf Winterzeit: 25-Stunden-Tag
    [InlineData(2026, 12, 31)]
    public void RoundTrip_ReturnsEnteredDay(int y, int m, int d)
    {
        var day = new DateTime(y, m, d);
        Assert.Equal(day, LicenseExpiry.ToLastValidDay(LicenseExpiry.ToExpiryUtc(day, Berlin), Berlin));
    }

    [Fact]
    public void LastDay_StillValidUntilLocalMidnight_ThenExpired()
    {
        var expiry = LicenseExpiry.ToExpiryUtc(new DateTime(2026, 12, 31), Berlin);

        Assert.Equal(LicenseStatus.Valid, Status(expiry, Utc(2026, 12, 31, 0, 0, 0)));      // 01:00 Ortszeit
        Assert.Equal(LicenseStatus.Valid, Status(expiry, Utc(2026, 12, 31, 22, 59, 59)));   // 23:59:59 Ortszeit
        Assert.Equal(LicenseStatus.Expired, Status(expiry, Utc(2027, 1, 1, 0, 0, 1)));      // Folgetag 01:00:01 Ortszeit
    }

    [Fact]
    public void LastDay_ShowsZeroDaysBanner_NextDayIsExpired()
    {
        var expiry = LicenseExpiry.ToExpiryUtc(new DateTime(2026, 12, 31), Berlin);
        var lastDayNoon = Utc(2026, 12, 31, 11);

        var warning = LicenseWarningEvaluator.Evaluate(new LicenseCheckResult(LicenseStatus.Valid, Lizenz(expiry)), lastDayNoon);
        Assert.Equal(LicenseWarningLevel.ExpiringSoon, warning.Level);
        Assert.Equal(0, warning.DaysRemaining);

        var nextDay = Utc(2027, 1, 1, 11);
        Assert.Equal(LicenseWarningLevel.Expired,
            LicenseWarningEvaluator.Evaluate(new LicenseCheckResult(LicenseStatus.Expired, Lizenz(expiry)), nextDay).Level);
    }

    [Fact]
    public void OldLicense_StoredAsMidnightUtc_ShowsEnteredDate_ValidityUnchanged()
    {
        // bisher ausgestellt: eingegebenes Datum als 00:00 (UTC) gespeichert
        var old = Utc(2026, 12, 31);
        Assert.Equal(new DateTime(2026, 12, 31), LicenseExpiry.ToLastValidDay(old, Berlin));
        Assert.Equal(LicenseStatus.Expired, Status(old, Utc(2026, 12, 31, 0, 0, 1)));
    }
}
