using Xunit;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

public sealed class BeginnMeldungTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _admin;
    private readonly Node _user;

    public BeginnMeldungTests()
    {
        _admin = _kit.AdminNode("admin");
        _user = _kit.UserNode("user");
    }

    public void Dispose() => _kit.Dispose();

    private UpdateStart Start(Node node, long sequence = 1, long attempt = 100, bool aborted = false) =>
        new(node.Id, "1.0.1", sequence, attempt, aborted, 1, 1);

    private UpdateReport Result(long sequence, bool success = true) =>
        new(_user.Id, "1.0.1", success, success ? "OK" : "SelbsttestFehlgeschlagen", sequence, 1, 1);

    [Fact]
    public void SignierterBeginn_WirdAngenommenUndBleibtNachNeustartOffen()
    {
        Assert.Equal(ReportOutcome.Accepted, _admin.Reports.Accept(_user.ReportSigner.Sign(Start(_user))!).Outcome);

        var reloaded = new ReportBook(Path.Combine(_admin.Dir, "meldungen.json"), _admin.TrustSync.CurrentList, _kit.Confirmed);

        Assert.Equal("1.0.1", reloaded.StartFor(_user.Id)!.Start.Version);
    }

    [Fact]
    public void Beginn_IstKeinErgebnis_UndWirdNichtWeitergegeben()
    {
        _admin.Reports.Accept(_user.ReportSigner.Sign(Start(_user))!);

        Assert.Empty(_admin.Reports.Reports());
        Assert.Empty(_admin.Reports.Envelopes(10));
        Assert.Null(UpdateReport.Parse(Start(_user).Serialize()));
        Assert.Null(UpdateStart.Parse(Result(1).Serialize()));
    }

    [Fact]
    public void UnsignierterOderVeraenderterBeginn_WirdIgnoriert()
    {
        var veraendert = _user.ReportSigner.Sign(Start(_user))!;
        veraendert[^1] ^= 1;

        Assert.Equal(ReportOutcome.Rejected, _admin.Reports.Accept(Start(_user).Serialize()).Outcome);
        Assert.Equal(ReportOutcome.Rejected, _admin.Reports.Accept(veraendert).Outcome);
        Assert.Null(_admin.Reports.StartFor(_user.Id));
    }

    [Fact]
    public void BeginnImNamenEinesAnderenPcs_WirdAbgelehnt()
    {
        var other = _kit.UserNode();

        Assert.Equal(ReportOutcome.WrongSender, _admin.Reports.Accept(_user.ReportSigner.Sign(Start(other))!).Outcome);
        Assert.Null(_admin.Reports.StartFor(other.Id));
    }

    [Fact]
    public void BeginnOhnePassendeFreigabe_WirdAbgelehnt()
    {
        var book = new ReportBook(Path.Combine(_admin.Dir, "nur-freigegeben.json"), _admin.TrustSync.CurrentList, _kit.Confirmed, startAllowed: _ => false);

        Assert.Equal(ReportOutcome.Rejected, book.Accept(_user.ReportSigner.Sign(Start(_user))!).Outcome);
        Assert.Null(book.StartFor(_user.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ergebnis_LoestDenBeginnAb_UndEinAlterBeginnBleibtWirkungslos(bool success)
    {
        var envelope = _user.ReportSigner.Sign(Start(_user))!;
        _admin.Reports.Accept(envelope);

        _admin.Reports.Accept(_user.ReportSigner.Sign(Result(1, success))!);

        Assert.Null(_admin.Reports.StartFor(_user.Id));
        Assert.Equal(ReportOutcome.Replay, _admin.Reports.Accept(envelope).Outcome);
        Assert.Null(_admin.Reports.StartFor(_user.Id));
    }

    [Fact]
    public void Ruecknahme_SchliesstDenBeginn_EinNeuerVersuchZaehltWieder()
    {
        _admin.Reports.Accept(_user.ReportSigner.Sign(Start(_user))!);

        Assert.Equal(ReportOutcome.Accepted, _admin.Reports.Accept(_user.ReportSigner.Sign(Start(_user, aborted: true))!).Outcome);
        Assert.Null(_admin.Reports.StartFor(_user.Id));
        Assert.Equal(ReportOutcome.Replay, _admin.Reports.Accept(_user.ReportSigner.Sign(Start(_user))!).Outcome);
        Assert.Equal(ReportOutcome.Accepted, _admin.Reports.Accept(_user.ReportSigner.Sign(Start(_user, attempt: 200))!).Outcome);
        Assert.NotNull(_admin.Reports.StartFor(_user.Id));
    }
}
