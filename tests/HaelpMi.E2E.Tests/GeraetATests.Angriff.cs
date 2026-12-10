using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetATests
{
    /// <summary>Nach T47 (Zulassung), vor den Alarm-Tests. Gegenstück: GeraetBTests.T43_Angriff_GefaelschteKonfigurationUndDeaktivierung.</summary>
    [Fact, TestPriority(55), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", AttackSupport.Area)]
    public Task T43_Angriff_GefaelschteKonfigurationUndDeaktivierung() =>
        Artefakte.SichereAsync(nameof(T43_Angriff_GefaelschteKonfigurationUndDeaktivierung), ConfigAttack.ForgeryOnAdminAsync, ConfigAttack.ForgeryPrefix);

    /// <summary>Nach T19, vor T6 (das Profile über das Dashboard anlegt). Gegenstück: GeraetBTests.T44_Angriff_ReplayAlterKonfiguration.</summary>
    [Fact, TestPriority(59), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", AttackSupport.Area)]
    public Task T44_Angriff_ReplayAlterKonfiguration() =>
        Artefakte.SichereAsync(nameof(T44_Angriff_ReplayAlterKonfiguration), ConfigAttack.ReplayOnAdminAsync, ConfigAttack.ReplayPrefix);
}
