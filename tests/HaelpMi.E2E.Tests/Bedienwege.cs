using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Tray-Symbol, Startmenü und Einstellungsfenster über die Oberfläche (Inventar S2 bis S6, E4 bis E8,
/// docs/wissen/kundenaktionen-e2e.md). Ändert nur Werte, die am Ende wiederhergestellt werden.
/// </summary>
internal static class Bedienwege
{
    private const string EintragKonfigurieren = "HälpMi konfigurieren";
    private const string EintragDashboard = "Dashboard öffnen";
    private const string EintragUeber = "Über HälpMi";
    private const string TitelUeber = "Über HälpMi";

    private static readonly TimeSpan FensterTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// T33: Doppelklick auf das Tray-Symbol und jeder Eintrag des Kontextmenüs. „Dashboard öffnen“ gibt es nur auf einem
    /// Admin-Gerät. Auf einem User-Gerät zusätzlich der Startmenü-Eintrag „HälpMi Konfiguration“.
    /// </summary>
    public static async Task TrayUndStartmenueAsync(Role rolle)
    {
        await WarteAufAgentAsync(TimeSpan.FromSeconds(30));
        BeendeKonfiguration();
        using var app = new HaelpMiApp();

        Tray.Doppelklick(app.Automation);
        ErwarteFenster(app, TitelEinstellungen, "Doppelklick auf das Tray-Symbol");
        BeendeKonfiguration();

        var eintraege = await Tray.KontextmenueAsync(app.Automation, EintragKonfigurieren);
        ErwarteFenster(app, TitelEinstellungen, $"Tray-Menü „{EintragKonfigurieren}“");
        BeendeKonfiguration();

        if (rolle == Role.Admin)
        {
            Assert.Contains(EintragDashboard, eintraege);
            await Tray.KontextmenueAsync(app.Automation, EintragDashboard);
            ErwarteFenster(app, TitelDashboard, $"Tray-Menü „{EintragDashboard}“");
            BeendeKonfiguration();
        }
        else
        {
            Assert.True(!eintraege.Contains(EintragDashboard),
                $"Tray-Menü eines User-Geräts enthält „{EintragDashboard}“ (nur Admin): {string.Join(", ", eintraege)}");
        }

        await Tray.KontextmenueAsync(app.Automation, EintragUeber);
        var ueber = app.WarteAuf(() => app.FindeFenster(AgentProzess, TitelUeber, null), $"Fenster „{TitelUeber}“", FensterTimeout);
        Bildschirmfotos.Fenster(ueber, $"t33-ueber-haelpmi-{rolle.ToString().ToLowerInvariant()}");
        var version = Altstand.AgentVersion();
        var text = Element(ueber, "VersionText").Name;
        Assert.True(version is null || text.Contains($"{version.Major}.{version.Minor}.{version.Build}", StringComparison.Ordinal),
            $"„{TitelUeber}“ zeigt „{text}“, installiert ist Agent v{version}.");
        Element(ueber, "CloseButton").AsButton().Invoke();
        await WarteBisAsync(() => app.FindeFenster(AgentProzess, TitelUeber, null) is null, TimeSpan.FromSeconds(10),
            $"„{TitelUeber}“ schließt nach „Schließen“ nicht.");

        if (rolle == Role.User)
        {
            app.OeffneUeberVerknuepfung(Role.User, FensterTimeout);
            BeendeKonfiguration();
        }
    }

    /// <summary>
    /// T34: Einstellungsfenster. Raum-Feld anklicken zeigt den Hinweis, „Verstanden“ schließt ihn; ein geänderter Raum wird
    /// beim Verlassen gespeichert, ein geleertes Feld nicht. Eingangston wählen, „Erneut suchen“, auf einem Admin-Gerät der
    /// Knopf „Admin-Dashboard öffnen“. Raum und Ton werden am Ende über dieselbe Oberfläche zurückgesetzt.
    /// </summary>
    public static async Task EinstellungenAsync(Role rolle)
    {
        var vorher = JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath)
            ?? throw new InvalidOperationException("settings.json fehlt - T34 braucht die Installation aus T1.");
        BeendeKonfiguration();
        using var app = new HaelpMiApp();
        var fenster = app.OeffneEinstellungen(FensterTimeout);

        try
        {
            // Hinweis „nur Admin“ beim ersten Klick in ein Raum-Feld (einmal je Fenster).
            fenster.SetForeground();
            Element(fenster, "RoomNameBox").Click();
            AutomationElement? verstanden = null;
            await WarteBisAsync(() => (verstanden = app.FindeElement(KonfigProzess, "UnderstoodButton")) is not null, TimeSpan.FromSeconds(10),
                "Klick in das Raum-Feld zeigt keinen Hinweis „Bitte nur durch den Administrator bearbeiten lassen“.");
            verstanden!.AsButton().Invoke();
            await WarteBisAsync(() => app.FindeElement(KonfigProzess, "UnderstoodButton") is null, TimeSpan.FromSeconds(10),
                "Hinweis schließt nach „Verstanden“ nicht.");

            var neuerRaum = vorher.RoomName + " T34";
            await SetzeRaumfeldAsync(fenster, "RoomNameBox", neuerRaum);
            await WarteBisAsync(() => Einstellungen()?.RoomName == neuerRaum, TimeSpan.FromSeconds(15),
                () => $"Geänderter Raum wurde nicht gespeichert (Status: „{SichtbarerText(fenster, "SaveGeneralStatusText")}“).");
            Assert.True(SichtbarerText(fenster, "SaveGeneralStatusText").StartsWith("Gespeichert", StringComparison.Ordinal),
                $"Keine Rückmeldung nach dem Speichern des Raums: „{SichtbarerText(fenster, "SaveGeneralStatusText")}“.");

            await SetzeRaumfeldAsync(fenster, "RoomNameBox", string.Empty);
            await Task.Delay(TimeSpan.FromSeconds(2));
            Assert.True(Einstellungen()?.RoomName == neuerRaum, "Ein geleertes Raum-Feld wurde gespeichert (Pflichtfeld, FR-37).");

            await SetzeRaumfeldAsync(fenster, "RoomNameBox", vorher.RoomName);
            await WarteBisAsync(() => Einstellungen()?.RoomName == vorher.RoomName, TimeSpan.FromSeconds(15),
                "Der ursprüngliche Raum ließ sich über das Einstellungsfenster nicht wiederherstellen.");

            await WaehleTonAsync(fenster, IncomingSoundCatalog.Options.First(o => o.Id != IncomingSoundCatalog.Resolve(vorher.IncomingSoundId).Id));
            await WaehleTonAsync(fenster, IncomingSoundCatalog.Resolve(vorher.IncomingSoundId));

            var suchen = Element(fenster, "SearchAgainButton").AsButton();
            suchen.Invoke();
            await WarteBisAsync(() => suchen.IsEnabled, TimeSpan.FromSeconds(15), "„Erneut suchen“ wird nicht wieder bedienbar.");
            Assert.True(app.FindeDialogUeberall(KonfigProzess) is null, "„Erneut suchen“ zeigt eine Fehlermeldung.");

            var dashboardKnopf = fenster.FindFirstDescendant(cf => cf.ByAutomationId("OpenAdminDashboardButton"));
            var sichtbar = dashboardKnopf is not null && !dashboardKnopf.IsOffscreen;
            Assert.True(sichtbar == (rolle == Role.Admin),
                $"Knopf „Admin-Dashboard öffnen“ ist {(sichtbar ? "sichtbar" : "nicht sichtbar")} auf einem {rolle}-Gerät.");
            if (sichtbar)
            {
                dashboardKnopf!.AsButton().Invoke();
                ErwarteFenster(app, TitelDashboard, "Knopf „Admin-Dashboard öffnen“");
            }
        }
        finally
        {
            BeendeKonfiguration();
        }
    }

    /// <summary>
    /// T38: Das Einstellungsfenster nennt die Rolle und zeigt den Dashboard-Knopf nur auf einem Admin-Gerät. Dort öffnet
    /// „HälpMi Dashboard“ das Dashboard auch, während das Einstellungsfenster schon offen ist, ebenso der Knopf. Auf einem
    /// User-Gerät führt --open-dashboard nur zu den Einstellungen.
    /// </summary>
    public static async Task RolleInEinstellungenAsync(Role rolle)
    {
        BeendeKonfiguration();
        using var app = new HaelpMiApp();
        try
        {
            var fenster = app.OeffneEinstellungen(FensterTimeout);
            await WarteBisAsync(() => SichtbarerText(fenster, "RoleText") == rolle.ToString(), TimeSpan.FromSeconds(10),
                () => $"Einstellungen nennen die Rolle „{SichtbarerText(fenster, "RoleText")}“ statt „{rolle}“.");
            var knopf = fenster.FindFirstDescendant(cf => cf.ByAutomationId("OpenAdminDashboardButton"));
            var sichtbar = knopf is not null && !knopf.IsOffscreen;
            Assert.True(sichtbar == (rolle == Role.Admin),
                $"Knopf „Admin-Dashboard öffnen“ ist {(sichtbar ? "sichtbar" : "nicht sichtbar")} auf einem {rolle}-Gerät.");
            if (rolle == Role.Admin)
            {
                app.OeffneUeberVerknuepfung(Role.Admin, FensterTimeout);
                BeendeKonfiguration();

                fenster = app.OeffneEinstellungen(FensterTimeout);
                Element(fenster, "OpenAdminDashboardButton").AsButton().Invoke();
                ErwarteFenster(app, TitelDashboard, "Knopf „Admin-Dashboard öffnen“");
                return;
            }

            await ErwarteKeinDashboardAsync(app, "bei offenem Einstellungsfenster");
            BeendeKonfiguration();
            await ErwarteKeinDashboardAsync(app, "ohne offenes Fenster");
        }
        finally
        {
            BeendeKonfiguration();
        }
    }

    private static async Task ErwarteKeinDashboardAsync(HaelpMiApp app, string fall)
    {
        Process.Start(new ProcessStartInfo(KonfigExe, "--open-dashboard") { UseShellExecute = true })?.Dispose();
        ErwarteFenster(app, TitelEinstellungen, $"--open-dashboard auf einem User-Gerät ({fall})");
        await WarteKeinFensterAsync(() => app.FindeFenster(KonfigProzess, TitelDashboard, null), TimeSpan.FromSeconds(5),
            $"--open-dashboard öffnet auf einem User-Gerät das Dashboard ({fall}).");
    }

    private static async Task SetzeRaumfeldAsync(Window fenster, string feldId, string text)
    {
        fenster.SetForeground();
        Element(fenster, feldId).Focus();
        await Task.Delay(200);
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        if (text.Length == 0)
        {
            Keyboard.Type(VirtualKeyShort.DELETE);
        }
        else
        {
            Keyboard.Type(text);
        }

        // Tab verlässt das Feld; erst LostFocus speichert.
        Keyboard.Type(VirtualKeyShort.TAB);
        await Task.Delay(300);
    }

    private static async Task WaehleTonAsync(Window fenster, IncomingSoundCatalog.Option ton)
    {
        var combo = Element(fenster, "IncomingSoundCombo").AsComboBox();
        combo.Expand();
        await Task.Delay(300);
        try
        {
            var eintrag = combo.Items.FirstOrDefault(i => (i.Name ?? string.Empty).Contains(ton.DisplayName, StringComparison.Ordinal)
                    || i.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Any(t => t.Name == ton.DisplayName))
                ?? throw new InvalidOperationException($"Ton „{ton.DisplayName}“ nicht in der Auswahl.");
            eintrag.Select();
        }
        finally
        {
            combo.Collapse();
        }

        await WarteBisAsync(() => Einstellungen()?.IncomingSoundId == ton.Id, TimeSpan.FromSeconds(15),
            $"Gewählter Eingangston „{ton.DisplayName}“ wurde nicht gespeichert.");
    }

    /// <summary>Null, solange settings.json gerade geschrieben wird oder fehlt.</summary>
    private static OwnSettings? Einstellungen()
    {
        try
        {
            return JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void ErwarteFenster(HaelpMiApp app, string titel, string ausloeser)
    {
        try
        {
            app.WarteAufFenster(KonfigProzess, titel, null, FensterTimeout);
        }
        catch (TimeoutException)
        {
            Assert.Fail($"{ausloeser} öffnet „{titel}“ nicht binnen {FensterTimeout.TotalSeconds:0} s.");
        }
    }
}
