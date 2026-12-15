using FlaUI.Core.AutomationElements;
using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

public partial class GeraetBTests
{
    /// <summary>Nach T32, letzter Test auf B. Gegenstück: GeraetATests.T42_Migration_VomKundenstand_AdminZuerst.</summary>
    [Fact, TestPriority(180), Trait("Bereich", "Migration"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T42_Migration_VomKundenstand_AdminZuerst() =>
        Artefakte.SichereAsync(nameof(T42_Migration_VomKundenstand_AdminZuerst), async () =>
        {
            if (!Migration.Pruefbar())
            {
                return;
            }

            var b = await Migration.BeginneMitKundenstandAsync(Role.User, "B");
            Rendezvous.Signal("t42-b-id", b.ToString());
            // Die Umstellung vergibt eine neue Geräte-ID; die Marke aus T1 wäre für spätere Fälle (T54, T56) veraltet.
            Rendezvous.Signal("b-installiert", b.ToString());
            var a = Guid.Parse((await Rendezvous.WaitForAsync("t42-a-id", Migration.Wartezeit)).Trim());
            await ZweiGeraete.BereiteAlarmprofilVorAsync(a, b, Migration.ConfigVersion, vorErsterSignatur: true);
            await BeantworteMigrationsalarmAsync("alt-alt");

            // Der Kundenstand schließt sein Alarmfenster nicht zuverlässig; ein Neustart räumt auf, ohne den Schließpfad zu prüfen.
            await ZweiGeraete.AgentNeustartMitAnlaufAsync();
            await BeantworteMigrationsalarmAsync("neu-alt");

            await Rendezvous.WaitForAsync("t42-a-fertig", ZweiGeraete.SchrittTimeout);
            await ZweiGeraete.AgentNeustartMitAnlaufAsync();
            await Migration.AktualisiereAsync(Role.User, "B");
            await BeantworteMigrationsalarmAsync("neu-neu");
        }, Migration.Praefix);

    private static async Task BeantworteMigrationsalarmAsync(string stand)
    {
        using var app = new HaelpMiApp();
        Assert.False(app.AlarmfensterOffen(), $"T42 ({stand}): Vor dem Alarm ist schon ein Alarmfenster offen.");
        Rendezvous.Signal($"t42-b-bereit-{stand}", E2EUmgebung.Raum);

        // Vor „neu-alt“ aktualisiert A erst noch.
        await Rendezvous.WaitForAsync($"t42-a-ausgeloest-{stand}", Migration.InstallationsTimeout);
        var popup = app.WarteAufAlarmfenster(PopupTimeout);
        Element(popup, "OnMyWayButton").AsButton().Invoke();
        Rendezvous.Signal($"t42-b-quittiert-{stand}");

        // Ein sofortiger Neustart würde die noch unterwegs befindliche Antwort an A verlieren.
        await Rendezvous.WaitForAsync($"t42-a-gesehen-{stand}", ZweiGeraete.SchrittTimeout);
    }
}
