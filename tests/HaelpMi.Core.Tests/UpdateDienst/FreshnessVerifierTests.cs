using System.Security.Cryptography;
using System.Text;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>Aktualitätsprüfung mit Challenge: einmalig, kurz, nur von einem in der Freigabe genannten Admin-PC.</summary>
public sealed class FreshnessVerifierTests : IDisposable
{
    private readonly UpdateKit _kit = new();
    private readonly string _json;
    private readonly VerifiedApproval _approval;
    private readonly FreshnessVerifier _verifier;

    public FreshnessVerifierTests()
    {
        _json = _kit.ApprovalJson();
        _approval = ApprovalChecker.Check(_kit.Approval(_json), _kit.List, null, _kit.Own.Id).Wert!;
        _verifier = new FreshnessVerifier(_kit.Clock, TimeSpan.FromSeconds(60));
    }

    public void Dispose() => _kit.Dispose();

    private Ablehnungsgrund? Verify(FreshnessChallenge challenge, byte[] answer, Guid? requester = null) =>
        _verifier.Verify(challenge, answer, _approval, requester ?? _kit.Own.Id, _kit.List);

    [Fact]
    public void AntwortDesAdminPcs_ZurChallenge_WirdAngenommen()
    {
        var challenge = _verifier.Issue();

        Assert.Null(Verify(challenge, _kit.Answer(challenge.Value, _json)));
    }

    [Fact]
    public void Challenge_GiltNurEinmal_AuchNachEinerAblehnung()
    {
        var challenge = _verifier.Issue();
        Assert.NotNull(Verify(challenge, _kit.Answer([1, 2, 3], _json)));

        // Gegenprobe: Dieselbe Antwort, die zuerst gewirkt hätte, wirkt jetzt nicht mehr.
        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(challenge.Value, _json)));
    }

    [Fact]
    public void Challenge_WirdNachAblaufAbgelehnt()
    {
        var challenge = _verifier.Issue();
        _kit.Clock.Advance(TimeSpan.FromSeconds(61));

        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(challenge.Value, _json)));
    }

    [Fact]
    public void AntwortZurAnderenChallenge_WirdAbgelehnt()
    {
        var challenge = _verifier.Issue();
        var other = _verifier.Issue();

        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(other.Value, _json)));
    }

    [Fact]
    public void Antwort_FuerEinAnderesGeraet_WirdAbgelehnt()
    {
        var challenge = _verifier.Issue();

        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(challenge.Value, _json, requester: Guid.NewGuid())));
    }

    [Fact]
    public void Antwort_ZuAndererFreigabeOderNummer_WirdAbgelehnt()
    {
        var challenge = _verifier.Issue();
        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(challenge.Value, _json, number: 2)));

        challenge = _verifier.Issue();
        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(challenge.Value, _json, epoch: 2)));

        challenge = _verifier.Issue();
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("{}")));
        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(challenge.Value, _json, approvalHash: hash)));
    }

    [Fact]
    public void Antwort_VonEinemGeraetDasNichtVerteilerIst_WirdAbgelehnt()
    {
        var challenge = _verifier.Issue();
        var stranger = _kit.Trust.Geraet(HaelpMi.Core.Models.Role.User);

        Assert.Equal(Ablehnungsgrund.KeinVerteiler, Verify(challenge, _kit.Answer(challenge.Value, _json, signer: stranger)));
    }

    [Fact]
    public void Antwort_MitAdminSchluesselSigniert_WirdAbgelehnt()
    {
        // Der Admin-Schlüssel unterschreibt nur, was der Admin ausdrücklich bestätigt; Antworten gehören dem Geräteschlüssel.
        var challenge = _verifier.Issue();
        var raw = _kit.Trust.SigniereRoh(
            UmschlagArt.Aktualitaetsantwort, _kit.AdminKey.Schluessel, _kit.AdminKey.Ausweis, "{}");

        Assert.Equal(Ablehnungsgrund.FalscheRolle, Verify(challenge, raw));
    }

    [Fact]
    public void AlteFreigabeUndStoppDesAdmins_Aktualitaet_WirdVonDerNummerErzwungen()
    {
        // Der Admin-PC kennt schon Nummer 2 (Stopp) und antwortet deshalb mit Nummer 2; eine aufgezeichnete Freigabe Nummer 1 scheitert.
        var challenge = _verifier.Issue();

        Assert.Equal(Ablehnungsgrund.AktualitaetFehlt, Verify(challenge, _kit.Answer(challenge.Value, _json, number: 2)));
    }
}
