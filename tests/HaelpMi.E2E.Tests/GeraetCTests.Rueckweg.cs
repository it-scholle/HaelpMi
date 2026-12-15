using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetCTests
{
    /// <summary>Gegenstück: GeraetATests.T53_Rueckweg_DefektesPaket. Bleibt unverändert.</summary>
    [Fact, TestPriority(194), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T53_Rueckweg_BleibtUnveraendert() =>
        Artefakte.SichereAsync(nameof(T53_Rueckweg_BleibtUnveraendert), () => UpdateRueckweg.BleibtUnveraendertAsync("t53", "C"), "t53");

    /// <summary>Gegenstück: GeraetATests.T62_Angriff_JunctionImDatenordner. Bleibt unverändert.</summary>
    [Fact, TestPriority(195), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T62_Angriff_BleibtUnveraendert() =>
        Artefakte.SichereAsync(nameof(T62_Angriff_BleibtUnveraendert), () => UpdateRueckweg.BleibtUnveraendertAsync("t62", "C"), "t62");
}
