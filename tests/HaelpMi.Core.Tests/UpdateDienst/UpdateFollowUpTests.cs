using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

public sealed class UpdateFollowUpTests
{
    private static readonly Guid Self = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 20, 0, 0, TimeSpan.Zero);

    private static UpdateApproval Approval(ApprovalScope scope = ApprovalScope.ThisDevice, int ageMinutes = 1)
    {
        Assert.True(Fingerabdruck.TryParse(new string('a', 64), out var distributor));
        var content = ApprovalContent.Serialize(
            scope, Self, [new ApprovedPackage("1.0.1", new string('b', 64), new string('c', 64))], 1, 1, stopped: false,
            [distributor], issuedAt: Now.AddMinutes(-ageMinutes));
        return UpdateApproval.Parse(content).Wert!;
    }

    private static bool WasOpen(UpdateStartMarker? marker, UpdateApproval? approval, int session = 1) =>
        UpdateFollowUp.DashboardWasOpen(marker, approval, Self, "1.0.1", session, Now);

    [Theory]
    [InlineData(true, 1, true)]
    [InlineData(false, 1, false)]
    [InlineData(true, 2, false)]
    public void Markierung_Entscheidet_JeSitzung(bool offen, int sitzung, bool erwartet) =>
        Assert.Equal(erwartet, WasOpen(new UpdateStartMarker("1.0.1", Now, offen, 1), Approval(), sitzung));

    [Fact]
    public void LeereMarkierungEinerAlterenVersion_NutztDieFreigabeNurDiesenPc()
    {
        Assert.True(WasOpen(new UpdateStartMarker(), Approval()));
        Assert.False(WasOpen(new UpdateStartMarker(), Approval(ApprovalScope.AllDevices)));
        Assert.False(WasOpen(null, Approval(ageMinutes: 60)));
        Assert.False(WasOpen(null, null));
    }

    [Fact]
    public void Fehlschlag_WirdNurFrischUndFuerEineNeuereVersionGemeldet()
    {
        var failed = new UpdateResult("1.0.1", false, "SelbsttestFehlgeschlagen", Now);

        Assert.True(UpdateFollowUp.ShouldReportFailure(failed, "1.0.0", Now));
        Assert.False(UpdateFollowUp.ShouldReportFailure(failed, "1.0.2", Now));
        Assert.False(UpdateFollowUp.ShouldReportFailure(failed, "1.0.0", Now.AddDays(2)));
        Assert.False(UpdateFollowUp.ShouldReportFailure(failed with { Success = true }, "1.0.0", Now));
    }

    [Fact]
    public void KeineRueckmeldung_ErstNachDerFristUndOhneErgebnis()
    {
        var marker = new UpdateStartMarker("1.0.1", Now.AddMinutes(-20));

        Assert.True(UpdateFollowUp.IsSilentFailure(marker, null, "1.0.0", Now));
        Assert.False(UpdateFollowUp.IsSilentFailure(marker, null, "1.0.1", Now));
        Assert.False(UpdateFollowUp.IsSilentFailure(marker, new UpdateResult("1.0.1", false, "X", Now), "1.0.0", Now));
        Assert.False(UpdateFollowUp.IsSilentFailure(marker with { At = Now.AddMinutes(-5) }, null, "1.0.0", Now));
        Assert.False(UpdateFollowUp.IsSilentFailure(new UpdateStartMarker(), null, "1.0.0", Now));
    }
}
