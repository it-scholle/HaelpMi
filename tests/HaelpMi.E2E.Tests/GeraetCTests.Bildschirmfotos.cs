using FlaUI.Core.AutomationElements;
using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

// Zweiter Empfänger für die Bildschirmfotos, Gegenstück: GeraetATests.Bildschirmfotos.cs.
public partial class GeraetCTests
{
    [Fact, TestPriority(55), Trait("Bereich", Bildschirmfotos.Bereich), Trait("Teil", DreiGeraete.Teil)]
    public Task T90_Bildschirmfotos_ZweiterEmpfaenger() =>
        Artefakte.SichereAsync(nameof(T90_Bildschirmfotos_ZweiterEmpfaenger), async () =>
        {
            await ZweiGeraete.BereiteAlarmprofilVorAsync(
                (await DeviceIdDerGegenseiteAsync("a")), new[] { await DeviceIdDerGegenseiteAsync("b"), await DeviceIdDerGegenseiteAsync("c") },
                DreiGeraete.ConfigVersion, DreiGeraete.Schwelle, Bildschirmfotos.AlarmText, profilName: Bildschirmfotos.ProfilName);

            using var app = new HaelpMiApp();
            Rendezvous.Signal("t90-c-bereit", E2EUmgebung.Raum);
            Rendezvous.Signal("t90-c-fotos");

            await Rendezvous.WaitForAsync("t90-ausgeloest", GegenseiteTimeout);
            var popup = app.ErwartePopup("T90: Alarm von A auf C");
            await Rendezvous.WaitForAsync("t90-b-unterwegs", SchrittTimeout);
            Element(popup, "OnMyWayButton").AsButton().Invoke();
            Rendezvous.Signal("t90-c-unterwegs");
            var schliessen = Element(popup, "CloseButton").AsButton();
            await WarteBisAsync(() => schliessen.IsEnabled, TimeSpan.FromSeconds(15), "Schließen wird auf C nach der Rückmeldung nicht frei.");
            Rendezvous.Signal("t90-c-fertig");
            await Rendezvous.WaitForAsync("t90-a-fertig", SchrittTimeout);
            schliessen.Invoke();
            await WarteBisAsync(() => !app.AlarmfensterOffen(), TimeSpan.FromSeconds(10), "Alarmfenster ist auf C nach dem Schließen noch offen.");

            Rendezvous.Signal("t90-c-zwei-bereit");
            await Rendezvous.WaitForAsync("t90-zwei-ausgeloest", GegenseiteTimeout);
            var popup2 = app.ErwartePopup("T90: Alarm von A auf C");
            Rendezvous.Signal("t90-c-zwei-gesehen");
            var schliessen2 = Element(popup2, "CloseButton").AsButton();
            await Rendezvous.WaitForAsync("t90-a-abbruch", SchrittTimeout);
            await WarteBisAsync(() => schliessen2.IsEnabled, TimeSpan.FromSeconds(15), "Schließen wird auf C nach dem Abbruch nicht frei.");
            Rendezvous.Signal("t90-c-zwei-fertig");
            schliessen2.Invoke();
            await WarteBisAsync(() => !app.AlarmfensterOffen(), TimeSpan.FromSeconds(10), "Zweites Alarmfenster ist auf C nach dem Schließen noch offen.");
        }, "t90");
}
