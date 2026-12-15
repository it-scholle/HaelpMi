using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetCTests
{
    /// <summary>Gegenstück: GeraetATests.T49_AutoUpdate_NurAWirdBedient. Kein Handgriff außer dem Hinweis „Jetzt aktualisieren“ wie beim Nutzer, dann Warten und Prüfen.</summary>
    [Fact, TestPriority(190), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T49_AutoUpdate_KeinHandgriff() =>
        Artefakte.SichereAsync(nameof(T49_AutoUpdate_KeinHandgriff), async () =>
        {
            if (!UpdateKette.Pruefbar())
            {
                return;
            }

            // C bleibt bis hierher still (Agent seit T19 beendet): ein früher gestarteter Agent gäbe A und B in T9 bis T42 seine Lizenz weiter.
            await Rendezvous.WaitForAsync(UpdateKette.MarkeABeginnt, TimeSpan.FromMinutes(90));
            await UpdateKette.WarteAufAutomatischesUpdateAsync("c", UpdateKette.MarkeZiel);
        }, UpdateKette.Praefix);
}
