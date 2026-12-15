using FlaUI.Core.AutomationElements;
using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

// Bildschirmfotos auf einem Mitarbeiter-Gerät (Empfänger, schließt zuletzt), Gegenstück: GeraetATests.Bildschirmfotos.cs.
public partial class GeraetBTests
{
    [Fact, TestPriority(55), Trait("Bereich", Bildschirmfotos.Bereich), Trait("Teil", DreiGeraete.Teil)]
    public Task T90_Bildschirmfotos_Empfaenger() =>
        Artefakte.SichereAsync(nameof(T90_Bildschirmfotos_Empfaenger), async () =>
        {
            await ZweiGeraete.BereiteAlarmprofilVorAsync(
                (await DeviceIdDerGegenseiteAsync("a")), new[] { await DeviceIdDerGegenseiteAsync("b"), await DeviceIdDerGegenseiteAsync("c") },
                DreiGeraete.ConfigVersion, DreiGeraete.Schwelle, Bildschirmfotos.AlarmText, profilName: Bildschirmfotos.ProfilName);

            using var app = new HaelpMiApp();
            Rendezvous.Signal("t90-b-bereit", E2EUmgebung.Raum);

            await Tray.KontextmenueFotografierenAsync(app.Automation, "04-tray-menue-mitarbeiter");

            BeendeKonfiguration();
            var einstellungen = app.OeffneEinstellungen(TimeSpan.FromSeconds(30));
            await Task.Delay(TimeSpan.FromSeconds(3));
            Bildschirmfotos.FensterGross(einstellungen, "05-konfigurieren-mitarbeiter");
            BeendeKonfiguration();
            Rendezvous.Signal("t90-b-fotos");

            await Rendezvous.WaitForAsync("t90-ausgeloest", GegenseiteTimeout);
            var popup = app.ErwartePopup("T90: Alarm von A auf B");
            var schliessen = Element(popup, "CloseButton").AsButton();
            Assert.False(schliessen.IsEnabled, "Schließen ist auf B vor jeder Rückmeldung frei (Schwelle 2).");
            await Task.Delay(TimeSpan.FromSeconds(1));
            Bildschirmfotos.Fenster(popup, "01-alarmfenster-empfaenger");

            Element(popup, "OnMyWayButton").AsButton().Invoke();
            Rendezvous.Signal("t90-b-unterwegs");
            await Task.Delay(TimeSpan.FromSeconds(2));
            Bildschirmfotos.Fenster(popup, "03a-nach-bin-unterwegs-eine-rueckmeldung");

            await Rendezvous.WaitForAsync("t90-c-unterwegs", SchrittTimeout);
            await WarteBisAsync(() => schliessen.IsEnabled, TimeSpan.FromSeconds(15),
                () => $"Schließen wird auf B nach der Rückmeldung von C nicht frei ({NameVon(popup, "ThresholdStatusText")}).");
            Bildschirmfotos.Fenster(popup, "03-nach-bin-unterwegs");
            Rendezvous.Signal("t90-b-fertig");
            await Rendezvous.WaitForAsync("t90-a-fertig", SchrittTimeout);
            schliessen.Invoke();
            await WarteBisAsync(() => !app.AlarmfensterOffen(), TimeSpan.FromSeconds(10), "Alarmfenster ist auf B nach dem Schließen noch offen.");

            Rendezvous.Signal("t90-b-zwei-bereit");
            await Rendezvous.WaitForAsync("t90-zwei-ausgeloest", GegenseiteTimeout);
            var popup2 = app.ErwartePopup("T90: Alarm von A auf B");
            Rendezvous.Signal("t90-b-zwei-gesehen");
            var schliessen2 = Element(popup2, "CloseButton").AsButton();
            await Rendezvous.WaitForAsync("t90-a-abbruch", SchrittTimeout);
            await WarteBisAsync(() => schliessen2.IsEnabled, TimeSpan.FromSeconds(15),
                () => $"Schließen wird auf B nach dem Abbruch nicht frei ({NameVon(popup2, "ThresholdStatusText")}).");
            await Task.Delay(TimeSpan.FromSeconds(1));
            Bildschirmfotos.Fenster(popup2, "03c-nach-abbruch-0-unterwegs");
            Console.WriteLine($"T90 nach Abbruch: {NameVon(popup2, "ThresholdStatusText")}");
            Rendezvous.Signal("t90-b-zwei-fertig");
            schliessen2.Invoke();
            await WarteBisAsync(() => !app.AlarmfensterOffen(), TimeSpan.FromSeconds(10), "Zweites Alarmfenster ist auf B nach dem Schließen noch offen.");
        }, "t90");
}
