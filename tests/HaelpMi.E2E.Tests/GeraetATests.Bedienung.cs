using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Tray-Symbol und Einstellungsfenster (docs/wissen/kundenaktionen-e2e.md, S3 bis S6, E4 bis E8).
public partial class GeraetATests
{
    /// <summary>Nach T6 bis T26: nur dieses Gerät, ohne Abstimmung mit B.</summary>
    [Fact, TestPriority(161), Trait("Bereich", "Bedienung")]
    public Task T33_TraySymbol_UndStartmenue() =>
        Artefakte.SichereAsync(nameof(T33_TraySymbol_UndStartmenue), () => Bedienwege.TrayUndStartmenueAsync(Role.Admin));

    [Fact, TestPriority(162), Trait("Bereich", "Bedienung")]
    public Task T34_Einstellungsfenster() =>
        Artefakte.SichereAsync(nameof(T34_Einstellungsfenster), () => Bedienwege.EinstellungenAsync(Role.Admin));

    /// <summary>Reiter „Updates“ im Dashboard (#324).</summary>
    [Fact, TestPriority(169), Trait("Bereich", "Bedienung")]
    public Task T47_Dashboard_UpdatesReiter() =>
        Artefakte.SichereAsync(nameof(T47_Dashboard_UpdatesReiter), Updatebereich.ReiterUndEinleseFensterAsync);
}
