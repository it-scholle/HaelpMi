using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Patterns;
using HaelpMi.Core.Konfiguration;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Die Erstbestätigung (#321) erscheint im Dashboard vor der ersten Signatur, wenn schon eine unsignierte Konfiguration besteht.
/// Der Lauf bestätigt sie genau einmal, in T47, so wie ein Admin: alle Listen aufklappen, dann „Diese Einstellungen übernehmen“.
/// </summary>
internal static class Erstbestaetigung
{
    private const string UebernehmenId = "ErstbestaetigungUebernehmenButton";
    private const string ListePrefix = "ErstbestaetigungListe_";

    /// <summary>Wartet auf das Fenster der Erstbestätigung, klappt alle Listen auf und übernimmt die Einstellungen.</summary>
    public static async Task BestaetigeAsync(HaelpMiApp app, TimeSpan timeout)
    {
        var fenster = app.WarteAuf(() => app.FindeFensterMitKind(KonfigProzess, UebernehmenId), "Fenster der Erstbestätigung", timeout);

        // Der Knopf wird erst bedienbar, wenn jede der fünf Listen aufgeklappt war; die Listen entstehen mit dem Fenster.
        await WarteBisAsync(() =>
        {
            foreach (var name in Enum.GetNames<ErstbestaetigungListe>())
            {
                // Gezielt je Liste suchen: AutomationId über FindAllDescendants zu lesen wirft bei Elementen ohne die Eigenschaft.
                var liste = fenster.FindFirstDescendant(cf => cf.ByAutomationId(ListePrefix + name));
                if (liste?.Patterns.ExpandCollapse.PatternOrDefault is { } muster && muster.ExpandCollapseState.Value != ExpandCollapseState.Expanded)
                {
                    muster.Expand();
                }
            }

            return Element(fenster, UebernehmenId).IsEnabled;
        }, TimeSpan.FromSeconds(30), "„Diese Einstellungen übernehmen“ bleibt trotz aufgeklappter Listen gesperrt.");

        Element(fenster, UebernehmenId).AsButton().Invoke();
        await WarteBisAsync(() => app.FindeFensterMitKind(KonfigProzess, UebernehmenId) is null, TimeSpan.FromSeconds(30),
            "Das Fenster der Erstbestätigung schließt sich nach „Diese Einstellungen übernehmen“ nicht.");
    }
}
