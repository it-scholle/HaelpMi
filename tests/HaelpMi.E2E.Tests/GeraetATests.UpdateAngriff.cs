using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>T58: Gefälschtes Update (fremd signiert, verändert, ohne Freigabe) mit Gegenprobe. Nach T49.</summary>
    [Fact, TestPriority(191), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T58_Angriff_GefaelschtesUpdate() =>
        Artefakte.SichereAsync(nameof(T58_Angriff_GefaelschtesUpdate), UpdateAngriff.GefaelschtesUpdateAsync);

    /// <summary>T59: Downgrade, gleiche Version und umbenannte Altversion, mit Gegenprobe.</summary>
    [Fact, TestPriority(192), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T59_Angriff_Downgrade() =>
        Artefakte.SichereAsync(nameof(T59_Angriff_Downgrade), UpdateAngriff.DowngradeAsync);

    /// <summary>T63: Lokaler Nutzer spricht den Update-Dienst direkt an. Gegenstücke: B und C prüfen die Pipe über das Netz.</summary>
    [Fact, TestPriority(193), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T63_Angriff_DienstDirekt() =>
        Artefakte.SichereAsync(nameof(T63_Angriff_DienstDirekt), UpdateAngriff.DienstDirektAufAAsync, "t63");

    /// <summary>T60: Replay einer alten, echten Freigabe (aus T53). Nach T62.</summary>
    [Fact, TestPriority(196), Trait("Bereich", "Update"), Trait("Teil", ZweiGeraete.Teil)]
    public Task T60_Angriff_ReplayAlterFreigabe() =>
        Artefakte.SichereAsync(nameof(T60_Angriff_ReplayAlterFreigabe), UpdateAngriff.ReplayAlterFreigabeAsync);
}
