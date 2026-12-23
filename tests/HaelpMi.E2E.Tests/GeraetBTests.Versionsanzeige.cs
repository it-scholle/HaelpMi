using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetBTests
{
    /// <summary>Regression #477. Gegenstück: GeraetATests.T65_Versionsanzeige_NachAgentNeustart.</summary>
    [Fact, TestPriority(96), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Update")]
    public Task T65_Versionsanzeige_NachAgentNeustart() =>
        Artefakte.SichereAsync(nameof(T65_Versionsanzeige_NachAgentNeustart), Versionsanzeige.AufUserAsync, Versionsanzeige.Prefix);
}
