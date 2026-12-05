using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// Tray-Symbol und Einstellungsfenster (docs/wissen/kundenaktionen-e2e.md, S2 bis S6, E4 bis E8).
public partial class GeraetBTests
{
    /// <summary>Nach T6 bis T26: nur dieses Gerät. T34 wartet, bis A mit T35 und T36 fertig ist (die lesen Raum und Geräte-ID von B).</summary>
    [Fact, TestPriority(161), Trait("Bereich", "Bedienung")]
    public Task T33_TraySymbol_UndStartmenue() =>
        Artefakte.SichereAsync(nameof(T33_TraySymbol_UndStartmenue), () => Bedienwege.TrayUndStartmenueAsync(Role.User));

    [Fact, TestPriority(162), Trait("Bereich", "Bedienung")]
    public Task T34_Einstellungsfenster() =>
        Artefakte.SichereAsync(nameof(T34_Einstellungsfenster), async () =>
        {
            if (E2EUmgebung.MitGeraet("a"))
            {
                await Rendezvous.WaitForAsync(Dashboardwege.MarkeAFertig, TimeSpan.FromMinutes(30));
            }

            await Bedienwege.EinstellungenAsync(Role.User);
        });
}
