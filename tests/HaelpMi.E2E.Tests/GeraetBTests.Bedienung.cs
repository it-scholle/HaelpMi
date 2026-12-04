using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Tray-Symbol und Einstellungsfenster (docs/wissen/kundenaktionen-e2e.md, S2 bis S6, E4 bis E8).
public partial class GeraetBTests
{
    /// <summary>Nach allen Zwei-Geräte-Tests: nur dieses Gerät, keine Abstimmung mit B.</summary>
    [Fact, TestPriority(161), Trait("Bereich", "Bedienung")]
    public Task T33_TraySymbol_UndStartmenue() =>
        Artefakte.SichereAsync(nameof(T33_TraySymbol_UndStartmenue), () => Bedienwege.TrayUndStartmenueAsync(Role.User));

    [Fact, TestPriority(162), Trait("Bereich", "Bedienung")]
    public Task T34_Einstellungsfenster() =>
        Artefakte.SichereAsync(nameof(T34_Einstellungsfenster), () => Bedienwege.EinstellungenAsync(Role.User));
}
