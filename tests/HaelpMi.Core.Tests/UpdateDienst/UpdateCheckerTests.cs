using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>Die Prüfkette des Dienstes: Anbieter-Signatur, Freigabe, Paket, Aktualität, gescheiterte Versionen. Jede Ablehnung ist protokolliert.</summary>
public sealed class UpdateCheckerTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void Gegenprobe_EchtesPaketMitFreigabe_WirdAngenommen()
    {
        var pre = _kit.Checker().PreCheck(_kit.ManifestFile(), _kit.Approval());

        Assert.True(pre.Accepted, pre.Rejection);
        Assert.Equal(UpdateKit.NewVersion, pre.Manifest!.Version);
    }

    [Fact]
    public void ManifestMitFremdemSchluessel_WirdAbgelehnt_UndProtokolliert()
    {
        var foreign = new UpdateKit(providerSeed: 9);
        var pre = _kit.Checker().PreCheck(foreign.ManifestFile(), _kit.Approval());

        Assert.Equal("manifest:SignaturUngueltig", pre.Rejection);
        Assert.Null(_kit.Audit.FindFirstBrokenLine());
        Assert.Contains("update.rejected", File.ReadAllText(_kit.Paths.AuditLogFile));
        foreign.Dispose();
    }

    [Fact]
    public void ManifestOhneFreigabe_WirdAbgelehnt()
    {
        var pre = _kit.Checker().PreCheck(_kit.ManifestFile(), Array.Empty<byte>());

        Assert.StartsWith("freigabe:", pre.Rejection);
    }

    [Fact]
    public void FreigabeOhnePassendesPaket_UndUmgekehrt_WirdAbgelehnt()
    {
        var other = _kit.Manifest(version: "1.0.9");
        var json = _kit.ApprovalJson(other, _kit.ManifestFile(other));

        Assert.Equal("freigabe:PaketNichtFreigegeben", _kit.Checker().PreCheck(_kit.ManifestFile(), _kit.Approval(json)).Rejection);
    }

    [Fact]
    public void Downgrade_GleicheVersion_UndTestpaketAufProduktivgeraet_WerdenAbgelehnt()
    {
        foreach (var version in new[] { UpdateKit.InstalledVersion, "0.48.1" })
        {
            var manifest = _kit.Manifest(version: version, from: "0.1.0");
            var json = _kit.ApprovalJson(manifest, _kit.ManifestFile(manifest));
            Assert.Equal("manifest:VersionNichtNeuer", _kit.Checker().PreCheck(_kit.ManifestFile(manifest), _kit.Approval(json)).Rejection);
        }

        var test = _kit.Manifest() with { Kanal = UpdateKanal.Test };
        var testJson = _kit.ApprovalJson(test, _kit.ManifestFile(test));
        Assert.Equal("manifest:TestpaketAufProduktivgeraet", _kit.Checker().PreCheck(_kit.ManifestFile(test), _kit.Approval(testJson)).Rejection);
    }

    [Fact]
    public void FalscheArchitektur_WirdAbgelehnt()
    {
        var arm = _kit.Manifest() with { Architektur = UpdateArchitektur.Arm64 };
        var json = _kit.ApprovalJson(arm, _kit.ManifestFile(arm));

        Assert.Equal("manifest:FalscheArchitektur", _kit.Checker().PreCheck(_kit.ManifestFile(arm), _kit.Approval(json)).Rejection);
    }

    [Fact]
    public void Ausgangsversion_ZuAlt_VerlangtErstDieBrueckenversion()
    {
        var manifest = _kit.Manifest(from: "0.49.0");
        var json = _kit.ApprovalJson(manifest, _kit.ManifestFile(manifest));

        Assert.Equal("manifest:AusgangsversionZuAlt", _kit.Checker().PreCheck(_kit.ManifestFile(manifest), _kit.Approval(json)).Rejection);
    }

    [Fact]
    public void Stopp_WirdUebernommen_UndLehntAbDannAuchDieAlteFreigabeAb()
    {
        var checker = _kit.Checker();
        var stop = _kit.Approval(_kit.ApprovalJson(number: 2, stopped: true));

        Assert.Equal("freigabe:Gestoppt", checker.PreCheck(_kit.ManifestFile(), stop).Rejection);
        Assert.Equal(new FreigabeStand(1, 2, true), _kit.State.Load().HighestApproval);

        // Gegenprobe zum Replay: Die alte Freigabe Nummer 1 war echt und hätte vorher gewirkt.
        Assert.Equal("freigabe:Veraltet", checker.PreCheck(_kit.ManifestFile(), _kit.Approval()).Rejection);
    }

    [Fact]
    public void GescheiterteVersion_WirdNichtNochEinmalVersucht()
    {
        _kit.State.RecordFailedVersion(UpdateKit.NewVersion);

        Assert.Equal("update:VersionSchonGescheitert", _kit.Checker().PreCheck(_kit.ManifestFile(), _kit.Approval()).Rejection);
    }

    [Fact]
    public void OhneVertrauensliste_WirdNichtsAngenommen()
    {
        var checker = new UpdateChecker(() => null, () => _kit.Device, _kit.State, new FreshnessVerifier(_kit.Clock, TimeSpan.FromSeconds(60)), _kit.Audit, _kit.Keys);

        Assert.Equal("trust:KeineVertrauensliste", checker.PreCheck(_kit.ManifestFile(), _kit.Approval()).Rejection);
    }

    [Fact]
    public void Paket_VeraendertOderZuKurz_WirdAbgelehnt()
    {
        var checker = _kit.Checker();
        var pre = checker.PreCheck(_kit.ManifestFile(), _kit.Approval());

        Assert.Null(checker.CheckPackage(pre, new MemoryStream(_kit.Package)));

        var changed = (byte[])_kit.Package.Clone();
        changed[1000] ^= 1;
        Assert.Equal("paket:PaketVeraendert", checker.CheckPackage(pre, new MemoryStream(changed)));
        Assert.Equal("paket:PaketVeraendert", checker.CheckPackage(pre, new MemoryStream(_kit.Package[..^1])));
    }

    [Fact]
    public void Aktualitaet_AlleSchritteZusammen()
    {
        var checker = _kit.Checker();
        var json = _kit.ApprovalJson();
        var pre = checker.PreCheck(_kit.ManifestFile(), _kit.Approval(json));
        var challenge = checker.IssueChallenge();

        Assert.Null(checker.VerifyFreshness(challenge, _kit.Answer(challenge.Value, json), pre));

        var second = checker.IssueChallenge();
        Assert.StartsWith("aktualitaet:", checker.VerifyFreshness(second, _kit.Answer(challenge.Value, json), pre));
    }
}
