using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetBTests
{
    /// <summary>T56 (echter Fall): Gegenstück zu GeraetATests.T54_Sprung_KonfigUndAlarmWaehrendVerteilung. B hält ein Alarmfenster offen, bis das Update kommen müsste.</summary>
    [Fact, TestPriority(197), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T56_Alarm_WaehrendUpdateVerteilung() =>
        Artefakte.SichereAsync(nameof(T56_Alarm_WaehrendUpdateVerteilung), UpdateSprung.AlarmWaehrendVerteilungAufBAsync, "t54");

    /// <summary>Gegenstück: GeraetATests.T52_Schluesselwechsel_UeberBrueckenversion. Kein Handgriff, nur Warten und Prüfen.</summary>
    [Fact, TestPriority(198), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T52_Schluesselwechsel_KeinHandgriff() =>
        Artefakte.SichereAsync(nameof(T52_Schluesselwechsel_KeinHandgriff), UpdateSprung.BrueckeAufBAsync, "t52");
}
