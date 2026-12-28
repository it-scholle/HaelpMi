using System;
using HaelpMi.InstallCreator.Licensing;
using Xunit;

namespace HaelpMi.InstallCreator.Tests;

/// <summary>Creator rechnet den eingegebenen letzten gültigen Tag in den Ablaufzeitpunkt um (Gegenstück zu Core.LicenseExpiry).</summary>
public class LicenseExpiryTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [Fact]
    public void ToExpiryUtc_IsStartOfNextLocalDay()
    {
        Assert.Equal(new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Utc), LicenseExpiry.ToExpiryUtc(new DateTime(2026, 12, 31), Berlin));
        Assert.Equal(new DateTime(2026, 6, 30, 22, 0, 0, DateTimeKind.Utc), LicenseExpiry.ToExpiryUtc(new DateTime(2026, 6, 30), Berlin));
    }

    [Theory]
    [InlineData(2026, 3, 29)]
    [InlineData(2026, 10, 25)]
    [InlineData(2026, 12, 31)]
    public void RoundTrip_ReturnsEnteredDay(int y, int m, int d)
    {
        var day = new DateTime(y, m, d);
        Assert.Equal(day, LicenseExpiry.ToLastValidDay(LicenseExpiry.ToExpiryUtc(day, Berlin), Berlin));
    }
}
