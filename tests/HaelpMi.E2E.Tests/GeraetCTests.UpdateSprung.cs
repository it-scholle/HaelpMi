using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetCTests
{
    /// <summary>T50: Gegenstück zu GeraetATests.T54_Sprung_KonfigUndAlarmWaehrendVerteilung. C ist bei der Freigabe aus und holt das Update nach.</summary>
    [Fact, TestPriority(197), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T50_GeraetAusBeiFreigabe_HoltNach() =>
        Artefakte.SichereAsync(nameof(T50_GeraetAusBeiFreigabe_HoltNach), UpdateSprung.AusBeiFreigabeAufCAsync, "t54");

    /// <summary>Gegenstück: GeraetATests.T52_Schluesselwechsel_UeberBrueckenversion. C ist bei der Freigabe aus.</summary>
    [Fact, TestPriority(198), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T52_Schluesselwechsel_GeraetAus() =>
        Artefakte.SichereAsync(nameof(T52_Schluesselwechsel_GeraetAus), UpdateSprung.BrueckeAufCAsync, "t52");

    /// <summary>Gegenstück: GeraetATests.T51_NeuerPc_HoltAktuelleVersion. C wird neu installiert wie ein neuer PC.</summary>
    [Fact, TestPriority(199), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T51_NeuerPc_HoltAktuelleVersion() =>
        Artefakte.SichereAsync(nameof(T51_NeuerPc_HoltAktuelleVersion), UpdateSprung.NeuerPcAufCAsync, "t51");
}
