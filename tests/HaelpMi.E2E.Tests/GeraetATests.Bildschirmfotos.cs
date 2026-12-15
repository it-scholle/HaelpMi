using FlaUI.Core.AutomationElements;
using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

// Bildschirmfotos für Website und Kurzanleitung; Gegenstücke in GeraetBTests.Bildschirmfotos.cs und GeraetCTests.Bildschirmfotos.cs.
// Läuft nur mit Filter Bereich=Screenshots (Workflow e2e.yml) und nach T47; Marken mit Präfix "t90-".
public partial class GeraetATests
{
    [Fact, TestPriority(55), Trait("Bereich", Bildschirmfotos.Bereich), Trait("Teil", DreiGeraete.Teil)]
    public Task T90_Bildschirmfotos_Absender() =>
        Artefakte.SichereAsync(nameof(T90_Bildschirmfotos_Absender), async () =>
        {
            var (a, b, c) = await DreiGeraete.DeviceIdsAsync();
            await BereiteAlarmprofilVorAsync(a, new[] { b, c }, DreiGeraete.ConfigVersion, DreiGeraete.Schwelle,
                Bildschirmfotos.AlarmText, profilName: Bildschirmfotos.ProfilName);
            await Rendezvous.WaitForAsync("t90-b-bereit", GegenseiteTimeout);
            await Rendezvous.WaitForAsync("t90-c-bereit", GegenseiteTimeout);
            await WarteAufGeraetAsync(b, DiscoveryTimeout);
            await WarteAufGeraetAsync(c, DiscoveryTimeout);

            using var app = new HaelpMiApp();
            await app.SchliesseSenderBannerAsync();

            BeendeKonfiguration();
            var dashboard = app.OeffneUeberVerknuepfung(Role.Admin, TimeSpan.FromSeconds(30));
            await Task.Delay(TimeSpan.FromSeconds(4));
            Bildschirmfotos.FensterGross(dashboard, "06-admin-dashboard");
            Element(dashboard, "DevicesTabItem").AsTabItem().Select();
            await Task.Delay(TimeSpan.FromSeconds(2));
            Bildschirmfotos.FensterGross(dashboard, "06b-admin-dashboard-geraete");
            BeendeKonfiguration();

            // Sender Empfang gewählt: die Empfängerliste zeigt die zugeordneten Räume (grün markiert).
            var raumA = $"{E2EUmgebung.Raum} ({E2EUmgebung.Raumnummer})";
            var seite = DashboardSeite.Oeffne(app);
            seite.WaehleTab("Alarm-Profile");
            await seite.WaehleProfilAsync(Bildschirmfotos.ProfilName);
            await seite.KlickeListenEintragAsync("SenderRoomsList", n => n.StartsWith(raumA, StringComparison.Ordinal), $"Sender-Raum {raumA}",
                () => seite.HatListenEintraege("RecipientRoomsList"));
            await Task.Delay(TimeSpan.FromSeconds(1));
            Bildschirmfotos.FensterGross(seite.Fenster, "06c-dashboard-sender-empfaenger");
            BeendeKonfiguration();

            await Tray.KontextmenueFotografierenAsync(app.Automation, "04-tray-menue-admin");

            await Rendezvous.WaitForAsync("t90-b-fotos", GegenseiteTimeout);
            await Rendezvous.WaitForAsync("t90-c-fotos", GegenseiteTimeout);

            DrueckeHotkey(AlarmHotkey);
            Rendezvous.Signal("t90-ausgeloest", $"{E2EUmgebung.Raum} ({E2EUmgebung.Raumnummer})");
            var banner = app.ErwarteBanner("T90: Alarm von A");
            await Task.Delay(TimeSpan.FromSeconds(1.5));
            Bildschirmfotos.Fenster(banner, "02a-absender-alarm-laeuft");

            try
            {
                await Rendezvous.WaitForAsync("t90-b-unterwegs", SchrittTimeout);
                await WarteBisAsync(() => AufDemWeg(banner).Count >= 1, TimeSpan.FromSeconds(15), "'Auf dem Weg' bleibt leer.");
                Bildschirmfotos.Fenster(banner, "02b-absender-erste-rueckmeldung");

                await Rendezvous.WaitForAsync("t90-c-unterwegs", SchrittTimeout);
                await WarteBisAsync(() => NameVon(banner, "AckedText") == "Empfangen: 2 von 2", TimeSpan.FromSeconds(15),
                    () => $"Sender-Banner zeigt '{NameVon(banner, "AckedText")}' statt 'Empfangen: 2 von 2'.");
                await WarteBisAsync(() => NameVon(banner, "StatusText") == "Alarm beendet", TimeSpan.FromSeconds(20),
                    () => $"Sender-Banner zeigt '{NameVon(banner, "StatusText")}' statt 'Alarm beendet'.");
            }
            finally
            {
                Bildschirmfotos.Fenster(banner, "02c-absender-alarm-beendet");
                BrecheAlarmAbFallsAktiv(banner);
            }

            Rendezvous.Signal("t90-a-fertig");
            await Rendezvous.WaitForAsync("t90-b-fertig", SchrittTimeout);
            await Rendezvous.WaitForAsync("t90-c-fertig", SchrittTimeout);
            await app.SchliesseBannerAsync(banner);

            // Zweiter Alarm: niemand meldet sich, A bricht ab; Empfänger zeigen 0 Personen unterwegs und Schließen ist frei.
            await Rendezvous.WaitForAsync("t90-b-zwei-bereit", SchrittTimeout);
            await Rendezvous.WaitForAsync("t90-c-zwei-bereit", SchrittTimeout);
            DrueckeHotkey(AlarmHotkey);
            Rendezvous.Signal("t90-zwei-ausgeloest");
            var banner2 = app.ErwarteBanner("T90: Alarm von A");
            await Rendezvous.WaitForAsync("t90-b-zwei-gesehen", SchrittTimeout);
            await Rendezvous.WaitForAsync("t90-c-zwei-gesehen", SchrittTimeout);
            Element(banner2, "CancelButton").AsButton().Invoke();
            Rendezvous.Signal("t90-a-abbruch");
            await Rendezvous.WaitForAsync("t90-b-zwei-fertig", SchrittTimeout);
            await Rendezvous.WaitForAsync("t90-c-zwei-fertig", SchrittTimeout);
            await app.SchliesseBannerAsync(banner2);
        }, "t90");
}
