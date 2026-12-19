using FlaUI.Core.AutomationElements;
using HaelpMi.Core.Storage;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// T47: Der Kundenweg des Vertrauensmodells (#321), einmal je Lauf. Der Admin (A) bestätigt im Dashboard die vorhandenen Einstellungen
/// und lässt B (und C) mit „Alle angezeigten verifizieren“ zu; B und C übernehmen die signierte Konfiguration per Config-Sync. Ab hier gilt in diesem
/// Lauf nur noch die signierte Konfiguration, die Zulassung bleibt bis zum Ende bestehen.
/// </summary>
internal static class Zulassung
{
    public const string Praefix = "t47";

    public const string MarkeFertig = "t47-a-zugelassen";

    /// <summary>Teil der Lösung für Läufe ohne C: A prüft die Marke von C, ohne zu warten (C setzt sie in T1, lange vor T47).</summary>
    private const string MarkeCInstalliert = "c-installiert";

    private static readonly TimeSpan FensterTimeout = TimeSpan.FromSeconds(90);

    /// <summary>Erstbestätigung und „Alle angezeigten verifizieren“ im Dashboard von A.</summary>
    public static async Task ZulasseUeberDashboardAsync()
    {
        var erwartet = new List<Guid> { await DeviceIdDerGegenseiteAsync("b") };
        if (Rendezvous.Existiert(MarkeCInstalliert))
        {
            erwartet.Add(await DeviceIdDerGegenseiteAsync("c"));
        }

        await ZulasseUeberDashboardAsync(erwartet, mitErstbestaetigung: true);
    }

    /// <summary>Wie oben für ausdrücklich genannte PCs, etwa nach einer Neuinstallation mit neuer Geräte-ID (T49). Die Erstbestätigung gab es schon in T47.</summary>
    public static async Task ZulasseUeberDashboardAsync(IReadOnlyList<Guid> erwartet, bool mitErstbestaetigung = false)
    {
        foreach (var id in erwartet)
        {
            await WarteAufGeraetAsync(id, DiscoveryTimeout);
        }

        using var app = new HaelpMiApp();
        await app.SchliesseSenderBannerAsync();
        var seite = DashboardSeite.Oeffne(app);
        seite.WaehleTabPerId("DevicesTabItem");

        // Der Knopf erscheint, sobald das Dashboard die neuen PCs als „noch nicht zugelassen“ erkannt hat.
        await WarteBisAsync(() => seite.Fenster.FindFirstDescendant(cf => cf.ByAutomationId("SammelzulassungButton")) is { IsEnabled: true },
            TimeSpan.FromSeconds(60), $"Der Knopf „Alle angezeigten verifizieren“ erscheint im Geräte-Reiter nicht ({erwartet.Count} PC(s) erwartet).");
        seite.Element("SammelzulassungButton").AsButton().Invoke();

        // Nach Neuinstallationen (T27, T42) bleiben die alten Geräte-IDs von A und B als „noch nicht zugelassen“ im Verzeichnis (die ID
        // ist der Schlüssel, das Produkt löscht nichts selbst). Sie antworten nie; das Dashboard meldet das in einem Hinweis, den der
        // Admin mit OK wegklickt, bevor sich das Fenster zum Sammel-Verifizieren für die erreichbaren PCs öffnet.
        var sammel = app.WarteAuf(() =>
        {
            if (app.FindeFensterMitKind(KonfigProzess, "SammelzulassungZulassenButton") is { } fenster)
            {
                return fenster;
            }

            if (app.FindeDialogUeberall(KonfigProzess) is { } hinweis && hinweis.Name == "Ein PC antwortet nicht")
            {
                HaelpMiApp.BestaetigeDialog(hinweis);
            }

            return null;
        }, "Fenster zum Sammel-Verifizieren", FensterTimeout);
        await WarteBisAsync(() => Element(sammel, "SammelzulassungZulassenButton").IsEnabled, TimeSpan.FromSeconds(20),
            "Der Knopf zum Verifizieren bleibt gesperrt, obwohl die Liste im Fenster zum Sammel-Verifizieren ganz zu sehen ist.");
        Element(sammel, "SammelzulassungZulassenButton").AsButton().Invoke();

        // Das Zulassen verlangt zuerst die Erstbestätigung der vorhandenen Einstellungen.
        if (mitErstbestaetigung)
        {
            await Erstbestaetigung.BestaetigeAsync(app, FensterTimeout);
        }

        await WarteBisAsync(() => app.FindeFensterMitKind(KonfigProzess, "SammelzulassungZulassenButton") is null, TimeSpan.FromSeconds(60),
            "Das Fenster zum Sammel-Verifizieren schließt sich nicht.");
        await WarteBisAsync(() => erwartet.All(id => LiesConfig()?.DeviceDirectory.ContainsKey(id) == true), TimeSpan.FromSeconds(30),
            () => $"Nicht alle PCs stehen nach „Alle angezeigten verifizieren“ im Geräteverzeichnis (erwartet: {erwartet.Count}, vorhanden: {LiesConfig()?.DeviceDirectory.Count}).");
        BeendeKonfiguration();
        Assert.True(SharedConfigStore.HatSignierte, "shared-config.signiert fehlt nach der Zulassung.");
    }

    /// <summary>B und C: warten, bis die Zulassung von A als signierte Konfiguration angekommen ist.</summary>
    public static async Task WarteAufZulassungAsync()
    {
        await Rendezvous.WaitForAsync(MarkeFertig, TimeSpan.FromMinutes(10));
        var ich = EigeneDeviceId();
        await WarteBisAsync(() => LiesConfig()?.DeviceDirectory.ContainsKey(ich) == true, KonfigSyncTimeout,
            () => $"Die signierte Konfiguration mit der Zulassung dieses PCs ist nach {KonfigSyncTimeout} nicht angekommen " +
                  $"(übernommene Version laut settings.json: {LiesEinstellungen()?.AppliedConfigVersion}, siehe netzwerk.txt).");
    }
}
