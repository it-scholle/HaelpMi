using FlaUI.Core.AutomationElements;
using HaelpMi.Core.UpdateArea;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Zwei Verteilungen nach T49, jede mit eigenem Paket und eigenem Markenpräfix:
/// <list type="bullet">
/// <item>T54, T56 und T50 („t54“): Paket „sprung“ (überspringt zwei Versionen). B hat ein offenes Alarmfenster, wenn A freigibt: Das
/// Update wartet bis zum Ende des Alarms (T56). C ist bei der Freigabe aus und holt es nach dem Einschalten nach (T50). Während der
/// Verteilung signiert A eine neue Konfiguration; sie kommt bei B und C an (T54).</item>
/// <item>T52 („t52“): Brückenversion und Nachfolger mit kleinster Ausgangsversion = Brücke. A, B und C gehen über beide Stufen, C war
/// bei der Freigabe aus.</item>
/// <item>T51 („t51“): C wird neu installiert (User-Installer des Ausgangsstands), A lässt ihn zu, er holt sich die aktuelle Version.</item>
/// </list>
/// Alle Wege der Verteilung laufen wie beim Kunden von selbst; A nutzt die Schnittstelle des Dashboards (siehe <see cref="UpdateKette"/>).
/// </summary>
internal static class UpdateSprung
{
    /// <summary>Etwas kürzer als die Sperrzeit von 2 Minuten, damit die Prüfung nicht am Rand scheitert.</summary>
    private static readonly TimeSpan SperrzeitPruefung = TimeSpan.FromSeconds(90);

    private const string KonfigText = "E2E-Alarm A an B (Konfig während Verteilung)";

    private static readonly TimeSpan PausenFrist = TimeSpan.FromSeconds(90);

    // ------------------------------------------------------------------ T54 / T56 / T50

    public static async Task SprungAufAAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        var paket = UpdateKette.LiesPaket("sprung");
        var a = EigeneDeviceId();
        var b = await DeviceIdDerGegenseiteAsync("b");
        var mitC = E2EUmgebung.MitGeraet("c");
        UpdateKette.StelleDienstSicher("A");
        Assert.NotEqual(paket.Version, UpdateKette.InstallierteVersion());

        await UpdateKette.LiesEinAsync(paket);
        Rendezvous.Signal("t54-ziel", paket.Version);
        await UpdateKette.GibDiesemPcFreiUndWarteAsync(paket, "A");
        Rendezvous.Signal("t54-a-aktuell", paket.Version);

        await BereiteAlarmprofilVorAsync(a, [b], 1000, 1, "E2E-Alarm A an B");
        Rendezvous.Signal("t54-a-profil");
        if (mitC)
        {
            await Rendezvous.WaitForAsync("t54-c-aus", GegenseiteTimeout);
        }

        await Rendezvous.WaitForAsync("t54-b-bereit", GegenseiteTimeout);
        await WarteAufGeraetAsync(b, DiscoveryTimeout);

        // T56: B hat ein offenes Alarmfenster, wenn die Freigabe für alle kommt.
        using (var app = new HaelpMiApp())
        {
            await app.SchliesseSenderBannerAsync();
            DrueckeHotkey(AlarmHotkey);
            var banner = app.ErwarteBanner("T56 Update");
            try
            {
                await Rendezvous.WaitForAsync("t54-b-popup", SchrittTimeout);
                await UpdateKette.FuehreAusAsync(UpdateAreaAction.ApproveAll, "Für alle PCs freigeben");
                Rendezvous.Signal("t54-freigegeben");
                await Rendezvous.WaitForAsync("t54-b-geschlossen", GegenseiteTimeout);
                await WarteBisAsync(() => NameVon(banner, "AckedText") == "Empfangen: 1 von 1", TimeSpan.FromSeconds(30),
                    () => $"T56: A zeigt '{NameVon(banner, "AckedText")}' statt 'Empfangen: 1 von 1'.");
            }
            finally
            {
                BrecheAlarmAbFallsAktiv(banner);
                await app.SchliesseSenderBannerAsync();
            }
        }

