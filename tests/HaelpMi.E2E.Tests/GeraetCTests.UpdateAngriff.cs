using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetCTests
{
    /// <summary>Gegenstück: GeraetATests.T63_Angriff_DienstDirekt. Die Pipe des Dienstes auf A ist über das Netz nicht erreichbar.</summary>
    [Fact, TestPriority(193), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T63_Angriff_DienstUeberNetz() =>
        Artefakte.SichereAsync(nameof(T63_Angriff_DienstUeberNetz), () => UpdateAngriff.DienstUeberNetzAsync("C"), "t63");
}
