using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>
    /// T54 (mit T56 und T50): Sprung über zwei Versionen auf A, dann Freigabe für alle, während B ein Alarmfenster offen hat und C aus ist;
    /// während der Verteilung signiert A eine neue Konfiguration. Nach T60. Gegenstücke: B (T56), C (T50).
    /// </summary>
    [Fact, TestPriority(197), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T54_Sprung_KonfigUndAlarmWaehrendVerteilung() =>
        Artefakte.SichereAsync(nameof(T54_Sprung_KonfigUndAlarmWaehrendVerteilung), UpdateSprung.SprungAufAAsync, "t54");

    /// <summary>T52: Brückenversion und Nachfolger (kleinste Ausgangsversion = Brücke), C ist bei der Freigabe aus. Gegenstücke: B und C.</summary>
    [Fact, TestPriority(198), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T52_Schluesselwechsel_UeberBrueckenversion() =>
        Artefakte.SichereAsync(nameof(T52_Schluesselwechsel_UeberBrueckenversion), UpdateSprung.BrueckeAufAAsync, "t52");

    /// <summary>T51: C wird neu installiert (neuer PC mit User-Installer des Ausgangsstands) und holt sich die aktuelle Version. Gegenstück: C.</summary>
    [Fact, TestPriority(199), Trait("Bereich", "Update"), Trait("Teil", DreiGeraete.Teil)]
    public Task T51_NeuerPc_HoltAktuelleVersion() =>
        Artefakte.SichereAsync(nameof(T51_NeuerPc_HoltAktuelleVersion), UpdateSprung.NeuerPcAufAAsync, "t51");
}
