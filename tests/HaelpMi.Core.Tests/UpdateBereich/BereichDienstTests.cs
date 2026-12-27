using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Der Dienst hinter dem Reiter „Updates“: Schrittfolge, Einlesen, Freigeben, Anhalten, Neu freigeben.</summary>
public sealed class BereichDienstTests : IDisposable
{
    private readonly BereichKit _k = new();

    public void Dispose() => _k.Dispose();

    private async Task Import(string version = "1.0.1")
    {
        var (manifest, package) = _k.Files(version);
        var reply = await _k.Send(UpdateAreaAction.ImportFiles, manifest, package);
        Assert.Equal(UpdateAreaCode.Ok, reply.Code);
    }

    [Fact]
    public async Task OhneEingelesenesUpdate_IstDieAufgabeDasEinlesen()
    {
        var s = await _k.Snapshot();

        Assert.Equal(UpdateTask.ReadFiles, s.Task);
        Assert.Empty(s.Imported);
    }

    [Fact]
    public async Task NachDemEinlesen_IstDieAufgabeNurDiesenPcZuAktualisieren()
    {
        await Import();

        var s = await _k.Snapshot();

        Assert.Equal(UpdateTask.UpdateThisPc, s.Task);
        Assert.Equal("1.0.1", s.NewestImported);
    }

    [Fact]
    public async Task DieseSchritteBeginnenAmEigenenPcUndErstDanachFuerAlle()
    {
        await Import();
        var thisPc = await _k.Send(UpdateAreaAction.ApproveThisPc);
        Assert.Equal(UpdateAreaCode.Ok, thisPc.Code);
        Assert.Equal(["1.0.1"], _k.Started);
        Assert.Equal(1, _k.Announced);
        Assert.False((await _k.Snapshot()).Release!.AllDevices);

        _k.Admin.InstalledVersion = "1.0.1";
        Assert.Equal(UpdateTask.ApproveAll, (await _k.Snapshot()).Task);
        var all = await _k.Send(UpdateAreaAction.ApproveAll);

        Assert.Equal(UpdateAreaCode.Ok, all.Code);
        Assert.Equal(UpdateTask.Running, all.Snapshot!.Task);
        Assert.True(all.Snapshot.Release!.AllDevices);
        Assert.Equal("pc-admin", all.Snapshot.Release.IssuedBy);
        Assert.NotNull(all.Snapshot.Release.IssuedAt);
    }

    [Fact]
    public async Task FuerAlleFreigeben_GehtNichtSolangeDieserPcDasUpdateNichtBetreibt()
    {
        await Import();

        var reply = await _k.Send(UpdateAreaAction.ApproveAll);

        Assert.Equal(UpdateAreaCode.OwnPcNotUpdated, reply.Code);
        Assert.Null(_k.Admin.Approvals.Current());
        Assert.Equal(0, _k.Announced);
    }

    [Fact]
    public async Task Anhalten_SigniertEineGestoppteFreigabeUndDieAufgabeWirdWiederDasEinlesenOderAktualisieren()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        await _k.Send(UpdateAreaAction.ApproveAll);

        var stop = await _k.Send(UpdateAreaAction.Stop);

