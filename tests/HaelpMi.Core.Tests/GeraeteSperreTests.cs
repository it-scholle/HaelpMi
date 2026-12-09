using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Storage;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>#321: Was die Sperre eines Geräts bewirkt, ohne Netz und Signatur.</summary>
public sealed class GeraeteSperreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static DeviceEntry Geraet(bool gesperrt = false) =>
        new() { DeviceId = Guid.NewGuid(), ComputerName = "PC", Blocked = gesperrt };

    [Fact]
    public void Empfaenger_OhneGesperrte_MitGegenprobe()
    {
        var offen = Geraet();
        var zu = Geraet(gesperrt: true);

        var aktiv = RecipientResolver.OnlyActive([offen, zu], new HashSet<Guid>());

        Assert.Equal([offen.DeviceId], aktiv.Select(d => d.DeviceId));
        Assert.Equal(2, RecipientResolver.OnlyActive([offen, Geraet()], new HashSet<Guid>()).Count);
    }

    [Fact]
    public void Statusuebernahme_SetztDieSperre_UndHebtSieMitNeueremStandAuf()
    {
        var gerat = Geraet();
        var status = new Dictionary<Guid, DeviceStatus>
        {
            [gerat.DeviceId] = new() { Blocked = true, BlockedSetAtUtc = T0 },
        };

        Assert.True(GeraeteStatusUebernahme.Anwenden(status, [gerat], [], Guid.NewGuid(), out _, out _));
        Assert.True(gerat.Blocked);

        // Ein späterer Eintrag mit demselben Zeitpunkt ändert nichts (idempotent).
        Assert.False(GeraeteStatusUebernahme.Anwenden(status, [gerat], [], Guid.NewGuid(), out _, out _));

        // Wieder-Zulassen: neuerer Zeitpunkt, Sperre weg.
        status[gerat.DeviceId] = new DeviceStatus { Blocked = false, BlockedSetAtUtc = T0.AddMinutes(5) };
        Assert.True(GeraeteStatusUebernahme.Anwenden(status, [gerat], [], Guid.NewGuid(), out _, out _));
        Assert.False(gerat.Blocked);

        // Ein älterer Stand überschreibt den neueren nicht.
        status[gerat.DeviceId] = new DeviceStatus { Blocked = true, BlockedSetAtUtc = T0 };
        Assert.False(GeraeteStatusUebernahme.Anwenden(status, [gerat], [], Guid.NewGuid(), out _, out _));
        Assert.False(gerat.Blocked);
    }

    [Fact]
    public void Hinweis_AufEinemGesperrtenPc_NenntDenWeg_UndEntferntSichMitDerSperre()
    {
        var notice = SendBlockNotice.For(deviceRemoved: false, LicenseBlockReason.None, deviceBlocked: true);

        Assert.NotNull(notice);
        Assert.Contains("gesperrt", notice!.Message);
        Assert.Contains("wenden Sie sich", notice.Message);
        Assert.Null(SendBlockNotice.For(deviceRemoved: false, LicenseBlockReason.None, deviceBlocked: false));
        Assert.Equal("Gerät entfernt", SendBlockNotice.For(deviceRemoved: true, LicenseBlockReason.None, deviceBlocked: true)!.Title);
    }

    [Fact]
    public void Softwarestand_WirdAusDerMeldungUebernommen_UndGesaeubert()
    {
        var id = Guid.NewGuid();
        var devices = new List<DeviceEntry>();
        DeviceStore.Upsert(devices, id, Info("1.0.0"), T0);
        Assert.Equal("1.0.0", devices.Single().ProgramVersion);

        DeviceStore.Upsert(devices, id, Info("1.0.1\r\n<b>böse</b>" + new string('9', 100)), T0);
        Assert.Equal(32, devices.Single().ProgramVersion.Length);
        Assert.DoesNotContain("<", devices.Single().ProgramVersion);

        // Meldungen ohne Angabe (z. B. aus Gerüchten) lassen den bekannten Stand stehen.
        DeviceStore.Upsert(devices, id, Info(null), T0);
        Assert.NotEmpty(devices.Single().ProgramVersion);
    }

    private static DeviceUpsertInfo Info(string? version) =>
        new("PC", "u", "Raum", "1", Role.User, false, "10.0.0.1", AppConstants.AlarmTcpPort, null, ProgramVersion: version);
}
