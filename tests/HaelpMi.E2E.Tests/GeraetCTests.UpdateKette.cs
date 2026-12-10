using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetCTests
{
    /// <summary>Gegenstück: GeraetATests.T49_AutoUpdate_NurAWirdBedient. Kein Handgriff, nur Warten und Prüfen.</summary>
    [Fact, TestPriority(190), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T49_AutoUpdate_KeinHandgriff() =>
        Artefakte.SichereAsync(nameof(T49_AutoUpdate_KeinHandgriff), async () =>
        {
            if (!UpdateKette.Moeglich)
            {
                return;
            }

            await UpdateKette.WarteAufAutomatischesUpdateAsync("c", UpdateKette.MarkeZiel);
        }, UpdateKette.Praefix);
}
