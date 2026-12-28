using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

// Dashboard-Aktionen, die T6 bis T9 nicht berühren (docs/wissen/kundenaktionen-e2e.md, D3 bis D16, L2, L3).
public partial class GeraetATests
{
    [Fact, TestPriority(163), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Bedienung")]
    public Task T35_Dashboard_ProfileUndGruppen() =>
        Artefakte.SichereAsync(nameof(T35_Dashboard_ProfileUndGruppen), async () =>
        {
            var b = await DeviceIdDerGegenseiteAsync("b");
            var raumB = (await WarteAufGeraetAsync(b, DiscoveryTimeout)).RoomName;
            await Dashboardwege.ProfileUndGruppenAsync(raumB);
        });

    [Fact, TestPriority(164), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Bedienung")]
    public async Task T36_Dashboard_GeraeteReiter()
    {
        try
        {
            await Artefakte.SichereAsync(nameof(T36_Dashboard_GeraeteReiter), async () =>
                await Dashboardwege.GeraeteReiterAsync(await DeviceIdDerGegenseiteAsync("b")));
        }
        finally
        {
            // Auch nach einem Fehlschlag: B wartet in T34 darauf, bevor es Raum und Installation ändert.
            Rendezvous.Signal(Dashboardwege.MarkeAFertig);
        }
    }

    [Fact, TestPriority(166), Trait("Bereich", "Bedienung")]
    public Task T39_Tastenkuerzelfeld_LoestKeinenAlarmAus() =>
        Artefakte.SichereAsync(nameof(T39_Tastenkuerzelfeld_LoestKeinenAlarmAus), Dashboardwege.EigenesKuerzelErneutEingebenAsync);

    [Fact, TestPriority(167), Trait("Bereich", "Bedienung")]
    public Task T66_Dashboard_RueckgaengigNurGewaehlterEintrag() =>
        Artefakte.SichereAsync(nameof(T66_Dashboard_RueckgaengigNurGewaehlterEintrag), Dashboardwege.RueckgaengigNurGewaehlterEintragAsync);

    [Fact, TestPriority(167), Trait("Bereich", "Bedienung")]
    public Task T67_Dashboard_RueckgaengigNachNeuanlage() =>
        Artefakte.SichereAsync(nameof(T67_Dashboard_RueckgaengigNachNeuanlage), Dashboardwege.RueckgaengigNachNeuanlageAsync);

    /// <summary>Nach den Update-Fällen T49 bis T51 (C braucht sie als Gegenstelle): C wird dabei deinstalliert und gelöscht.</summary>
    [Fact, TestPriority(299), Trait("Teil", DreiGeraete.Teil), Trait("Bereich", "Bedienung")]
    public Task T37_Geraet_MarkierenUndLoeschen() =>
        Artefakte.SichereAsync(nameof(T37_Geraet_MarkierenUndLoeschen), Dashboardwege.GeraetEntfernenAufAAsync, "t37");
}
