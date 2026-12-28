using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>Alter Stand eines PCs in der Liste „Updates“. Gegenstück: GeraetBTests.T65_Versionsanzeige_NachAgentNeustart.</summary>
    [Fact, TestPriority(96), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Update")]
    public Task T65_Versionsanzeige_NachAgentNeustart() =>
        Artefakte.SichereAsync(nameof(T65_Versionsanzeige_NachAgentNeustart), Versionsanzeige.AufAdminAsync, Versionsanzeige.Prefix);
}
