using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>
    /// T49: Auto-Update im Kundenweg, nur A wird bedient. A liest das signierte Testpaket (Kanal Test, Wegwerf-Anbieterschlüssel) im Dashboard
    /// ein, aktualisiert sich und gibt es für alle frei; B und C bekommen es ohne Handgriff. Nach T42 (neue Geräte-ID auf A und B, dort ist
    /// eine neue Zulassung nötig), vor dem Deinstallieren von C (T37). Nur ohne <c>produkt_ref</c>. Gegenstücke: GeraetBTests und GeraetCTests.
    /// </summary>
    [Fact, TestPriority(190), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T49_AutoUpdate_NurAWirdBedient() =>
        Artefakte.SichereAsync(nameof(T49_AutoUpdate_NurAWirdBedient), async () =>
        {
            if (!UpdateKette.Pruefbar())
            {
                return;
            }

            // C wartet darauf, sonst startet es seinen Agent schon nach T19 und verteilt in T9 bis T42 seine Lizenz an A und B.
            Rendezvous.Signal(UpdateKette.MarkeABeginnt);
            var paket = UpdateKette.LiesPaket("gut");
            var ids =new List<Guid> { Guid.Parse((await Rendezvous.WaitForAsync("t49-b-id", ZweiGeraete.GegenseiteTimeout)).Trim()) };
            var mitC = E2EUmgebung.MitGeraet("c");
            if (mitC)
            {
                ids.Add(Guid.Parse((await Rendezvous.WaitForAsync("t49-c-id", ZweiGeraete.GegenseiteTimeout)).Trim()));
            }

            UpdateKette.StelleDienstSicher("A");
            Assert.Equal(UpdateKette.BasisVersion, UpdateKette.InstallierteVersion());
            await UpdateKette.StelleZulassungSicherAsync(ids);

            // Die Marke geht direkt nach der Freigabe raus, noch während A auf die Zustände von B und C wartet.
            var endeBefund = await UpdateKette.AktualisiereUndGibFreiAsync(paket, () => Rendezvous.Signal(UpdateKette.MarkeZiel, paket.Version), ids);

            await Rendezvous.WaitForAsync("t49-b-aktuell", UpdateKette.Verteilung);
            if (mitC)
            {
                await Rendezvous.WaitForAsync("t49-c-aktuell", UpdateKette.Verteilung);
            }

            // Erst am Schluss: Ein früher Abbruch ließe die folgenden Fälle auf A anlaufen, während B und C noch aktualisieren.
            Assert.True(endeBefund is null, endeBefund);
        }, UpdateKette.Praefix);
}
