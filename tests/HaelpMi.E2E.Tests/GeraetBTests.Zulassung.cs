using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetBTests
{
    /// <summary>Gegenstück: GeraetATests.T47_Zulassung_ErstbestaetigungUndAlleZulassen.</summary>
    [Fact, TestPriority(54), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Vertrauen")]
    public Task T47_Zulassung_KonfigurationKommtAn() =>
        Artefakte.SichereAsync(nameof(T47_Zulassung_KonfigurationKommtAn), Zulassung.WarteAufZulassungAsync, Zulassung.Praefix);
}