        Assert.Equal(UpdateAreaCode.Ok, stop.Code);
        Assert.True(stop.Snapshot!.Release!.Stopped);
        Assert.Equal(UpdateTask.ApproveAll, stop.Snapshot.Task);
    }

    [Fact]
    public async Task Anhalten_OhneFreigabe_IstNichtsZuTun()
    {
        var reply = await _k.Send(UpdateAreaAction.Stop);

        Assert.Equal(UpdateAreaCode.NothingToDo, reply.Code);
    }

    [Fact]
    public async Task VonSelbstAngehalten_ZeigtDieAufgabeZumBestaetigenMitUhrzeit()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        await _k.Send(UpdateAreaAction.ApproveAll);
        var approval = _k.Admin.Approvals.Current()!.Approval;
        _k.Admin.Halt.Halt(approval, "1.0.1", 3);

        var s = await _k.Snapshot();

        Assert.Equal(UpdateTask.AutoHalted, s.Task);
        Assert.Equal(3, s.AutoHalt!.FailedDevices);
        var confirm = await _k.Send(UpdateAreaAction.Stop);
        Assert.Equal(UpdateAreaCode.Ok, confirm.Code);
        Assert.Null(confirm.Snapshot!.AutoHalt);
    }

    [Fact]
    public async Task NachNeuerSicherheitsliste_VerlangtDieAufgabeDieErneuteFreigabe()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        await _k.Send(UpdateAreaAction.ApproveAll);
        var newer = _k.Kit.Trust.ListeBytes(nummer: 2, epoche: 2);
        var file = Path.Combine(_k.Kit.Directory, "sicherheitsliste.bin");
        await File.WriteAllBytesAsync(file, newer);

        var check = await _k.Send(UpdateAreaAction.CheckTrustList, trustList: file);
        Assert.Equal(UpdateAreaCode.Ok, check.Code);
        Assert.Equal(2, check.TrustNumber);
        Assert.Equal(1, check.PreviousTrustNumber);
        var accept = await _k.Send(UpdateAreaAction.AcceptTrustList, trustList: file);

        Assert.Equal(UpdateAreaCode.Ok, accept.Code);
        Assert.Equal(UpdateTask.Resign, accept.Snapshot!.Task);
        var resign = await _k.Send(UpdateAreaAction.Resign);
        Assert.Equal(UpdateAreaCode.Ok, resign.Code);
        Assert.Equal(UpdateTask.Running, resign.Snapshot!.Task);
        Assert.Equal(2, resign.Snapshot.Release!.Epoch);
    }

    [Fact]
    public async Task EineAeltereSicherheitsliste_WirdAbgelehntUndNichtUebernommen()
    {
        var newer = Path.Combine(_k.Kit.Directory, "neu.bin");
        await File.WriteAllBytesAsync(newer, _k.Kit.Trust.ListeBytes(nummer: 3, epoche: 1));
        Assert.Equal(UpdateAreaCode.Ok, (await _k.Send(UpdateAreaAction.AcceptTrustList, trustList: newer)).Code);
        var older = Path.Combine(_k.Kit.Directory, "alt.bin");
        await File.WriteAllBytesAsync(older, _k.Kit.Trust.ListeBytes(nummer: 2, epoche: 1));

        var reply = await _k.Send(UpdateAreaAction.AcceptTrustList, trustList: older);

        Assert.Equal(UpdateAreaCode.TrustOld, reply.Code);
        Assert.Equal(3, (await _k.Snapshot()).TrustListNumber);
    }

    [Fact]
    public async Task EineZerstoerteSicherheitsliste_WirdAlsUngueltigAbgelehnt()
    {
        var file = Path.Combine(_k.Kit.Directory, "kaputt.bin");
        await File.WriteAllBytesAsync(file, [1, 2, 3, 4]);

        Assert.Equal(UpdateAreaCode.TrustInvalid, (await _k.Send(UpdateAreaAction.CheckTrustList, trustList: file)).Code);
        Assert.Equal(UpdateAreaCode.TrustInvalid, (await _k.Send(UpdateAreaAction.CheckTrustList, trustList: Path.Combine(_k.Kit.Directory, "fehlt.bin"))).Code);
    }

    [Fact]
    public async Task OhneAdminSchluessel_GibtEsNurEineAnzeige()
    {
        var kit = new BereichKit(canAdminister: false);
        using var _ = kit;
        var (manifest, package) = kit.Files("1.0.1");

        var s = await kit.Snapshot();
        var import = await kit.Send(UpdateAreaAction.ImportFiles, manifest, package);
        var all = await kit.Send(UpdateAreaAction.ApproveAll);

        Assert.Equal(UpdateTask.NoAdmin, s.Task);
        Assert.Equal(UpdateAreaCode.NoAdminKey, import.Code);
        Assert.Equal(UpdateAreaCode.NoAdminKey, all.Code);
        Assert.Empty(kit.Admin.Packages.Versions());
    }

    [Fact]
    public async Task EinNichtAdminPc_KannNichtsEinlesen()
    {
        using var kit = new BereichKit(isAdminPc: false);
        var (manifest, package) = kit.Files("1.0.1");

        Assert.Equal(UpdateAreaCode.NotAdmin, (await kit.Send(UpdateAreaAction.ImportFiles, manifest, package)).Code);
    }

    [Fact]
    public async Task EinePruefungOhneAbgleichMitAnderenAdminPcs_ZeigtDieAufgabeAbgleichen()
    {
        _k.Synced = false;

        Assert.Equal(UpdateTask.Syncing, (await _k.Snapshot()).Task);
    }

    [Fact]
    public async Task WaehrendDesAbgleichs_BleibtDasEinlesenMoeglich()
    {
        _k.Synced = false;

        var view = UpdateAreaView.Build(await _k.Snapshot());

        Assert.Equal("import", view.SecondaryButtonId);
        await Import();
    }

    [Fact]
    public async Task EinFehlgeschlagenesUpdateAufDiesemPc_VerlangtNeueDateien()
    {
        await Import();
        _k.Admin.FailedVersions.Add("1.0.1");

        var s = await _k.Snapshot();

        Assert.Equal(UpdateTask.ReadFiles, s.Task);
        Assert.Equal("1.0.1", s.OwnFailedVersion);
    }

    private async Task ReleaseToAll(string version = "1.0.1")
    {
        await Import(version);
        _k.Admin.InstalledVersion = version;
        Assert.Equal(UpdateAreaCode.Ok, (await _k.Send(UpdateAreaAction.ApproveAll)).Code);
    }

    [Fact]
    public async Task LaufendeVerteilung_ZeigtWeiterDieAufgabeAnhalten_UndErlaubtNeuesEinlesen()
    {
        await ReleaseToAll();

        var s = await _k.Snapshot();
        var view = UpdateAreaView.Build(s);

        Assert.Equal(UpdateTask.Running, s.Task);
        Assert.Equal("stop", view.ButtonId);
        Assert.Equal("import", view.SecondaryButtonId);
    }

    [Fact]
    public async Task NeuereVersionNachFuerAlleFreigeben_WirdAlsNeueAufgabeAngeboten()
    {
        await ReleaseToAll("1.0.0");

        await Import("1.0.1");
        var s = await _k.Snapshot();

        Assert.Equal("1.0.1", s.NewestImported);
        Assert.Equal(UpdateTask.UpdateThisPc, s.Task);
        Assert.Equal("this-pc", UpdateAreaView.Build(s).ButtonId);
    }

    [Fact]
    public async Task NeuereVersion_NachDemEigenenUpdate_FuehrtZuFuerAlleFreigeben()
    {
        await ReleaseToAll("1.0.0");
        await Import("1.0.1");
        Assert.Equal(UpdateAreaCode.Ok, (await _k.Send(UpdateAreaAction.ApproveThisPc)).Code);
        _k.Admin.InstalledVersion = "1.0.1";

        var s = await _k.Snapshot();

        Assert.Equal(UpdateTask.ApproveAll, s.Task);
        var all = await _k.Send(UpdateAreaAction.ApproveAll);
        Assert.Equal(UpdateTask.Running, all.Snapshot!.Task);
        Assert.Equal("1.0.1", all.Snapshot.Release!.Version);
    }

    [Fact]
    public async Task AngehalteneVerteilung_LaesstNeuesEinlesenZu()
    {
        await ReleaseToAll("1.0.0");
        await _k.Send(UpdateAreaAction.Stop);

        var view = UpdateAreaView.Build(await _k.Snapshot());
        Assert.Equal("import", view.SecondaryButtonId);

        await Import("1.0.1");
        Assert.Equal(UpdateTask.UpdateThisPc, (await _k.Snapshot()).Task);
    }

    [Fact]
    public async Task VonSelbstAngehalteneVerteilung_LaesstNeuesEinlesenZuUndWechseltDannDieAufgabe()
    {
        await ReleaseToAll("1.0.0");
        _k.Admin.Halt.Halt(_k.Admin.Approvals.Current()!.Approval, "1.0.0", 3);
        Assert.Equal("import", UpdateAreaView.Build(await _k.Snapshot()).SecondaryButtonId);

        await Import("1.0.1");

        Assert.Equal(UpdateTask.UpdateThisPc, (await _k.Snapshot()).Task);
    }

    [Fact]
    public async Task FehlgeschlagenesNeuesUpdate_VerlangtWiederNeueDateien()
    {
        await ReleaseToAll("1.0.0");
        await Import("1.0.1");
        _k.Admin.FailedVersions.Add("1.0.1");

        Assert.Equal(UpdateTask.ReadFiles, (await _k.Snapshot()).Task);
    }

    [Fact]
    public async Task OhneAdminRecht_GibtEsKeinenZusatzknopf()
    {
        await ReleaseToAll();
        var view = UpdateAreaView.Build((await _k.Snapshot()) with { CanAdminister = false, Task = UpdateTask.NoAdmin });

        Assert.Null(view.SecondaryButtonId);
    }

    // ------------------------------------------------------------------ Einlesen

    [Fact]
    public async Task Pruefen_NimmtNichtsAn_UndMeldetEineNoetigeZwischenversion()
    {
        _k.AddPc("PC-0922", "Büro 12", "0.48.0");
        var (manifest, package) = _k.Files("1.0.1", from: "0.48.20");

        var reply = await _k.Send(UpdateAreaAction.CheckFiles, manifest, package);

        Assert.Equal(UpdateAreaCode.Ok, reply.Code);
        Assert.Equal("1.0.1", reply.Version);
        Assert.Equal("0.48.20", reply.BridgeVersion);
        Assert.Empty(_k.Admin.Packages.Versions());
    }

    [Fact]
    public async Task ZweiVerschiedeneDateienFuerDieselbeVersion_WerdenNichtUeberschrieben()
    {
        await Import();
        var other = _k.Kit.PackageFiles("1.0.1", package: [9, 9, 9, 9]);

        var reply = await _k.Send(UpdateAreaAction.ImportFiles, other.ManifestFile, other.PackageFile);

        Assert.Equal(UpdateAreaCode.ImportDifferent, reply.Code);
    }

    [Fact]
    public async Task ZusammenpassendeDateienAberFalschesPaket_GebenImportMismatch()
    {
        var (manifest, _) = _k.Files("1.0.1");
        var wrong = Path.Combine(_k.Kit.Directory, "falsch.exe");
        await File.WriteAllBytesAsync(wrong, [1, 2, 3]);

        var reply = await _k.Send(UpdateAreaAction.ImportFiles, manifest, wrong);

        Assert.Equal(UpdateAreaCode.ImportMismatch, reply.Code);
        Assert.Empty(_k.Admin.Packages.Versions());
    }

    [Fact]
    public async Task EineDateiOhneSignaturDesAnbieters_WirdAlsUngueltigAbgelehnt()
    {
        var junk = Path.Combine(_k.Kit.Directory, "x.manifest");
        await File.WriteAllBytesAsync(junk, [1, 2, 3]);
        var (_, package) = _k.Files("1.0.1");

        Assert.Equal(UpdateAreaCode.ImportInvalid, (await _k.Send(UpdateAreaAction.CheckFiles, junk, package)).Code);
    }

    [Fact]
    public async Task NichtVorhandeneDatei_WirdAlsIoFehlerGemeldet()
    {
        var reply = await _k.Send(UpdateAreaAction.CheckFiles, Path.Combine(_k.Kit.Directory, "fehlt.manifest"), Path.Combine(_k.Kit.Directory, "fehlt.exe"));

        Assert.Equal(UpdateAreaCode.ImportIo, reply.Code);
    }

    // ------------------------------------------------------------------ Liste der PCs

    [Fact]
    public async Task DieListeZeigtJedenZustandMitDemRichtigenPc()
    {
        var pending = _k.AddPc("PC-0922", "Büro 12");
        var current = _k.AddPc("PC-0107", "Lager 3", "1.0.1");
        var off = _k.AddPc("PC-0311", "Archiv", online: false);
        var unconfirmed = _k.AddPc("PC-0555", "Pforte", confirmed: false);
        _k.Kit.Confirmed.All = false;
        _k.Kit.Confirmed.Devices.UnionWith([_k.Admin.Id, pending.Id, current.Id, off.Id]);
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        await _k.Send(UpdateAreaAction.ApproveAll);

        var s = await _k.Snapshot();

        PcState StateOf(DeviceView pc) => s.Rows.Single(r => r.DeviceId == pc.Id).State;
        Assert.Equal(PcState.Pending, StateOf(pending));
        Assert.Equal(PcState.AwaitingReport, StateOf(current));
        Assert.Equal(PcState.Offline, StateOf(off));
        Assert.Equal(PcState.NotConfirmed, StateOf(unconfirmed));
        Assert.True(s.Rows[0].IsThisPc);
        Assert.Equal(5, s.TotalPcs);
        Assert.Equal(1, s.UpToDatePcs);
    }

    [Fact]
    public async Task FremderPcMitBeginn_WirdInstalliert_NachDerFristOhneRueckmeldung_UndErgebnisLoestAb()
    {
        var node = _k.Kit.UserNode("PC-0922");
        // Die neue Version ist schon angekündigt, das Ergebnis fehlt noch: Der Beginn geht vor.
        var pc = new DeviceView(node.Id, "PC-0922", "Büro 12", "1.0.1", true, true);
        _k.Devices.Add(pc);
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        await _k.Send(UpdateAreaAction.ApproveAll);
        _k.Admin.Reports.Accept(node.ReportSigner.Sign(new UpdateStart(node.Id, "1.0.1", 1, 100, false, 1, 2))!);

        async Task<PcState> State() => (await _k.Snapshot()).Rows.Single(r => r.DeviceId == pc.Id).State;
        Assert.Equal(PcState.Running, await State());

        // Nach der Frist: Nennt der PC die neue Version, wird nur noch die Meldung geprüft, sonst fehlt die Rückmeldung.
        _k.Kit.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(PcState.AwaitingReport, await State());
        _k.Devices[0] = pc with { ProgramVersion = "0.48.28" };
        Assert.Equal(PcState.NoResponse, await State());

        _k.Admin.Reports.Accept(node.ReportSigner.Sign(new UpdateReport(node.Id, "1.0.1", true, "OK", 1, 1, 2))!);
        Assert.Equal(PcState.Current, await State());
    }

    [Fact]
    public async Task OhneFreigabeFuerAlle_HatKeinPcEinenVerteilungszustand()
    {
        _k.AddPc("PC-0922", "Büro 12");

        var s = await _k.Snapshot();

        Assert.All(s.Rows, r => Assert.Equal(PcState.NoRelease, r.State));
    }

    [Fact]
    public async Task NachDemAnhalten_StehenNichtAktualisiertePcsAufAngehalten()
    {
        var pc = _k.AddPc("PC-0922", "Büro 12");
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        await _k.Send(UpdateAreaAction.ApproveAll);
        await _k.Send(UpdateAreaAction.Stop);

        var s = await _k.Snapshot();

        Assert.Equal(PcState.NoRelease, s.Rows.Single(r => r.DeviceId == pc.Id).State);
    }

    [Fact]
    public async Task EinGescheiterterPc_ZeigtFehlercodeUndDenWegZurLoesung()
    {
        var node = _k.Kit.UserNode("pc-0107");
        node.TrustSync.CurrentList();
        _k.Devices.Add(new DeviceView(node.Id, "PC-0107", "Lager 3", "0.48.28", Confirmed: true, Online: true));
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        await _k.Send(UpdateAreaAction.ApproveAll);
        var approval = _k.Admin.Approvals.Current()!.Approval;
        var signed = node.ReportSigner.Sign(new UpdateReport(node.Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, approval.Epoch, approval.Number))!;
        Assert.Equal(ReportOutcome.Accepted, _k.Admin.Reports.Accept(signed).Outcome);

        var s = await _k.Snapshot();

        var row = s.Rows.Single(r => r.DeviceId == node.Id);
        Assert.Equal(PcState.Failed, row.State);
        Assert.Equal("SelbsttestFehlgeschlagen", row.FailureCode);
        var dialog = UpdateAreaDialogs.Solution(s, row);
        Assert.Equal("PC-0107 (Lager 3): Update hat nicht geklappt", dialog.Title);
        Assert.StartsWith("Der Alarm funktioniert auf diesem PC. Der alte Zustand (Update ", dialog.Paragraphs[0]);
        Assert.Contains("ist wieder da", dialog.Paragraphs[0], StringComparison.Ordinal);
        Assert.Contains("Prüfung nach dem Update fehlgeschlagen", dialog.Technical![0]);
        Assert.Equal("Unbekannter Fehler", UpdateAreaDialogs.FailureInfo("InstallerExit3").Code);
    }

    [Fact]
    public async Task ZweiGleichAlteFreigaben_ErscheinenAlsWiderspruchBisEineNeueGilt()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var second = _k.Kit.AdminNode("pc-zweiter");
        second.InstalledVersion = "1.0.1";
        var packages = _k.Admin.Packages.Versions();
        Assert.Single(packages);
        var files = _k.Kit.PackageFiles("1.0.1");
        Assert.True(second.Packages.Import(files.ManifestFile, files.PackageFile).Success);
        var mine = _k.Admin.Issuer!.Issue(_k.Admin.AllRequest(files.Approved));
        var other = second.Issuer!.Issue(second.AllRequest(files.Approved));
        Assert.True(mine.Success && other.Success);

        _k.Admin.Approvals.Offer(other.Envelope!);
        var s = await _k.Snapshot();

        Assert.Equal(UpdateTask.Conflict, s.Task);
        Assert.NotNull(s.Conflict);
        var solved = await _k.Send(UpdateAreaAction.ApproveAll);
        Assert.Equal(UpdateAreaCode.Ok, solved.Code);
        Assert.Null(solved.Snapshot!.Conflict);
        Assert.Equal(UpdateTask.Running, solved.Snapshot.Task);
    }

    [Fact]
    public async Task DerStandLaesstSichUeberDieSchnittstelleAlsJsonUebertragen()
    {
        _k.AddPc("PC-0922", "Büro 12");
        await Import();
        var s = await _k.Snapshot();

        var json = UpdateAreaJson.Serialize(new UpdateAreaReply(UpdateAreaCode.Ok, s, "1.0.1"));
        var back = UpdateAreaJson.Deserialize<UpdateAreaReply>(json)!;

        Assert.Equal(UpdateTask.UpdateThisPc, back.Snapshot!.Task);
        Assert.Equal(s.Rows.Count, back.Snapshot.Rows.Count);
        Assert.Contains("\"UpdateThisPc\"", json, StringComparison.OrdinalIgnoreCase);
    }
}
