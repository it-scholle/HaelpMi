using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

/// <summary>Kundenweg zum Bereich „Updates“ im Dashboard (Inventar D17, docs/wissen/kundenaktionen-e2e.md).</summary>
internal static class Updatebereich
{
    private static readonly TimeSpan Frist = TimeSpan.FromSeconds(15);

    /// <summary>
    /// T48: Der Reiter „Updates“ öffnet sich, zeigt Aufgabe und PC-Liste; „Sicherheitsliste einlesen“ öffnet das Einlese-Fenster, Esc schließt es.
    /// </summary>
    public static async Task ReiterUndEinleseFensterAsync()
    {
        using var app = new HaelpMiApp();
        await app.SchliesseSenderBannerAsync();
        var seite = DashboardSeite.Oeffne(app);

        seite.WaehleTab("Updates");
        await WarteBisAsync(() => !string.IsNullOrWhiteSpace(seite.Element("TaskTitleText").Name), Frist, "Der Reiter „Updates“ zeigt keine Aufgabe.");
        await WarteBisAsync(() => !string.IsNullOrWhiteSpace(seite.Element("PcsTitleText").Name), Frist, "Der Reiter „Updates“ zeigt keine PC-Liste.");

        // Der Knopf ist bis zur ersten Antwort des Agents ausgeblendet (Platzhalter „Wird geladen …“ trägt schon einen Titel).
        FlaUI.Core.AutomationElements.AutomationElement? knopf = null;
        await WarteBisAsync(() => (knopf = seite.Fenster.FindFirstDescendant(c => c.ByAutomationId("TrustListButton"))) is not null, TimeSpan.FromSeconds(45),
            "Der Reiter „Updates“ zeigt „Sicherheitsliste einlesen“ nicht, der Zustand wurde nicht geladen.");
        knopf!.AsButton().Invoke();
        await WarteBisAsync(() => app.FindeElement(KonfigProzess, "TitleText") is not null, Frist, "„Sicherheitsliste einlesen“ öffnet kein Fenster.");
        Keyboard.Press(VirtualKeyShort.ESCAPE);
        await WarteBisAsync(() => app.FindeElement(KonfigProzess, "TitleText") is null, Frist, "Esc schließt das Einlese-Fenster nicht.");
        BeendeKonfiguration();
    }
}
