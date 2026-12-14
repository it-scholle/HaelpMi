using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetBTests
{
    /// <summary>Gegenstück: GeraetATests.T49_AutoUpdate_NurAWirdBedient. Kein Handgriff, nur Warten und Prüfen.</summary>
    [Fact, TestPriority(190), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T49_AutoUpdate_KeinHandgriff() =>
        Artefakte.SichereAsync(nameof(T49_AutoUpdate_KeinHandgriff), async () =>
        {
            if (!UpdateKette.Pruefbar())
            {
                return;
            }

            await UpdateKette.WarteAufAutomatischesUpdateAsync("b", UpdateKette.MarkeZiel);
        }, UpdateKette.Praefix);
}