        // T54: Konfigurationsänderung, während die Verteilung läuft (A startet dafür seinen Agent neu, auch die Paketquelle).
        await BereiteAlarmprofilVorAsync(a, [b], 1000, 1, KonfigText);
        Rendezvous.Signal("t54-konfig", KonfigText);
        await Rendezvous.WaitForAsync("t54-b-aktuell", UpdateKette.Verteilung);
        if (mitC)
        {
            Rendezvous.Signal("t54-c-an");
            await Rendezvous.WaitForAsync("t54-c-aktuell", UpdateKette.Verteilung);
        }
    }

    /// <summary>B: T56 (Alarm während der Verteilung) und die Konfigurationsänderung von T54.</summary>
    public static async Task AlarmWaehrendVerteilungAufBAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        var b = EigeneDeviceId();
        var a = await DeviceIdDerGegenseiteAsync("a");
        UpdateKette.StelleDienstSicher("B");
        var vorher = UpdateKette.InstallierteVersion();
        var ziel = (await Rendezvous.WaitForAsync("t54-ziel", GegenseiteTimeout)).Trim();
        await Rendezvous.WaitForAsync("t54-a-profil", UpdateKette.EigenesUpdate + TimeSpan.FromMinutes(5));
        await BereiteAlarmprofilVorAsync(a, [b], 1000, 1, "E2E-Alarm A an B");
        Rendezvous.Signal("t54-b-bereit");
        await WarteAufGeraetAsync(a, DiscoveryTimeout);

        using var app = new HaelpMiApp();
        var popup = app.ErwartePopup("T56 Update von A", DiscoveryTimeout + TimeSpan.FromSeconds(15));
        Rendezvous.Signal("t54-b-popup");
        await Rendezvous.WaitForAsync("t54-freigegeben", SchrittTimeout);

        // Das Fenster bleibt offen: Der Dienst darf nichts annehmen und der Stand muss gleich bleiben.
        var ende = DateTime.UtcNow + PausenFrist;
        while (DateTime.UtcNow < ende)
        {
            var status = await UpdateKette.DienstStatusAsync();
            Assert.True(status.UpdatePhase is null && UpdateKette.InstallierteVersion() == vorher,
                $"T56: Während des offenen Alarmfensters startet ein Update (Phase {status.UpdatePhase}, Version {UpdateKette.InstallierteVersion()}).");
            Assert.True(app.AlarmfensterOffen(), "T56: Das Alarmfenster wurde vor der Zeit geschlossen.");
            await Task.Delay(TimeSpan.FromSeconds(5));
        }

        Element(popup, "OnMyWayButton").AsButton().Invoke();
        var schliessen = Element(popup, "CloseButton").AsButton();
        await WarteBisAsync(() => schliessen.IsEnabled, TimeSpan.FromSeconds(60),
            () => $"T56: Schließen wird nach 'Bin unterwegs' nicht frei ({NameVon(popup, "ThresholdStatusText")}).");
        schliessen.Invoke();
        await WarteBisAsync(() => !app.AlarmfensterOffen(), TimeSpan.FromSeconds(10), "T56: Alarmfenster ist nach dem Schließen noch offen.");
        Rendezvous.Signal("t54-b-geschlossen");

        // Sperrzeit nach dem Alarmende (2 Minuten): Das Update beginnt nicht sofort, sondern erst danach.
        var sperrende = DateTime.UtcNow + SperrzeitPruefung;
        while (DateTime.UtcNow < sperrende)
        {
            var status = await UpdateKette.DienstStatusAsync();
            Assert.True(status.UpdatePhase is null && UpdateKette.InstallierteVersion() == vorher,
                $"T56: In der Sperrzeit nach dem Alarmende startet ein Update (Phase {status.UpdatePhase}, Version {UpdateKette.InstallierteVersion()}).");
            await Task.Delay(TimeSpan.FromSeconds(5));
        }

        var text = (await Rendezvous.WaitForAsync("t54-konfig", GegenseiteTimeout)).Trim();
        await UpdateKette.WarteAufProfilTextAsync(text, UpdateKette.Verteilung, "B");
        await UpdateKette.WarteAufVersionAsync(ziel, UpdateKette.Verteilung, "B");
        Rendezvous.Signal("t54-b-aktuell", ziel);
    }

    /// <summary>C: T50. Aus bei der Freigabe, nach dem Einschalten holt C das Update und die geänderte Konfiguration nach.</summary>
    public static async Task AusBeiFreigabeAufCAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        UpdateKette.StelleDienstSicher("C");
        var vorher = UpdateKette.InstallierteVersion();
        var ziel = (await Rendezvous.WaitForAsync("t54-ziel", GegenseiteTimeout)).Trim();
        await Rendezvous.WaitForAsync("t54-a-aktuell", UpdateKette.EigenesUpdate + TimeSpan.FromMinutes(5));
        UpdateKette.SchalteAus();
        Rendezvous.Signal("t54-c-aus");

        await Rendezvous.WaitForAsync("t54-c-an", UpdateKette.Verteilung + TimeSpan.FromMinutes(5));
        Assert.Equal(vorher, UpdateKette.InstallierteVersion());
        await UpdateKette.SchalteEinAsync("c");
        await UpdateKette.WarteAufVersionAsync(ziel, UpdateKette.Verteilung, "C");
        var text = (await Rendezvous.WaitForAsync("t54-konfig", GegenseiteTimeout)).Trim();
        await UpdateKette.WarteAufProfilTextAsync(text, ZweiGeraete.KonfigSyncTimeout + TimeSpan.FromMinutes(3), "C");
        Rendezvous.Signal("t54-c-aktuell", ziel);
    }

    // ------------------------------------------------------------------ T52

    public static async Task BrueckeAufAAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        var bruecke = UpdateKette.LiesPaket("bruecke");
        var nach = UpdateKette.LiesPaket("nachbruecke");
        var mitC = E2EUmgebung.MitGeraet("c");
        UpdateKette.StelleDienstSicher("A");
        Assert.NotEqual(nach.Version, UpdateKette.InstallierteVersion());

        // Der Nachfolger verlangt die Brücke als Ausgangsversion; der Agent sagt, dass sie fehlt.
        var pruefung = await UpdateKette.PruefeDateienAsync(nach.Manifest, nach.Exe, "Nachfolger der Brücke");
        Assert.True(pruefung.Ok, $"Der Nachfolger besteht die Echtheitsprüfung nicht: {pruefung.Code} ({pruefung.Detail}).");
        Assert.Equal(bruecke.Version, pruefung.BridgeVersion);

        Rendezvous.Signal("t52-ziel", nach.Version);
        if (mitC)
        {
            await Rendezvous.WaitForAsync("t52-c-aus", GegenseiteTimeout);
        }

        await UpdateKette.LiesEinAsync(nach, bruecke);
        // A geht selbst über beide Stufen: zuerst die Brücke, nach dem Neustart des Agents von selbst der Nachfolger.
        await UpdateKette.GibDiesemPcFreiUndWarteAsync(nach, "A", UpdateKette.EigenesUpdate + UpdateKette.EigenesUpdate);
        Assert.Contains(bruecke.Version, UpdateKette.DienstAudit(400));
        await UpdateKette.FuehreAusAsync(UpdateAreaAction.ApproveAll, "Für alle PCs freigeben");
        Rendezvous.Signal("t52-freigegeben");

        var beideStufen = UpdateKette.Verteilung + UpdateKette.Verteilung;
        await Rendezvous.WaitForAsync("t52-b-aktuell", beideStufen);
        if (mitC)
        {
            Rendezvous.Signal("t52-c-an");
            await Rendezvous.WaitForAsync("t52-c-aktuell", beideStufen);
        }
    }

    public static async Task BrueckeAufBAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        UpdateKette.StelleDienstSicher("B");
        var ziel = (await Rendezvous.WaitForAsync("t52-ziel", GegenseiteTimeout + TimeSpan.FromMinutes(30))).Trim();
        await UpdateKette.WarteAufVersionAsync(ziel, UpdateKette.Verteilung + UpdateKette.Verteilung, "B");
        Rendezvous.Signal("t52-b-aktuell", ziel);
    }

    public static async Task BrueckeAufCAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        UpdateKette.StelleDienstSicher("C");
        var ziel = (await Rendezvous.WaitForAsync("t52-ziel", GegenseiteTimeout + TimeSpan.FromMinutes(30))).Trim();
        UpdateKette.SchalteAus();
        Rendezvous.Signal("t52-c-aus");
        await Rendezvous.WaitForAsync("t52-c-an", UpdateKette.EigenesUpdate + UpdateKette.Verteilung + UpdateKette.Verteilung);
        await UpdateKette.SchalteEinAsync("c");
        await UpdateKette.WarteAufVersionAsync(ziel, UpdateKette.Verteilung + UpdateKette.Verteilung, "C");
        Rendezvous.Signal("t52-c-aktuell", ziel);
    }

    // ------------------------------------------------------------------ T51

    /// <summary>A: C kommt als neuer PC (neue Geräte-ID) in eine Umgebung, die schon auf dem Nachfolger der Brücke ist.</summary>
    /// <summary>
    /// T51 braucht eine funktionierende Update-Verteilung von A. Ist T54 gescheitert (Rückweg auf A, Version als gescheitert vermerkt),
    /// holt sich C nie die aktuelle Version; statt 60 Minuten zu warten, endet T51 sofort mit Hinweis auf die Vorstufe.
    /// </summary>
    private static void PruefeVorstufe()
    {
        if (Rendezvous.Existiert("t54-abbruch"))
        {
            throw new InvalidOperationException("T51 abgebrochen: Die Vorstufe T54 ist gescheitert, die Update-Verteilung von A steht danach nicht mehr zur Verfügung.");
        }
    }

    public static async Task NeuerPcAufAAsync()
    {
        if (!UpdateKette.Moeglich || !E2EUmgebung.MitGeraet("c"))
        {
            return;
        }

        PruefeVorstufe();

        var c = Guid.Parse((await Rendezvous.WaitForAsync("t51-c-id", GegenseiteTimeout + TimeSpan.FromMinutes(15))).Trim());
        await UpdateKette.StelleZulassungSicherAsync([c]);
        Rendezvous.Signal("t51-zugelassen");
        await Rendezvous.WaitForAsync("t51-c-aktuell", UpdateKette.Verteilung + UpdateKette.Verteilung);
    }

    public static async Task NeuerPcAufCAsync()
    {
        if (!UpdateKette.Pruefbar())
        {
            return;
        }

        PruefeVorstufe();

        var ziel = (await Rendezvous.WaitForAsync("t52-ziel", GegenseiteTimeout + TimeSpan.FromMinutes(30))).Trim();
        await Rendezvous.WaitForAsync("t52-c-aktuell", UpdateKette.Verteilung + UpdateKette.Verteilung);
        await Erstinstallation.DeinstalliereUndInstalliereInteraktivAsync(HaelpMi.Core.Models.Role.User, "C");
        UpdateKette.StelleDienstSicher("C");
        Assert.NotEqual(ziel, UpdateKette.InstallierteVersion());
        var neueId = EigeneDeviceId().ToString();
        // Spätere Fälle (T37) lesen die Geräte-ID von C aus dieser Marke.
        Rendezvous.Signal("c-installiert", neueId);
        Rendezvous.Signal("t51-c-id", neueId);

        await Rendezvous.WaitForAsync("t51-zugelassen", GegenseiteTimeout);
        await Zulassung.WarteAufZulassungAsync();
        await UpdateKette.WarteAufVersionAsync(ziel, UpdateKette.Verteilung + UpdateKette.Verteilung, "C");
        Rendezvous.Signal("t51-c-aktuell", ziel);
    }
}
