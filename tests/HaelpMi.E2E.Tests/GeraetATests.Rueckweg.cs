using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>
    /// T53: Defektes, echt signiertes Paket nur auf A: Selbsttest scheitert, Rückweg auf den alten Stand (Registry-Eintrag, Dateien,
    /// Dienst, Agent), Journal abgeräumt, Version als gescheitert vermerkt. Nach T49. Der Neustart des PCs mitten im Rückweg gehört in
    /// den Handtest. Gegenstücke: B und C bleiben unverändert.
    /// </summary>
    [Fact, TestPriority(194), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T53_Rueckweg_DefektesPaket() =>
        Artefakte.SichereAsync(nameof(T53_Rueckweg_DefektesPaket), () => UpdateRueckweg.RueckwegAufAAsync("defekt", "t53", mitJunctions: false), "t53");

    /// <summary>T62: Wie T53, aber mit Junctions im Datenordner der Nutzer, die vor Update und Rückweg liegen; dahinter darf nichts geschehen.</summary>
    [Fact, TestPriority(195), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T62_Angriff_JunctionImDatenordner() =>
        Artefakte.SichereAsync(nameof(T62_Angriff_JunctionImDatenordner), () => UpdateRueckweg.RueckwegAufAAsync("defekt2", "t62", mitJunctions: true), "t62");
}
