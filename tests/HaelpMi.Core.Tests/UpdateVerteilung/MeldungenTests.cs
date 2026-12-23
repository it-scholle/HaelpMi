using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Signierte Update-Meldungen: Absender, Wiederholung, Bestätigung, Überprüfung beim Laden.</summary>
public sealed class MeldungenTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _admin;
    private readonly Node _user;

    public MeldungenTests()
    {
        _admin = _kit.AdminNode();
        _user = _kit.UserNode();
    }

    public void Dispose() => _kit.Dispose();

    [Theory]
    [InlineData("1.0.5", "1.0.6", "1.0.6")]
    [InlineData("1.0.5", null, "1.0.5")]
    [InlineData(null, null, null)]
    public void Geraeteansicht_ZeigtDieZuletztGespeicherteVersion(string? zuerst, string? dann, string? erwartet)
    {
        var devices = new List<DeviceEntry>();
        var id = Guid.NewGuid();
        var info = new DeviceUpsertInfo("PC-1", "u", "Büro", "1", Role.User, false, "192.0.2.1", 1, null, ProgramVersion: zuerst);
        DeviceStore.Upsert(devices, id, info, DateTimeOffset.UtcNow);
        DeviceStore.Upsert(devices, id, info with { ProgramVersion = dann }, DateTimeOffset.UtcNow);

        Assert.Equal(erwartet, DeviceView.Aus(devices[0], confirmed: true, online: true).ProgramVersion);
    }

    private UpdateReport Report(Node node, long sequence = 1, bool success = true, string version = "1.0.1") =>
        new(node.Id, version, success, success ? "OK" : "SelbsttestFehlgeschlagen", sequence, 1, 1);

    [Fact]
    public void MeldungDesGeraets_WirdAngenommen_UndAlsBestaetigtGefuehrt()
    {
        var result = _admin.Reports.Accept(_user.ReportSigner.Sign(Report(_user))!);

        Assert.Equal(ReportOutcome.Accepted, result.Outcome);
        Assert.True(_admin.Reports.For(_user.Id)!.Confirmed);
    }

    [Fact]
    public void MeldungVonNichtBestaetigtemGeraet_WirdGefuehrt_ZaehltAberNicht()
    {
        _kit.Confirmed.All = false;

        _admin.Reports.Accept(_user.ReportSigner.Sign(Report(_user))!);

        Assert.False(_admin.Reports.For(_user.Id)!.Confirmed);
    }

    [Fact]
    public void MeldungImNamenEinesAnderenGeraets_WirdAbgelehnt()
    {
        var forged = _user.ReportSigner.Sign(Report(_admin));

        Assert.Equal(ReportOutcome.WrongSender, _admin.Reports.Accept(forged!).Outcome);

        // Gegenprobe: Dieselbe Meldung vom richtigen Absender wirkt.
        Assert.Equal(ReportOutcome.Accepted, _admin.Reports.Accept(_admin.ReportSigner.Sign(Report(_admin))!).Outcome);
    }

    [Fact]
    public void WiederholteOderAlteMeldung_WirdAlsReplayAbgelehnt()
    {
        var first = _user.ReportSigner.Sign(Report(_user, sequence: 1, success: false))!;
        var second = _user.ReportSigner.Sign(Report(_user, sequence: 2, success: true))!;

        Assert.Equal(ReportOutcome.Accepted, _admin.Reports.Accept(first).Outcome);
        Assert.Equal(ReportOutcome.Accepted, _admin.Reports.Accept(second).Outcome);
        Assert.Equal(ReportOutcome.Replay, _admin.Reports.Accept(first).Outcome);
        Assert.True(_admin.Reports.For(_user.Id)!.Report.Success);
    }

    [Fact]
    public void MeldungMitAdminAusweis_WirdAbgelehnt()
    {
        var content = Report(_admin).Serialize();
        var forged = _kit.Trust.SigniereRoh(
            UmschlagArt.Updatemeldung, _admin.AdminKey!.Schluessel, _admin.AdminKey.Ausweis, System.Text.Encoding.UTF8.GetString(content));

        Assert.Equal(Ablehnungsgrund.FalscheRolle, _user.Reports.Accept(forged).Reason);
    }

    [Fact]
    public void MeldungDesGesperrtenGeraets_WirdAbgelehnt()
    {
        var envelope = _user.ReportSigner.Sign(Report(_user))!;
        _admin.InstalledListBytes = _kit.Trust.ListeBytes(nummer: 2, epoche: 1, ausweise: [_user.Device.Fingerabdruck]);

        Assert.Equal(Ablehnungsgrund.AusweisGesperrt, _admin.Reports.Accept(envelope).Reason);
    }

    [Fact]
    public void BeimLaden_WirdJedeMeldungNeuGeprueft()
    {
        _admin.Reports.Accept(_user.ReportSigner.Sign(Report(_user))!);
        var file = Path.Combine(_admin.Dir, "meldungen.json");
        var text = File.ReadAllText(file);
        var start = text.IndexOf('"', text.IndexOf("Envelopes", StringComparison.Ordinal) + 12) + 1;
        File.WriteAllText(file, text.Remove(start + 60, 4).Insert(start + 60, "AAAA"));

        var reloaded = new ReportBook(file, _admin.TrustSync.CurrentList, _kit.Confirmed);

        Assert.Empty(reloaded.Reports());
    }

    [Fact]
    public void Gegenprobe_UnveraenderteDatei_LaedtDieMeldung()
    {
        _admin.Reports.Accept(_user.ReportSigner.Sign(Report(_user))!);

        var reloaded = new ReportBook(Path.Combine(_admin.Dir, "meldungen.json"), _admin.TrustSync.CurrentList, _kit.Confirmed);

        Assert.Single(reloaded.Reports());
    }

    [Fact]
    public void ParseVonMeldungsInhalt_LehntUnsinnAb()
    {
        Assert.Null(UpdateReport.Parse("{}"u8));
        Assert.Null(UpdateReport.Parse(new UpdateReport(Guid.NewGuid(), "1.0", true, "OK", 1, 1, 1).Serialize()));
        Assert.Null(UpdateReport.Parse(new UpdateReport(Guid.NewGuid(), "1.0.1", true, "SelbsttestFehlgeschlagen", 1, 1, 1).Serialize()));
        Assert.Null(UpdateReport.Parse(new UpdateReport(Guid.NewGuid(), "1.0.1", false, "OK", 1, 1, 1).Serialize()));
        Assert.Null(UpdateReport.Parse(new UpdateReport(Guid.Empty, "1.0.1", true, "OK", 1, 1, 1).Serialize()));
        Assert.NotNull(UpdateReport.Parse(new UpdateReport(Guid.NewGuid(), "1.0.1", true, "OK", 1, 1, 1).Serialize()));
    }

    [Fact]
    public void UebersichtJeGeraet_ZeigtZustandUndLoesungswegOhneTechnik()
    {
        var ok = Guid.NewGuid();
        var failed = Guid.NewGuid();
        var waiting = Guid.NewGuid();
        var approval = ApprovalFor("1.0.1");
        var reports = new[]
        {
            new CountedReport(new UpdateReport(ok, "1.0.1", true, "OK", 1, 1, 1), true),
            new CountedReport(new UpdateReport(failed, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1), true),
        };
        var devices = new[]
        {
            new DeviceView(ok, "PC-1", "Büro 1", "0.48.28", true, true),
            new DeviceView(failed, "PC-2", "Büro 2", "0.48.28", true, true),
            new DeviceView(waiting, "PC-3", "Büro 3", "0.48.28", true, false),
        };

        var rows = UpdateOverview.Build(approval, devices, reports);

        Assert.Equal(DeviceUpdateState.Current, rows[0].State);
        Assert.Equal(DeviceUpdateState.Failed, rows[1].State);
        Assert.Contains("Alarm funktioniert", rows[1].Advice!.Summary);
        Assert.DoesNotContain("Selbsttest", rows[1].Advice!.Summary + rows[1].Advice!.WhatToDo);
        Assert.Equal(DeviceUpdateState.Pending, rows[2].State);
    }

    [Fact]
    public void AnnounceMitZielversionOhneBericht_IstNichtAktuell()
    {
        var id = Guid.NewGuid();
        var approval = ApprovalFor("1.0.1");

        var rows = UpdateOverview.Build(approval, [new DeviceView(id, "PC-1", "Büro 1", "1.0.1", true, true)], []);

        Assert.Equal(DeviceUpdateState.AwaitingReport, rows[0].State);
    }

    [Fact]
    public void FehlerberichtGewinntGegenAnnounceMitZielversion()
    {
        var id = Guid.NewGuid();
        var reports = new[] { new CountedReport(new UpdateReport(id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1), true) };

        var rows = UpdateOverview.Build(ApprovalFor("1.0.1"), [new DeviceView(id, "PC-1", "Büro 1", "1.0.1", true, true)], reports);

        Assert.Equal(DeviceUpdateState.Failed, rows[0].State);
    }

    [Fact]
    public void EigenerPcMitInstallierterZielversion_IstAktuellOhneBericht()
    {
        var rows = UpdateOverview.Build(ApprovalFor("1.0.1"), [new DeviceView(Guid.NewGuid(), "PC", "R", "1.0.1", true, true, VersionTrusted: true)], []);

        Assert.Equal(DeviceUpdateState.Current, rows[0].State);
    }

    [Fact]
    public void UebersichtOhneFreigabeFuerAlle_ZeigtKeinenUpdateStand()
    {
        var rows = UpdateOverview.Build(null, [new DeviceView(Guid.NewGuid(), "PC", "R", "0.48.28", true, true)], []);

        Assert.Equal(DeviceUpdateState.NoRelease, rows[0].State);
    }

    [Theory]
    [InlineData("SelbsttestFehlgeschlagen")]
    [InlineData("InstallerExit5")]
    [InlineData("PaketVeraendert")]
    [InlineData("InstallationUnterbrochen")]
    [InlineData("IrgendwasNeues")]
    public void JederFehlercode_HatEinenLoesungswegImEinfachenDeutsch(string code)
    {
        var advice = UpdateFailureAdvice.For(code);

        Assert.False(string.IsNullOrWhiteSpace(advice.Summary));
        Assert.False(string.IsNullOrWhiteSpace(advice.WhatToDo));
    }

    private UpdateService.UpdateApproval ApprovalFor(string version)
    {
        var content = ApprovalContent.Serialize(
            UpdateService.ApprovalScope.AllDevices, null, [new UpdateService.ApprovedPackage(version, new string('a', 64), new string('b', 64))], 1, 1, false,
            [_admin.Device.Fingerabdruck]);
        return UpdateService.UpdateApproval.Parse(content).Wert!;
    }
}
