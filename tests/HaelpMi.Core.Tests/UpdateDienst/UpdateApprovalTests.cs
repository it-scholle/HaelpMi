using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>Freigabe durch einen Admin: Format, Unterzeichner, Geltungsbereich, Reihenfolge, Paketbindung.</summary>
public sealed class UpdateApprovalTests : IDisposable
{
    private readonly UpdateKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private Pruefergebnis<VerifiedApproval> Check(byte[] envelope, FreigabeStand? highest = null, Vertrauensliste? list = null) =>
        ApprovalChecker.Check(envelope, list ?? _kit.List, highest, _kit.Own.Id);

    [Fact]
    public void EchteFreigabe_ImGeltungsbereichAlle_WirdAngenommen()
    {
        var result = Check(_kit.Approval());

        Assert.True(result.Gueltig);
        Assert.Equal(1, result.Wert.Approval.Epoch);
        Assert.Equal(ApprovalScope.AllDevices, result.Wert.Approval.Scope);
    }

    [Fact]
    public void Freigabe_NurFuerDiesenPc_GiltAufDiesemPc_NichtAufEinemAnderen()
    {
        var json = _kit.ApprovalJson(scope: "device", deviceId: _kit.Own.Id);
        Assert.True(Check(_kit.Approval(json)).Gueltig);

        var other = _kit.ApprovalJson(scope: "device", deviceId: Guid.NewGuid());
        Assert.Equal(Ablehnungsgrund.GeltungsbereichFremd, Check(_kit.Approval(other)).Grund);
    }

    [Fact]
    public void UserAusweis_KannNichtFreigeben()
    {
        // Der Ersteller verweigert es schon beim Signieren; ein Angreifer baut den Umschlag selbst.
        var raw = _kit.Trust.SigniereRoh(UmschlagArt.Freigabe, _kit.Own.Schluessel, _kit.Own.Ausweis, _kit.ApprovalJson());
        Assert.Equal(Ablehnungsgrund.FalscheRolle, Check(raw).Grund);
    }

    [Fact]
    public void GesperrterAdminAusweis_WirdAbgelehnt()
    {
        var list = _kit.Trust.Liste(nummer: 2, ausweise: [_kit.AdminKey.Fingerabdruck]);

        Assert.Equal(Ablehnungsgrund.AusweisGesperrt, Check(_kit.Approval(), list: list).Grund);
    }

    [Fact]
    public void FremdeKundengruppe_WirdAbgelehnt()
    {
        var other = new VertrauenTestUmgebung();
        var device = other.Geraet(HaelpMi.Core.Models.Role.Admin);
        var envelope = other.Signiere(UmschlagArt.Freigabe, device, _kit.ApprovalJson());

        Assert.False(Check(envelope).Gueltig);
    }

    [Theory]
    [InlineData(1, 5, false, false)]
    [InlineData(1, 4, false, true)]
    [InlineData(1, 6, false, false)]
    public void Reihenfolge_NiedrigereNummerIstEinReplay_GleicheNummerNochEinmalErlaubt(long epoch, long number, bool stopped, bool expectedOld)
    {
        var json = _kit.ApprovalJson(epoch: epoch, number: number, stopped: stopped);
        var result = Check(_kit.Approval(json), new FreigabeStand(1, 5, false));

        Assert.Equal(!expectedOld, result.Gueltig);
        if (expectedOld)
        {
            Assert.Equal(Ablehnungsgrund.Veraltet, result.Grund);
        }
    }

    [Fact]
    public void GleicheNummer_ZweiMal_WirdBeideMalAngenommen()
    {
        var envelope = _kit.Approval();
        Assert.True(Check(envelope, new FreigabeStand(1, 1, false)).Gueltig);
    }

