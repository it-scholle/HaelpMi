using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

// T27 Regressionstest #254: Erstinstallation ohne vorab geschriebene settings.json.
public partial class GeraetATests
{
    /// <summary>
    /// Nur auf A: Der Fehler steckt im gemeinsamen Skript, der Admin-Installer deckt ihn ab. Nach T24 als letzter Test,
    /// weil die Deinstallation alle Daten von A entfernt und die Neuinstallation eine neue Geräte-ID vergibt.
    /// </summary>
    [Fact, TestPriority(170), Trait("Bereich", "R254")]
    [Trait("FR", "FR-3"), Trait("FR", "FR-37")]
    public Task T27_Regression254_ErstinstallationOhneVorabEinstellungen() =>
        Artefakte.SichereAsync(nameof(T27_Regression254_ErstinstallationOhneVorabEinstellungen),
            () => Erstinstallation.DeinstalliereUndInstalliereInteraktivAsync(Role.Admin, "A"));
}
