using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Installer-Wege des Kunden (docs/wissen/kundenaktionen-e2e.md, I5 und I11 bis I13).
public partial class GeraetBTests
{
    /// <summary>Vor T1 auf dem frischen Gerät: die abgelehnte Installation darf keine Spuren hinterlassen.</summary>
    [Fact, TestPriority(5), Trait("Bereich", "Installer")]
    public Task T28_StilleErstinstallation_WirdAbgelehnt() =>
        Artefakte.SichereAsync(nameof(T28_StilleErstinstallation_WirdAbgelehnt),
            () => Installerwege.StilleErstinstallationWirdAbgelehntAsync("B"));

    /// <summary>Als letzter Test auf B: Deinstallation und Neuinstallation geben B eine neue Geräte-ID.</summary>
    [Fact, TestPriority(175), Trait("Bereich", "Installer")]
    public Task T32_Deinstallation_UeberStartmenue() =>
        Artefakte.SichereAsync(nameof(T32_Deinstallation_UeberStartmenue),
            () => Installerwege.DeinstallationUeberStartmenueAsync(Role.User, "B"));
}