    [Fact]
    public void EpocheAusserhalbDerVertrauensliste_WirdAbgelehnt()
    {
        Assert.Equal(Ablehnungsgrund.EpocheZuHoch, Check(_kit.Approval(_kit.ApprovalJson(epoch: 2))).Grund);

        var list = _kit.Trust.Liste(nummer: 2, epoche: 2);
        Assert.Equal(Ablehnungsgrund.EpocheVeraltet, Check(_kit.Approval(), list: list).Grund);
    }

    [Fact]
    public void GestoppteFreigabe_BestehtDiePruefung_DamitDerStoppUebernommenWerdenKann()
    {
        var result = Check(_kit.Approval(_kit.ApprovalJson(number: 2, stopped: true)), new FreigabeStand(1, 1, false));

        Assert.True(result.Gueltig);
        Assert.True(result.Wert.Approval.Stopped);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"scope\":\"all\"}")]
    public void KaputterInhalt_WirdAbgelehnt(string json) =>
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Check(_kit.Trust.Signiere(UmschlagArt.Freigabe, _kit.AdminKey, json)).Grund);

    [Fact]
    public void UnbekanntePflichtangabe_WirdAbgelehnt() =>
        Assert.Equal(Ablehnungsgrund.UnbekanntePflichtangabe, Check(_kit.Approval(_kit.ApprovalJson(required: ["neu"]))).Grund);

    [Fact]
    public void ScopeDeviceOhneGeraeteId_UndAlleMitGeraeteId_SindUngueltig()
    {
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Check(_kit.Approval(_kit.ApprovalJson(scope: "device"))).Grund);
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Check(_kit.Approval(_kit.ApprovalJson(scope: "all", deviceId: Guid.NewGuid()))).Grund);
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Check(_kit.Approval(_kit.ApprovalJson(scope: "everyone"))).Grund);
    }

    [Fact]
    public void KeineVerteiler_IstUngueltig() =>
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Check(_kit.Approval(_kit.ApprovalJson(distributors: []))).Grund);

    [Theory]
    [InlineData("1.0")]
    [InlineData("1.0.1.2")]
    [InlineData("..\\..\\x")]
    [InlineData("1.0.a")]
    [InlineData("")]
    public void VersionMitPfadzeichen_WirdNieAkzeptiert(string version)
    {
        Assert.False(UpdateApproval.IsVersion(version));
        var json = _kit.ApprovalJson().Replace("\"" + UpdateKit.NewVersion + "\"", System.Text.Json.JsonSerializer.Serialize(version));
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Check(_kit.Approval(json)).Grund);
    }

    [Fact]
    public void Paketbindung_VersionUndBeideHashesMuessenPassen()
    {
        var manifest = _kit.Manifest();
        var file = _kit.ManifestFile(manifest);
        var approval = Check(_kit.Approval(_kit.ApprovalJson(manifest, file))).Wert;

        Assert.Null(ApprovalChecker.CheckPackage(approval, manifest, file));

        var otherVersion = _kit.Manifest(version: "1.0.2");
        Assert.Equal(Ablehnungsgrund.PaketNichtFreigegeben, ApprovalChecker.CheckPackage(approval, otherVersion, _kit.ManifestFile(otherVersion)));

        var otherPackage = _kit.Manifest(package: [.. _kit.Package.Reverse()]);
        Assert.Equal(Ablehnungsgrund.PaketNichtFreigegeben, ApprovalChecker.CheckPackage(approval, otherPackage, file));

        var changedFile = (byte[])file.Clone();
        changedFile[^1] ^= 1;
        Assert.Equal(Ablehnungsgrund.PaketNichtFreigegeben, ApprovalChecker.CheckPackage(approval, manifest, changedFile));
    }

    [Fact]
    public void JedesByteDesUmschlags_KippenLaesstDiePruefungFehlschlagen()
    {
        var envelope = _kit.Approval();
        for (var i = 0; i < envelope.Length; i += 7)
        {
            var changed = (byte[])envelope.Clone();
            changed[i] ^= 0x01;
            Assert.False(Check(changed).Gueltig, $"Byte {i}");
        }
    }
}
