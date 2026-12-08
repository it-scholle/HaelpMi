using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Signierte Freigabe mit Nummer und Epoche: Erstellen, Stopp, Neusignieren, Annehmen, Aktualitätsantwort.</summary>
public sealed class FreigabeTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _admin;
    private readonly Node _user;
    private readonly ApprovedPackage _package;

    public FreigabeTests()
    {
        _admin = _kit.AdminNode();
        _user = _kit.UserNode();
        var files = _kit.PackageFiles("1.0.1");
        _package = files.Approved;
        Assert.True(_admin.Packages.Import(files.ManifestFile, files.PackageFile).Success);
    }

    public void Dispose() => _kit.Dispose();

    private ApprovalRequest ForThisPc() => new(ApprovalScope.ThisDevice, _admin.Id, [_package], [_admin.Device.Fingerabdruck]);

    private IssueResult IssueAll(Node? admin = null)
    {
        var node = admin ?? _admin;
        node.InstalledVersion = "1.0.1";
        return node.Issuer!.Issue(node.AllRequest(_package));
    }

    [Fact]
    public void FreigabeFuerDenEigenenPc_BekommtNummerEinsUndDieEpocheDerListe()
    {
        var result = _admin.Issuer!.Issue(ForThisPc());

        Assert.True(result.Success);
        var current = _admin.Approvals.Current()!.Approval;
        Assert.Equal(new FreigabeStand(1, 1, false), current.State);
        Assert.Equal(ApprovalScope.ThisDevice, current.Scope);
        Assert.True(_admin.Audit.Has("update.approval.issued"));
    }

    [Fact]
    public void JedeNeueFreigabe_HatEineHoehereNummer()
    {
        _admin.Issuer!.Issue(ForThisPc());
        IssueAll();

        Assert.Equal(2, _admin.Approvals.Current()!.Approval.Number);
    }

    [Fact]
    public void FreigabeFuerAlle_VerlangtDenAktualisiertenEigenenPc()
    {
        var early = _admin.Issuer!.Issue(_admin.AllRequest(_package));

        Assert.Equal(IssueFailure.OwnPcNotUpdated, early.Failure);
        Assert.Null(_admin.Approvals.Current());
        Assert.True(IssueAll().Success);
    }

    [Fact]
    public void FreigabeMitBrueckenversion_VerlangtDieNeuesteVersionAufDemEigenenPc()
    {
        var bridge = _kit.PackageFiles("1.0.0");
        var request = _admin.AllRequest(bridge.Approved, _package);

        _admin.InstalledVersion = "1.0.0";
        Assert.Equal(IssueFailure.OwnPcNotUpdated, _admin.Issuer!.Issue(request).Failure);

        _admin.InstalledVersion = "1.0.1";
        Assert.True(_admin.Issuer.Issue(request).Success);
    }

    [Fact]
    public void FreigabeOhneVertrauensliste_WirdNichtErstellt()
    {
        var kit = new VerteilungKit();
        var node = kit.AdminNode();
        var issuer = new ApprovalIssuer(new UmschlagErsteller(kit.Trust.Anker, node.AdminKey!), () => node.AdminKey!.Ausweis, () => null, node.Approvals, () => "1.0.1", node.Audit, () => "PC-Test", kit.Clock);

        Assert.Equal(IssueFailure.NoTrustList, issuer.Issue(node.AllRequest(_package)).Failure);
        kit.Dispose();
    }

    [Fact]
    public void FreigabeOhnePaketOderVerteiler_WirdNichtErstellt()
    {
        var none = _admin.Issuer!.Issue(new ApprovalRequest(ApprovalScope.ThisDevice, _admin.Id, [], [_admin.Device.Fingerabdruck]));
        var noDistributor = _admin.Issuer.Issue(new ApprovalRequest(ApprovalScope.ThisDevice, _admin.Id, [_package], []));

        Assert.Equal(IssueFailure.InvalidRequest, none.Failure);
        Assert.Equal(IssueFailure.InvalidRequest, noDistributor.Failure);
    }

    [Fact]
    public void Stopp_HatEineHoehereNummer_UndAlteFreigabeWirdAlsReplayAbgelehnt()
    {
        var first = IssueAll();
        var stop = _admin.Issuer!.Stop();

        Assert.True(stop.Success);
        Assert.Equal(new FreigabeStand(1, 2, true), _admin.Approvals.Current()!.Approval.State);
        Assert.True(_admin.Audit.Has("update.approval.stopped"));

        Assert.True(_user.Approvals.Offer(stop.Envelope!).Ok);
        Assert.Equal(Ablehnungsgrund.Veraltet, _user.Approvals.Offer(first.Envelope!).Reason);
    }

    [Fact]
    public void Gegenprobe_OhneStopp_WirdDieAlteFreigabeAngenommen()
    {
        var first = IssueAll();

        Assert.True(_user.Approvals.Offer(first.Envelope!).Ok);
    }

    [Fact]
    public void Stopp_OhneFreigabe_GehtNicht()
    {
        Assert.Equal(IssueFailure.NothingToStop, _admin.Issuer!.Stop().Failure);
    }

    [Fact]
    public async Task NachNeuerEpoche_MussNeuSigniertWerden_UndGiltDanachFuerAlle()
    {
        var old = IssueAll();
        _admin.InstalledListBytes = _kit.Trust.ListeBytes(nummer: 2, epoche: 2);
        _user.InstalledListBytes = _admin.InstalledListBytes;
        _ = _user.TrustSync.CurrentList();

        Assert.Null(_admin.Approvals.Current());
        Assert.True(_admin.Issuer!.NeedsResign);
        Assert.Equal(Ablehnungsgrund.EpocheVeraltet, _user.Approvals.Offer(old.Envelope!).Reason);

        var resigned = _admin.Issuer.Resign();

        Assert.True(resigned.Success);
        Assert.Equal(new FreigabeStand(2, 2, false), _admin.Approvals.Current()!.Approval.State);
        Assert.False(_admin.Issuer.NeedsResign);
        Assert.True(_user.Approvals.Offer(resigned.Envelope!).Ok);
        await Task.CompletedTask;
    }

    [Fact]
    public void EineGestoppteFreigabe_WirdNieNeuSigniert()
    {
        IssueAll();
        _admin.Issuer!.Stop();
        _admin.InstalledListBytes = _kit.Trust.ListeBytes(nummer: 2, epoche: 2);

        Assert.False(_admin.Issuer.NeedsResign);
        Assert.Equal(IssueFailure.NothingToResign, _admin.Issuer.Resign().Failure);
    }

    [Fact]
    public void FreigabeEinesNormalenGeraets_WirdAbgelehnt()
    {
        var content = ApprovalContent.Serialize(ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck]);
        var forged = _kit.Trust.SigniereRoh(UmschlagArt.Freigabe, _user.Device.Schluessel, _user.Device.Ausweis, System.Text.Encoding.UTF8.GetString(content));

        Assert.Equal(Ablehnungsgrund.FalscheRolle, _user.Approvals.Offer(forged).Reason);

        // Gegenprobe: dieselbe Freigabe mit dem Admin-Ausweis wirkt.
        var genuine = _kit.Trust.SigniereRoh(UmschlagArt.Freigabe, _admin.AdminKey!.Schluessel, _admin.AdminKey.Ausweis, System.Text.Encoding.UTF8.GetString(content));
        Assert.True(_user.Approvals.Offer(genuine).Ok);
    }

    [Fact]
    public async Task FreigabeEinesGesperrtenAdmins_WirdAbgelehnt()
    {
        var envelope = IssueAll().Envelope!;
        var revoked = _kit.Trust.ListeBytes(nummer: 2, epoche: 1, ausweise: [_admin.AdminKey!.Fingerabdruck]);
        var other = _kit.UserNode();

        _user.InstalledListBytes = revoked;

        Assert.Equal(Ablehnungsgrund.AusweisGesperrt, _user.Approvals.Offer(envelope).Reason);
        Assert.True(other.Approvals.Offer(envelope).Ok);
        await Task.CompletedTask;
    }

    [Fact]
    public void VerfaelschteDatei_ZaehltNichtAlsFreigabe_DerHoechsteStandBleibt()
    {
        IssueAll();
        var file = Path.Combine(_admin.Dir, "freigabe.json");
        var text = File.ReadAllText(file);
        var envelopeStart = text.IndexOf("\"Envelope\": \"", StringComparison.Ordinal) + 13;
        File.WriteAllText(file, text.Remove(envelopeStart + 40, 4).Insert(envelopeStart + 40, "AAAA"));

        Assert.Null(_admin.Approvals.Current());
        Assert.Equal(new FreigabeStand(1, 1, false), _admin.Approvals.Highest);
    }

    [Fact]
    public void ZweiAdminsGebenGleichzeitigFrei_AlleGeraeteEntscheidenGleich()
    {
        var admin2 = _kit.AdminNode();
        admin2.Packages.Import(_kit.PackageFiles("1.0.2").ManifestFile, _kit.PackageFiles("1.0.2").PackageFile);
        var other = _kit.PackageFiles("1.0.2").Approved;
        _admin.InstalledVersion = "1.0.1";
        admin2.InstalledVersion = "1.0.2";
        var a = _admin.Issuer!.Issue(_admin.AllRequest(_package)).Envelope!;
        var b = admin2.Issuer!.Issue(admin2.AllRequest(other)).Envelope!;
        var first = _user;
        var second = _kit.UserNode();

        first.Offer(a);
        first.Offer(b);
        second.Offer(b);
        second.Offer(a);

        Assert.Equal(first.Approvals.Current()!.ContentSha256, second.Approvals.Current()!.ContentSha256);
        Assert.True(first.Audit.Has("update.approval.conflict"));
    }

    [Fact]
    public void Aktualitaetsantwort_BestaetigtDieGeltendeFreigabe_NurFuerDenAnfragenden()
    {
        IssueAll();
        _admin.Sync.MarkSynced();
        var current = _admin.Approvals.Current()!;
        var verifier = new FreshnessVerifier(_kit.Clock, TimeSpan.FromSeconds(60));
        var challenge = verifier.Issue();

        var answer = _admin.Answerer.Answer(challenge.Value, _user.Id, current.ContentSha256);

        Assert.True(answer.Success);
        Assert.Null(verifier.Verify(challenge, answer.Envelope!, current.Verified, _user.Id, _admin.TrustSync.CurrentList()!));

        // Gegenprobe: Ein anderer PC kann die Antwort nicht verwenden.
        var challenge2 = verifier.Issue();
        var answer2 = _admin.Answerer.Answer(challenge2.Value, _user.Id, current.ContentSha256);
        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, verifier.Verify(challenge2, answer2.Envelope!, current.Verified, Guid.NewGuid(), _admin.TrustSync.CurrentList()!));
    }

    [Fact]
    public void Aktualitaetsantwort_WirdVerweigert_WennDerAbgleichAussteht()
    {
        IssueAll();
        var current = _admin.Approvals.Current()!;

        Assert.Equal(AnswerRefusal.NotSynced, _admin.Answerer.Answer(new byte[32], _user.Id, current.ContentSha256).Refusal);
        _admin.Sync.MarkSynced();
        Assert.True(_admin.Answerer.Answer(new byte[32], _user.Id, current.ContentSha256).Success);
    }

    [Fact]
    public void Aktualitaetsantwort_WirdVerweigert_NachStoppAnhaltenUndFalscherFreigabe()
    {
        IssueAll();
        _admin.Sync.MarkSynced();
        var hash = _admin.Approvals.Current()!.ContentSha256;
        var approval = _admin.Approvals.Current()!.Approval;

        Assert.Equal(AnswerRefusal.OtherApproval, _admin.Answerer.Answer(new byte[32], _user.Id, new string('0', 64)).Refusal);

        _admin.Halt.Halt(approval, "1.0.1", 3);
        Assert.Equal(AnswerRefusal.Halted, _admin.Answerer.Answer(new byte[32], _user.Id, hash).Refusal);

        _admin.Issuer!.Stop();
        Assert.Equal(AnswerRefusal.Stopped, _admin.Answerer.Answer(new byte[32], _user.Id, _admin.Approvals.Current()!.ContentSha256).Refusal);
    }

    [Fact]
    public void Aktualitaetsantwort_NurVonEinemVerteilerDerFreigabe()
    {
        var other = _kit.AdminNode();
        IssueAll();
        other.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        other.Sync.MarkSynced();

        var answer = other.Answerer.Answer(new byte[32], _user.Id, other.Approvals.Current()!.ContentSha256);

        Assert.Equal(AnswerRefusal.NotDistributor, answer.Refusal);
    }

    [Fact]
    public void FreigabeNurFuerDenEigenenPc_BestaetigtAktualitaetNurFuerDiesenPc()
    {
        _admin.Issuer!.Issue(ForThisPc());
        _admin.Sync.MarkSynced();
        var hash = _admin.Approvals.Current()!.ContentSha256;

        Assert.True(_admin.Answerer.Answer(new byte[32], _admin.Id, hash).Success);
        Assert.Equal(AnswerRefusal.ScopeMismatch, _admin.Answerer.Answer(new byte[32], _user.Id, hash).Refusal);
    }
}

internal static class NodeExtensions
{
    public static OfferResult Offer(this Node node, byte[] envelope) => node.Approvals.Offer(envelope);
}
