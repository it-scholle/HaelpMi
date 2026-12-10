using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>
    /// T56 (Alarm-Teil): A verteilt einen neuen signierten Stand und löst den Alarm aus, sobald B ihn übernommen hat, ohne Wartezeit
    /// dazwischen. Die Verteilung eines Update-Pakets (T49 ff.) braucht den Test-Anbieterschlüssel und kommt dazu; bis dahin
    /// steht die Konfigurationsverteilung für sie. Gegenstück: GeraetBTests.T56_Alarm_WaehrendDerVerteilung.
    /// </summary>
    [Fact, TestPriority(61), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Verteilung")]
    public Task T56_Alarm_WaehrendDerVerteilung() =>
        Artefakte.SichereAsync(nameof(T56_Alarm_WaehrendDerVerteilung), async () =>
        {
            var a = EigeneDeviceId();
            var b = await DeviceIdDerGegenseiteAsync("b");
            await BereiteAlarmprofilVorAsync(a, b, 0);
            await Rendezvous.WaitForAsync("t56-b-bereit", GegenseiteTimeout);
            await WarteAufGeraetAsync(b, DiscoveryTimeout);

            using var app = new HaelpMiApp();
            await app.SchliesseSenderBannerAsync();
            var ausgeloest = DateTimeOffset.UtcNow;
            DrueckeHotkey(AlarmHotkey);
            Rendezvous.Signal("t56-aus");
            var banner = app.ErwarteBanner("T56");
            try
            {
                await WarteBisAsync(() => NameVon(banner, "AckedText") == "Empfangen: 1 von 1", QuittungFrist - (DateTimeOffset.UtcNow - ausgeloest),
                    () => $"T56: A zeigt {QuittungFrist.TotalSeconds:0} s nach dem Hotkey '{NameVon(banner, "AckedText")}' statt 'Empfangen: 1 von 1'.");
                await Rendezvous.WaitForAsync("t56-b-fertig", SchrittTimeout);
            }
            finally
            {
                BrecheAlarmAbFallsAktiv(banner);
                await app.SchliesseSenderBannerAsync();
            }
        }, "t56");
}
