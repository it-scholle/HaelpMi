using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Installer-Wege des Kunden (docs/wissen/kundenaktionen-e2e.md, I10).
public partial class GeraetATests
{
    /// <summary>Nach T29, vor T27: braucht die Installation aus T1 und einen laufenden Agent.</summary>
    [Fact, TestPriority(168), Trait("Bereich", "Installer")]
    public Task T40_Downgrade_WirdAbgelehnt() =>
        Artefakte.SichereAsync(nameof(T40_Downgrade_WirdAbgelehnt),
            () => Installerwege.DowngradeAbgelehntAsync("A"));
}
