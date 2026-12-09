using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>Nach der gegenseitigen Erkennung (T4, T11), vor dem ersten signierten Profil (T12). Gegenstücke: GeraetBTests und GeraetCTests.</summary>
    [Fact, TestPriority(54), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", "Vertrauen")]
    public async Task T47_Zulassung_ErstbestaetigungUndAlleZulassen()
    {
        try
        {
            await Artefakte.SichereAsync(nameof(T47_Zulassung_ErstbestaetigungUndAlleZulassen), Zulassung.ZulasseUeberDashboardAsync, Zulassung.Praefix);
        }
        finally
        {
            // Auch nach einem Fehlschlag, damit B und C nicht bis zum Ende warten; ihr Warten prüft die Zulassung selbst.
            Rendezvous.Signal(Zulassung.MarkeFertig);
        }
    }
}
