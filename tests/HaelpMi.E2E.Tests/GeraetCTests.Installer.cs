using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Update vom Kundenstand (docs/wissen/kundenaktionen-e2e.md, I7 und I10). Auf C ist T1 deshalb das Update.
public partial class GeraetCTests
{
    [Fact, TestPriority(5), Trait("Bereich", "Basis")]
    public Task T30_Kundenstand_InstalliertUeberAssistent() =>
        Artefakte.SichereAsync(nameof(T30_Kundenstand_InstalliertUeberAssistent),
            () => Installerwege.InstalliereKundenstandAsync("C"));

    /// <summary>Direkt nach T1/T25: prüft das Update-Ergebnis und versucht den Downgrade auf den Kundenstand.</summary>
    [Fact, TestPriority(13), Trait("Bereich", "Basis")]
    public Task T31_Update_UndDowngradeAbgelehnt() =>
        Artefakte.SichereAsync(nameof(T31_Update_UndDowngradeAbgelehnt),
            () => Installerwege.PruefeUpdateUndDowngradeAsync("C"));

    /// <summary>Letzter Test auf C: A markiert C als deinstalliert, C deinstalliert sich über den Hinweis.</summary>
    [Fact, TestPriority(200), Trait("Teil", DreiGeraete.Teil), Trait("Bereich", "Bedienung")]
    public Task T37_Hinweis_JetztDeinstallieren() =>
        Artefakte.SichereAsync(nameof(T37_Hinweis_JetztDeinstallieren),
            () => Dashboardwege.GeraetEntferntAufCAsync(ZweiGeraete.EigeneDeviceId()), "t37");
}
