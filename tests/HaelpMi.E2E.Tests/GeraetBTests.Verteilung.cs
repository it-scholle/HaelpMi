using FlaUI.Core.AutomationElements;
using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

public partial class GeraetBTests
{
    /// <summary>Gegenstück: GeraetATests.T56_Alarm_WaehrendDerVerteilung.</summary>
    [Fact, TestPriority(95), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Verteilung")]
    public Task T56_Alarm_WaehrendDerVerteilung() =>
        Artefakte.SichereAsync(nameof(T56_Alarm_WaehrendDerVerteilung), async () =>
        {
            var b = EigeneDeviceId();
            var a = await DeviceIdDerGegenseiteAsync("a");
            await BereiteAlarmprofilVorAsync(a, b, 0);
            await WarteAufGeraetAsync(a, DiscoveryTimeout);

            using var app = new HaelpMiApp();
            Assert.False(app.AlarmfensterOffen(), "T56: Vor dem Alarm ist schon ein Alarmfenster offen.");
            Rendezvous.Signal("t56-b-bereit");
            await Rendezvous.WaitForAsync("t56-aus", GegenseiteTimeout);

            var popup = app.ErwartePopup("T56 von A");
            Element(popup, "OnMyWayButton").AsButton().Invoke();
            var schliessen = Element(popup, "CloseButton").AsButton();
            await WarteBisAsync(() => schliessen.IsEnabled, TimeSpan.FromSeconds(15), "T56: Schließen wird nach 'Bin unterwegs' nicht frei.");
            schliessen.Invoke();
            await WarteBisAsync(() => !app.AlarmfensterOffen(), TimeSpan.FromSeconds(10), "T56: Alarmfenster ist nach dem Schließen noch offen.");
            Rendezvous.Signal("t56-b-fertig");
        }, "t56");
}
