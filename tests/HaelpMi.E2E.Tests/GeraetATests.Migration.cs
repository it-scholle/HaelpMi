using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>Letzter Test auf A, nach T38 (ein Kundenstand-Umstieg davor ließ T38 an einer Firewall-Abfrage für HaelpMi.Config scheitern): A bekommt eine neue Geräte-ID. Gegenstück: GeraetBTests.T42_Migration_VomKundenstand_AdminZuerst.</summary>
    [Fact, TestPriority(185), Trait("Bereich", "Migration"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T42_Migration_VomKundenstand_AdminZuerst() =>
        Artefakte.SichereAsync(nameof(T42_Migration_VomKundenstand_AdminZuerst), async () =>
        {
            if (!Migration.Pruefbar())
            {
                return;
            }

            var a = await Migration.BeginneMitKundenstandAsync(Role.Admin, "A");
            Rendezvous.Signal("t42-a-id", a.ToString());
            // Die Umstellung vergibt eine neue Geräte-ID; die Marke aus T1 wäre für spätere Fälle (T54, T56) veraltet.
            Rendezvous.Signal("a-installiert", a.ToString());
            var b = Guid.Parse((await Rendezvous.WaitForAsync("t42-b-id", Migration.Wartezeit)).Trim());
            await ZweiGeraete.BereiteAlarmprofilVorAsync(a, b, Migration.ConfigVersion, vorErsterSignatur: true);
            await LoeseMigrationsalarmAusAsync("alt-alt", b);

            await Migration.AktualisiereAsync(Role.Admin, "A");
            await LoeseMigrationsalarmAusAsync("neu-alt", b);

            Rendezvous.Signal("t42-a-fertig");
            await LoeseMigrationsalarmAusAsync("neu-neu", b);
        }, Migration.Praefix);

    private static async Task LoeseMigrationsalarmAusAsync(string stand, Guid b)
    {
        var raumB = (await Rendezvous.WaitForAsync($"t42-b-bereit-{stand}", Migration.InstallationsTimeout)).Trim();
        await ZweiGeraete.WarteAufGeraetAsync(b, ZweiGeraete.DiscoveryTimeout);
        using var app = new HaelpMiApp();
        DrueckeHotkey(ZweiGeraete.AlarmHotkey);
        Rendezvous.Signal($"t42-a-ausgeloest-{stand}");
        var banner = app.WarteAufSenderBanner(TimeSpan.FromSeconds(10));
        try
        {
            await Rendezvous.WaitForAsync($"t42-b-quittiert-{stand}", ZweiGeraete.SchrittTimeout);
            var quittiert = DateTimeOffset.UtcNow;
            await WarteBisAsync(() => AufDemWeg(banner).Any(n => n.StartsWith(raumB + " - ", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(15),
                () => $"T42 ({stand}): „Bin unterwegs“ von B ('{raumB}') erscheint nicht unter „Auf dem Weg“ " +
                      $"({(DateTimeOffset.UtcNow - quittiert).TotalSeconds:0.0} s nach B-Quittierung). " +
                      $"Auf dem Weg: [{string.Join(" | ", AufDemWeg(banner))}], AckedText: '{NameVon(banner, "AckedText")}'.");
        }
        finally
        {
            // B darf seinen Agent erst neu starten, wenn A die Antwort gesehen hat (oder der Test scheitert).
            Rendezvous.Signal($"t42-a-gesehen-{stand}");
            BrecheAlarmAbFallsAktiv(banner);
            await app.SchliesseSenderBannerAsync();
        }
    }
}
