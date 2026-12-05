using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Installer-Wege des Kunden (docs/wissen/kundenaktionen-e2e.md, I8 und I9).
public partial class GeraetATests
{
    /// <summary>Nach T24, vor T27: die Reparatur startet den Agent neu, nur noch A-eigene Tests folgen.</summary>
    [Fact, TestPriority(165), Trait("Bereich", "Installer")]
    public Task T29_Reparatur_UeberAssistent() =>
        Artefakte.SichereAsync(nameof(T29_Reparatur_UeberAssistent),
            () => Installerwege.ReparaturUeberAssistentAsync(Role.Admin, "A"));
}
