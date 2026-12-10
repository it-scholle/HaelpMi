using HaelpMi.Installer.Tests;
using Xunit;

namespace HaelpMi.E2E.Tests;

public partial class GeraetBTests
{
    /// <summary>B greift an. Gegenstück: GeraetATests.T43_Angriff_GefaelschteKonfigurationUndDeaktivierung.</summary>
    [Fact, TestPriority(55), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", AttackSupport.Area)]
    public Task T43_Angriff_GefaelschteKonfigurationUndDeaktivierung() =>
        Artefakte.SichereAsync(nameof(T43_Angriff_GefaelschteKonfigurationUndDeaktivierung), ConfigAttack.ForgeryOnUserAsync, ConfigAttack.ForgeryPrefix);

    /// <summary>B spielt eine alte Konfiguration ein. Gegenstück: GeraetATests.T44_Angriff_ReplayAlterKonfiguration.</summary>
    [Fact, TestPriority(59), Trait("Teil", ZweiGeraete.Teil), Trait("Bereich", AttackSupport.Area)]
    public Task T44_Angriff_ReplayAlterKonfiguration() =>
        Artefakte.SichereAsync(nameof(T44_Angriff_ReplayAlterKonfiguration), ConfigAttack.ReplayOnUserAsync, ConfigAttack.ReplayPrefix);
}
