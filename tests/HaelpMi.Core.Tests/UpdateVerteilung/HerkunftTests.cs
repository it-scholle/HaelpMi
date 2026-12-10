using System.Text;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Name des Admin-PCs und Uhrzeit sind Teil der signierten Freigabe (Freigabe, Stopp, Neubestätigung) und des automatischen Anhaltens.</summary>
public sealed class HerkunftTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _admin;
    private readonly ApprovedPackage _package;

    public HerkunftTests()
    {
        _admin = _kit.AdminNode("PC-0815");
        var files = _kit.PackageFiles("1.0.1");
        _package = files.Approved;
        Assert.True(_admin.Packages.Import(files.ManifestFile, files.PackageFile).Success);
        _admin.InstalledVersion = "1.0.1";
    }

    public void Dispose() => _kit.Dispose();

    private IssueResult IssueAll() => _admin.Issuer!.Issue(_admin.AllRequest(_package));

    [Fact]
    public void Freigabe_TraegtNamenUndUhrzeitDesAdminPcs()
    {
        var before = _kit.Clock.GetUtcNow();

        Assert.True(IssueAll().Success);

        var approval = _admin.Approvals.Current()!.Approval;
        Assert.Equal("PC-0815", approval.IssuedBy);
        Assert.Equal(before, approval.IssuedAt);
    }

    [Fact]
    public void AnderePcsLesenDieAngabenAusDerSignierten_Freigabe()
    {
        var envelope = IssueAll().Envelope!;
        var other = _kit.UserNode();

        Assert.True(other.Approvals.Offer(envelope).Ok);

        Assert.Equal("PC-0815", other.Approvals.Current()!.Approval.IssuedBy);
    }

    [Fact]
    public void Stopp_TraegtNamenUndUhrzeitDesStoppenden_NichtDesFreigebenden()
    {
        IssueAll();
        var second = _kit.AdminNode("PC-0922");
        second.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        _kit.Clock.Advance(TimeSpan.FromMinutes(20));

        Assert.True(second.Issuer!.Stop().Success);

        var stopped = second.Approvals.Current()!.Approval;
        Assert.True(stopped.Stopped);
        Assert.Equal("PC-0922", stopped.IssuedBy);
        Assert.Equal(_kit.Clock.GetUtcNow(), stopped.IssuedAt);
    }

    [Fact]
    public void Neubestaetigung_TraegtNamenUndUhrzeitDesBestaetigenden()
    {
        IssueAll();
        _kit.Clock.Advance(TimeSpan.FromHours(2));
        _admin.InstalledListBytes = _kit.Trust.ListeBytes(nummer: 2, epoche: 2);

        Assert.True(_admin.Issuer!.Resign().Success);

        var approval = _admin.Approvals.Current()!.Approval;
        Assert.Equal(2, approval.Epoch);
        Assert.Equal(_kit.Clock.GetUtcNow(), approval.IssuedAt);
    }

    [Fact]
    public void LangerOderVerdrehterRechnername_WirdVomAusstellerBereinigt()
    {
        var node = _kit.AdminNode();
        var issuer = new ApprovalIssuer(
            new UmschlagErsteller(_kit.Trust.Anker, node.AdminKey!), () => node.AdminKey!.Ausweis, node.TrustSync.CurrentList, node.Approvals,
            () => "1.0.1", node.Audit, () => "  PC\r\n" + new string('x', 200), _kit.Clock);

        Assert.True(issuer.Issue(node.AllRequest(_package)).Success);

        var name = node.Approvals.Current()!.Approval.IssuedBy!;
        Assert.Equal(UpdateApproval.MaxIssuerNameLength, name.Length);
        Assert.StartsWith("PCxxx", name, StringComparison.Ordinal);
    }

    [Fact]
    public void RechnernameMitUmkehrZeichen_WirdVomAusstellerBereinigt()
    {
        var node = _kit.AdminNode();
        var issuer = new ApprovalIssuer(
            new UmschlagErsteller(_kit.Trust.Anker, node.AdminKey!), () => node.AdminKey!.Ausweis, node.TrustSync.CurrentList, node.Approvals,
            () => "1.0.1", node.Audit, () => "PC\u202E-7\u200B", _kit.Clock);

        Assert.True(issuer.Issue(node.AllRequest(_package)).Success);

        Assert.Equal("PC-7", node.Approvals.Current()!.Approval.IssuedBy);
    }

    [Fact]
    public void LeererRechnername_ErsetztDerAusstellerDurchEinFragezeichen()
    {
        var node = _kit.AdminNode();
        var issuer = new ApprovalIssuer(
            new UmschlagErsteller(_kit.Trust.Anker, node.AdminKey!), () => node.AdminKey!.Ausweis, node.TrustSync.CurrentList, node.Approvals,
            () => "1.0.1", node.Audit, () => "", _kit.Clock);

        Assert.True(issuer.Issue(node.AllRequest(_package)).Success);

        Assert.Equal("?", node.Approvals.Current()!.Approval.IssuedBy);
    }

    [Theory]
    [InlineData("PC\nFALSCH")]
    [InlineData("PC\u202Egnirts")]
    [InlineData("PC\u200B1")]
    [InlineData("PC\u2028X")]
    [InlineData(" PC")]
    [InlineData("")]
    public void UngueltigerName_LehntDiePruefungAb(string name)
    {
        var content = ApprovalContent.Serialize(ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck], name, _kit.Clock.GetUtcNow());

        Assert.False(UpdateApproval.Parse(content).Gueltig);
    }

    [Fact]
    public void ZuLangerName_LehntDiePruefungAb()
    {
        var content = ApprovalContent.Serialize(
            ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck], new string('a', UpdateApproval.MaxIssuerNameLength + 1), _kit.Clock.GetUtcNow());

        Assert.False(UpdateApproval.Parse(content).Gueltig);
    }

    [Fact]
    public void FreigabeOhneAngaben_BleibtLesbar_DieAnzeigeWeissDannNichts()
    {
        var content = ApprovalContent.Serialize(ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck]);

        var parsed = UpdateApproval.Parse(content);

        Assert.True(parsed.Gueltig);
        Assert.Null(parsed.Wert!.IssuedBy);
        Assert.Null(parsed.Wert.IssuedAt);
    }

    [Fact]
    public void AlterPc_IgnoriertDieNeuenFelder_DieFreigabeBleibtGueltig()
    {
        var content = Encoding.UTF8.GetString(ApprovalContent.Serialize(
            ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck], "PC-1", _kit.Clock.GetUtcNow()));
        var withoutNewFields = System.Text.Json.Nodes.JsonNode.Parse(content)!.AsObject();
        withoutNewFields.Remove("issuedBy");
        withoutNewFields.Remove("issuedAt");

        Assert.True(UpdateApproval.Parse(Encoding.UTF8.GetBytes(withoutNewFields.ToJsonString())).Gueltig);
        Assert.True(content.Contains("issuedBy", StringComparison.Ordinal));
    }

    [Fact]
    public void ZukuenftigeUnbekannteFelder_WerdenIgnoriert_NurPflichtangabenLehnenAb()
    {
        var obj = System.Text.Json.Nodes.JsonNode.Parse(Encoding.UTF8.GetString(ApprovalContent.Serialize(
            ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck], "PC-1", _kit.Clock.GetUtcNow())))!.AsObject();
        obj["irgendwasNeues"] = "x";

        Assert.True(UpdateApproval.Parse(Encoding.UTF8.GetBytes(obj.ToJsonString())).Gueltig);
    }

    [Fact]
    public void NameImSignierenInhalt_LaesstSichNichtUnbemerktAendern()
    {
        var content = Encoding.UTF8.GetString(ApprovalContent.Serialize(
            ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck], "PC-0815", _kit.Clock.GetUtcNow()));
        var genuine = _kit.Trust.SigniereRoh(UmschlagArt.Freigabe, _admin.AdminKey!.Schluessel, _admin.AdminKey.Ausweis, content);
        var tampered = Replace(genuine, "PC-0815", "PC-9999");

        var other = _kit.UserNode();

        Assert.Equal(genuine.Length, tampered.Length);
        Assert.False(other.Approvals.Offer(tampered).Ok);
        Assert.Null(other.Approvals.Current());
        Assert.True(other.Approvals.Offer(genuine).Ok);
    }

    [Fact]
    public void UhrzeitImSignierenInhalt_LaesstSichNichtUnbemerktAendern()
    {
        var at = new DateTimeOffset(2026, 12, 8, 11, 50, 0, TimeSpan.Zero);
        var content = Encoding.UTF8.GetString(ApprovalContent.Serialize(
            ApprovalScope.AllDevices, null, [_package], 1, 1, false, [_admin.Device.Fingerabdruck], "PC-0815", at));
        var genuine = _kit.Trust.SigniereRoh(UmschlagArt.Freigabe, _admin.AdminKey!.Schluessel, _admin.AdminKey.Ausweis, content);
        var tampered = Replace(genuine, "11:50:00", "11:55:00");

        var other = _kit.UserNode();

        Assert.False(other.Approvals.Offer(tampered).Ok);
    }

    [Fact]
    public void AutomatischesAnhalten_MerktZeitpunktUndAnzahl()
    {
        IssueAll();
        var approval = _admin.Approvals.Current()!.Approval;
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));

        _admin.Halt.Halt(approval, "1.0.1", 3);

        var info = _admin.Halt.Info(approval)!;
        Assert.Equal("1.0.1", info.Version);
        Assert.Equal(3, info.FailedDevices);
        Assert.Equal(_kit.Clock.GetUtcNow(), info.At);
    }

    [Fact]
    public void KeinAnhalten_KeineInfo()
    {
        IssueAll();

        Assert.Null(_admin.Halt.Info(_admin.Approvals.Current()!.Approval));
    }

    /// <summary>Ersetzt Bytes im Umschlag, ohne ihn als Text zu behandeln (er enthält binäre Teile).</summary>
    private static byte[] Replace(byte[] envelope, string from, string to)
    {
        var needle = Encoding.UTF8.GetBytes(from);
        var index = envelope.AsSpan().IndexOf(needle);
        Assert.True(index >= 0, $"„{from}“ steht nicht im Umschlag.");
        var copy = (byte[])envelope.Clone();
        Encoding.UTF8.GetBytes(to).CopyTo(copy, index);
        return copy;
    }
}
