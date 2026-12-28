using System.Text;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>AP 7 (#324) mit AP 4 (#321): Welche PCs in den Update-Wellen zählen, richtet sich nach dem signierten Geräteverzeichnis.</summary>
public sealed class ApprovedDevicesTests : IDisposable
{
    private readonly TestAppDataScope _daten = new();
    private readonly VertrauenTestUmgebung _kunde = new();

    public void Dispose() => _daten.Dispose();

    private AngenommeneKonfiguration Signiert(Action<SharedConfig> fuelle)
    {
        var admin = _kunde.Geraet(Role.Admin);
        var konfiguration = new SharedConfig { ConfigVersion = 1 };
        fuelle(konfiguration);
        var inhalt = Encoding.UTF8.GetString(KonfigurationsInhalt.Schreibe(new KonfigurationsInhalt
        {
            Formatversion = KonfigurationsInhalt.AktuelleFormatversion,
            Zeitpunkt = DateTimeOffset.UtcNow,
            Epoche = 1,
            Konfiguration = konfiguration,
        }));
        var umschlag = _kunde.Signiere(UmschlagArt.Konfiguration, admin, inhalt);
        var vertrauen = new KonfigurationsVertrauen(_kunde.Liste(), null!, _ => admin.Ausweis);
        return vertrauen.PruefeEmpfangene(umschlag, null).Wert!;
    }

    [Fact]
    public void OhneSignierteKonfiguration_ZaehltNurDieserPc()
    {
        var self = Guid.NewGuid();
        var devices = new ApprovedDevices(self, () => null);

        Assert.True(devices.IsConfirmed(self));
        Assert.False(devices.IsConfirmed(Guid.NewGuid()));
        Assert.Equal(1, devices.Count);
    }

    [Fact]
    public void ZugelasseneZaehlen_GesperrteUndGeloeschteNicht_UndDieserPcImmer()
    {
        var self = Guid.NewGuid();
        var (ok, blocked, removed, deleted, unknown) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var config = Signiert(c =>
        {
            foreach (var id in new[] { ok, blocked, removed, deleted })
            {
                c.DeviceDirectory[id] = _kunde.Geraet(Role.User).Fingerabdruck.ToString();
            }

            c.DeviceStatus[blocked] = new DeviceStatus { Blocked = true };
            c.DeviceStatus[removed] = new DeviceStatus { Removed = true };
            c.DeviceStatus[deleted] = new DeviceStatus { DeletedAtUtc = DateTimeOffset.UtcNow };
        });

        var devices = new ApprovedDevices(self, () => config);

        Assert.True(devices.IsConfirmed(ok));
        Assert.True(devices.IsConfirmed(self));
        Assert.False(devices.IsConfirmed(blocked));
        Assert.False(devices.IsConfirmed(removed));
        Assert.False(devices.IsConfirmed(deleted));
        Assert.False(devices.IsConfirmed(unknown));
        Assert.Equal(2, devices.Count);
    }
}
