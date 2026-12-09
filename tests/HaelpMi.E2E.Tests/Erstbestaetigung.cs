using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Patterns;
using HaelpMi.Core.Konfiguration;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Die Erstbestätigung (#321) erscheint im Dashboard vor der ersten signierten Änderung, wenn schon eine unsignierte Konfiguration
/// besteht. Die Dashboard-Tests wollen Einstellungen ändern und bestätigen sie wie ein Admin: alle Listen aufklappen, dann „übernehmen“.
/// Aufruf aus der Warteschleife der Tests, damit jede Aktion die Rückfrage übersteht, egal wo sie zuerst auftritt.
/// </summary>
internal static class Erstbestaetigung
{
    private const string UebernehmenId = "ErstbestaetigungUebernehmenButton";
    private const string ListePrefix = "ErstbestaetigungListe_";
    private static readonly TimeSpan Mindestabstand = TimeSpan.FromSeconds(1);
    private static DateTime _letzte = DateTime.MinValue;
    private static HaelpMiApp? _app;

    /// <summary>Wie oft die Rückfrage bestätigt wurde (Nachweis in T45).</summary>
    public static int Bestaetigt { get; private set; }

    private static int _gestartet;

    /// <summary>
    /// Startet einmal einen Hintergrund-Thread, der die Rückfrage laufend bestätigt. Die Rückfrage erscheint in jedem neu gestarteten
    /// Dashboard-Prozess und erst bei der ersten Aktion; ein Test, der nach dem Klick nicht wartet (etwa auf devices.json), würde sie
    /// sonst nie bestätigen, und die Änderung bliebe unsigniert und unverteilt.
    /// </summary>
    public static void StarteHintergrundBestaetigung()
    {
        if (Interlocked.Exchange(ref _gestartet, 1) == 1)
        {
            return;
        }

        new Thread(() =>
        {
            while (true)
            {
                try
                {
                    BestaetigeFallsOffen();
                }
                catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or TimeoutException)
                {
                    // Fenster verschwindet gerade oder UIA antwortet nicht; der nächste Durchlauf versucht es erneut.
                }

                Thread.Sleep(Mindestabstand);
            }
        })
        { IsBackground = true, Name = "Erstbestaetigung" }.Start();
    }

    private static void BestaetigeFallsOffen()
    {
        if (DateTime.UtcNow - _letzte < Mindestabstand || !Prozess.LaeuftInEigenerSitzung(KonfigProzess))
        {
            return;
        }

        _letzte = DateTime.UtcNow;
        _app ??= new HaelpMiApp();
        if (_app.FindeFensterMitKind(KonfigProzess, UebernehmenId) is not { } fenster)
        {
            return;
        }

        // Gezielt je Liste suchen: AutomationId über FindAllDescendants zu lesen wirft bei Elementen ohne die Eigenschaft.
        foreach (var name in Enum.GetNames<ErstbestaetigungListe>())
        {
            var liste = fenster.FindFirstDescendant(cf => cf.ByAutomationId(ListePrefix + name));
            if (liste?.Patterns.ExpandCollapse.PatternOrDefault is { } muster && muster.ExpandCollapseState.Value != ExpandCollapseState.Expanded)
            {
                muster.Expand();
            }
        }

        var uebernehmen = HaelpMiApp.Element(fenster, UebernehmenId);
        // Der Knopf wird erst nach dem Aufklappen aller fünf Listen bedienbar; beim nächsten Aufruf noch einmal versuchen.
        if (uebernehmen.IsEnabled)
        {
            uebernehmen.AsButton().Invoke();
            Bestaetigt++;
        }
    }
}
