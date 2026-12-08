using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Installer-Wege des Kunden (docs/wissen/kundenaktionen-e2e.md, I8, I9, I17 und I18).
public partial class GeraetATests
{
    /// <summary>Nach T24, vor T27: die Reparatur startet den Agent neu, nur noch A-eigene Tests folgen.</summary>
    [Fact, TestPriority(165), Trait("Bereich", "Installer")]
    public Task T29_Reparatur_UeberAssistent() =>
        Artefakte.SichereAsync(nameof(T29_Reparatur_UeberAssistent),
            () => Ausweise.ReparaturBehaeltSchluesselAsync(Role.Admin, "A"));

    /// <summary>Als letzter Test auf A, nach T27: A bekommt eine neue Geräte-ID und ist danach ein User-Gerät.</summary>
    [Fact, TestPriority(180), Trait("Bereich", "Installer")]
    public Task T38_Rollenwechsel_AdminSetupUeberUserSetup() =>
        Artefakte.SichereAsync(nameof(T38_Rollenwechsel_AdminSetupUeberUserSetup),
            () => Installerwege.RollenwechselAsync("A"));

    /// <summary>T41: Schlüssel und Ausweise nach der Erstinstallation.</summary>
    [Fact, TestPriority(14), Trait("Bereich", "Migration")]
    public Task T41_Ausweise_NachInstallationGueltig() =>
        Artefakte.SichereAsync(nameof(T41_Ausweise_NachInstallationGueltig), () =>
        {
            Ausweise.Pruefe(Role.Admin, ZweiGeraete.EigeneDeviceId(), "installer-A.log");
            return Task.CompletedTask;
        });
}
