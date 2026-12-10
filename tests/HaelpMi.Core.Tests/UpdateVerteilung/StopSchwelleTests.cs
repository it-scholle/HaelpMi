using HaelpMi.Core.UpdateDistribution;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Stopp-Schwelle „3 gescheiterte PCs oder 10 % der bestätigten PCs, je nachdem, was zuerst eintritt“.</summary>
public sealed class StopSchwelleTests : IDisposable
{
    private const string Version = "1.0.1";
    private const string Hash = "ab";
    private readonly VerteilungKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private static List<CountedReport> Failures(int count, bool confirmed = true) =>
        [.. Enumerable.Range(0, count).Select(_ => new CountedReport(new UpdateReport(Guid.NewGuid(), Version, false, "SelbsttestFehlgeschlagen", 1, 1, 1), confirmed))];

    private static WaveDecision Decide(int confirmedDevices, IReadOnlyList<CountedReport> reports) =>
        WavePolicy.Decide(Guid.NewGuid(), true, [], reports, Version, Hash, confirmedDevices: confirmedDevices);

    [Theory]
    [InlineData(0, 3)]
    [InlineData(-5, 3)]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    [InlineData(20, 2)]
    [InlineData(21, 3)]
    [InlineData(23, 3)]
    [InlineData(30, 3)]
    [InlineData(100, 3)]
    [InlineData(2000, 3)]
    public void Schwelle_IstDerKleinereWertAusDreiUndZehnProzentAufgerundet(int confirmedDevices, int expected) =>
        Assert.Equal(expected, WavePolicy.HaltThreshold(confirmedDevices));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 1)]
    [InlineData(10, 1)]
    [InlineData(15, 2)]
    [InlineData(25, 3)]
    [InlineData(500, 3)]
    public void Anhalten_GenauAnDerSchwelle_EinsDarunterNicht(int confirmedDevices, int threshold)
    {
        Assert.NotEqual(WaveDecision.Halted, Decide(confirmedDevices, Failures(threshold - 1)));
        Assert.Equal(WaveDecision.Halted, Decide(confirmedDevices, Failures(threshold)));
        Assert.Equal(WaveDecision.Halted, Decide(confirmedDevices, Failures(threshold + 1)));
    }

    [Fact]
    public void KleineFlotte_HaeltSchonBeimErstenFehlschlagAn()
    {
        Assert.Equal(WaveDecision.Halted, Decide(5, Failures(1)));
    }

    [Fact]
    public void UnbekannteGroesse_FaelltAufDreiFehlerZurueck() =>
        Assert.Equal(
            (WaveDecision.Go, WaveDecision.Halted),
            (Decide(0, Failures(2)), Decide(0, Failures(3))));

    [Fact]
    public void NichtBestaetigteFehlschlaege_ZaehlenAuchBeiKleinerFlotteNicht() =>
        Assert.NotEqual(WaveDecision.Halted, Decide(5, Failures(4, confirmed: false)));

    [Fact]
    public void Evaluator_NutztDieZahlDerBestaetigtenPcs()
    {
        var admin = _kit.AdminNode();
        admin.InstalledVersion = "1.0.1";
        var files = _kit.PackageFiles("1.0.1");
        admin.Packages.Import(files.ManifestFile, files.PackageFile);
        admin.Issuer!.Issue(admin.AllRequest(files.Approved));
        _kit.Confirmed.Total = 12;
        var device = _kit.UserNode();

        var report = new UpdateReport(device.Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1);
        Assert.Equal(ReportOutcome.Accepted, admin.Reports.Accept(device.ReportSigner.Sign(report)!).Outcome);
        Assert.False(WaveHaltEvaluator.Evaluate(admin.Approvals, admin.Reports, admin.Halt));

        var second = _kit.UserNode();
        var report2 = new UpdateReport(second.Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1);
        Assert.Equal(ReportOutcome.Accepted, admin.Reports.Accept(second.ReportSigner.Sign(report2)!).Outcome);

        // 10 % von 12 aufgerundet sind 2.
        Assert.True(WaveHaltEvaluator.Evaluate(admin.Approvals, admin.Reports, admin.Halt));
        Assert.True(admin.Halt.IsHalted(admin.Approvals.Current()!.Approval));
    }

    [Fact]
    public void Evaluator_BeiKleinerFlotte_HaeltNachEinemFehlerAn()
    {
        var admin = _kit.AdminNode();
        admin.InstalledVersion = "1.0.1";
        var files = _kit.PackageFiles("1.0.1");
        admin.Packages.Import(files.ManifestFile, files.PackageFile);
        admin.Issuer!.Issue(admin.AllRequest(files.Approved));
        _kit.Confirmed.Total = 4;
        var device = _kit.UserNode();

        var report = new UpdateReport(device.Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1);
        admin.Reports.Accept(device.ReportSigner.Sign(report)!);

        Assert.True(WaveHaltEvaluator.Evaluate(admin.Approvals, admin.Reports, admin.Halt));
    }
}
