using System.Net;
using System.Net.Sockets;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Der ganze Weg auf einem PC: Freigabe holen, Welle, Alarm, Hinweis, Abruf, Übergabe an den Dienst (mit den echten Prüfungen).</summary>
public sealed class KoordinatorTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _admin;
    private readonly Node _user;
    private readonly (string ManifestFile, string PackageFile, ApprovedPackage Approved) _files;
    private readonly List<TimeSpan> _rechecks = [];
    private readonly List<string> _starts = [];
    private UpdateGate _gate = null!;
    private bool _alarm;

    public KoordinatorTests()
    {
        _admin = _kit.AdminNode();
        _user = _kit.UserNode();
        _files = _kit.PackageFiles("1.0.1");
        Assert.True(_admin.Packages.Import(_files.ManifestFile, _files.PackageFile).Success);
        _admin.InstalledVersion = "1.0.1";
        _admin.Sync.MarkSynced();
        _admin.StartServer();
    }

    public void Dispose() => _kit.Dispose();

    private byte[] ReleaseAll() => _admin.Issuer!.Issue(_admin.AllRequest(_files.Approved)).Envelope!;

    private UpdateCoordinator Coordinator(Node node, Node[]? admins = null, Guid[]? active = null, UpdateGateOptions? gateOptions = null, Func<bool>? resultExpected = null)
    {
        var peers = (admins ?? [_admin]).Select(a => new PeerCandidate(a.Id, a.Endpoint)).ToList();
        var gate = _gate = new UpdateGate(() => _alarm, _kit.Clock, gateOptions ?? new UpdateGateOptions());
        return new UpdateCoordinator(new UpdateCoordinatorDeps
        {
            Self = node.Id,
            Device = () => new HaelpMi.Core.Updates.UpdateGeraet(HaelpMi.Core.Updates.UpdateArchitektur.X64, false, node.InstalledVersion),
            ProviderKeys = _kit.Update.Keys,
            Approvals = node.Approvals,
            Packages = node.Packages,
            Reports = node.Reports,
            ReportSigner = node.ReportSigner,
            TrustList = node.TrustSync,
            Client = node.Client,
            AdminPeers = () => peers.Where(p => p.DeviceId != node.Id).ToList(),
            ActiveConfirmedDevices = () => active ?? [],
            Confirmed = _kit.Confirmed,
            Gate = gate,
            Service = node.Service,
            LocalAnswerer = node.AdminKey is null ? null : node.Answerer,
            InstallStarting = _starts.Add,
            ResultExpected = resultExpected,
            ScheduleRecheck = _rechecks.Add,
            Delay = (_, _) => Task.CompletedTask,
            StateFile = Path.Combine(node.Dir, "gemeldet.json"),
            Clock = _kit.Clock,
            Audit = node.Audit,
        });
    }

    private static CancellationToken Ct => CancellationToken.None;

    [Fact]
    public async Task UserPc_HoltFreigabeUndPaketVomAdminPc_UndDerDienstInstalliert()
    {
        ReleaseAll();
        var coordinator = Coordinator(_user);

        await coordinator.OnAnnouncementAsync(new UpdateAnnouncement(1, 1, false, 1), Ct);

        Assert.Equal(["1.0.1"], _user.Service.Installed);
        Assert.True(_user.Packages.Has("1.0.1"));
        Assert.True(_user.Audit.Has("update.package.downloaded"));
        Assert.True(_user.Audit.Has("update.install.requested"));
    }

    [Fact]
    public async Task OhneBekanntgabeUndOhneFreigabe_PassiertNichts()
    {
        var result = await Coordinator(_user).RunAsync(Ct);

        Assert.Equal(RunStep.NoApproval, result.Step);
        Assert.Empty(_user.Service.Installed);
        Assert.Empty(_rechecks);
    }

    [Fact]
    public async Task AeltereBekanntgabe_LoestKeinenAbrufAus()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);

        await Coordinator(_user).OnAnnouncementAsync(new UpdateAnnouncement(1, 1, false, 1), Ct);

        Assert.DoesNotContain(_admin.Audit.Lines, l => l.StartsWith("update.package.served", StringComparison.Ordinal));
        Assert.Empty(_user.Service.Installed);
    }

    [Fact]
    public async Task AdminPcZuerst_FreigabeNurFuerDiesenPc_InstalliertOhneNetzUndOhneWelle()
    {
        _admin.InstalledVersion = "0.48.28";
        _admin.Issuer!.Issue(new ApprovalRequest(ApprovalScope.ThisDevice, _admin.Id, [_files.Approved], [_admin.Device.Fingerabdruck]));
        var coordinator = Coordinator(_admin, admins: []);

        var result = await coordinator.RunAsync(Ct);

        Assert.Equal(RunStep.HandedToService, result.Step);
        Assert.Equal(["1.0.1"], _admin.Service.Installed);
    }

    [Fact]
    public async Task FreigabeNurFuerDenAdminPc_InstalliertAufEinemAnderenPcNichts()
    {
        _admin.InstalledVersion = "0.48.28";
        var envelope = _admin.Issuer!.Issue(new ApprovalRequest(ApprovalScope.ThisDevice, _admin.Id, [_files.Approved], [_admin.Device.Fingerabdruck])).Envelope!;

        Assert.Equal(Ablehnungsgrund.GeltungsbereichFremd, _user.Approvals.Offer(envelope).Reason);
        Assert.Equal(RunStep.NoApproval, (await Coordinator(_user).RunAsync(Ct)).Step);
    }

    [Fact]
    public async Task WaehrendEinesAlarms_WirdNichtAktualisiert_DanachSchon()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        var coordinator = Coordinator(_user);
        _alarm = true;

        Assert.Equal(RunStep.WaitingForAlarmEnd, (await coordinator.RunAsync(Ct)).Step);
        Assert.Empty(_user.Service.Installed);

        _alarm = false;
        await coordinator.OnAlarmEnded(Ct);

        Assert.Equal(["1.0.1"], _user.Service.Installed);
    }

    [Fact]
    public async Task AlarmEndeOhneAusstehendesUpdate_LoestNichtsAus()
    {
        var coordinator = Coordinator(_user);

        await coordinator.OnAlarmEnded(Ct);

        Assert.Empty(_admin.Audit.Lines.Where(l => l.StartsWith("update.package.served", StringComparison.Ordinal)));
        Assert.Empty(_user.Audit.Lines);
    }

    [Fact]
    public async Task OhneHinweis_BeginntDasUpdateSofort_UndMeldetDenBeginn()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);

        Assert.Equal(RunStep.HandedToService, (await Coordinator(_user).RunAsync(Ct)).Step);

        Assert.Equal(["1.0.1"], _user.Service.Installed);
        Assert.Equal(["1.0.1"], _starts);
    }

    [Fact]
    public async Task Beginn_KommtBeimAdminPcAn_BevorDerDienstWeitermacht()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);

        await Coordinator(_user).RunAsync(Ct);

        Assert.Equal("1.0.1", _admin.Reports.StartFor(_user.Id)!.Start.Version);
    }

    [Fact]
    public async Task Beginn_WirdZurueckgenommen_WennDerDienstDochAblehnt()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        _user.Service.RefuseAfterAlarmQuery = true;

        Assert.Equal(RunStep.ServiceRefused, (await Coordinator(_user).RunAsync(Ct)).Step);

        Assert.Null(_admin.Reports.StartFor(_user.Id));
    }

    [Fact]
    public async Task NichtZugestellterBeginn_WirdNachgestellt_SolangeDerDienstArbeitet()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        _user.Service.AlarmStartsDuringHandover = () => _admin.ServesAsAdmin = false;
        var coordinator = Coordinator(_user);
        await coordinator.RunAsync(Ct);
        Assert.Null(_admin.Reports.StartFor(_user.Id));

        _admin.ServesAsAdmin = true;
        _user.UpdatePhase = "Installing";
        await coordinator.PublishPendingResultAsync(Ct);

        Assert.NotNull(_admin.Reports.StartFor(_user.Id));
        Assert.False(File.Exists(Path.Combine(_user.Dir, "gemeldet.json.start")));
    }

    [Fact]
    public async Task NichtZugestellteRuecknahme_WirdNachgestellt()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        _user.Service.RefuseAfterAlarmQuery = true;
        var coordinator = Coordinator(_user);
        // Der Admin-PC nimmt den Beginn an und ist bei der Rücknahme weg.
        _user.Service.BeforeRefusal = () => _admin.ServesAsAdmin = false;
        await coordinator.RunAsync(Ct);
        Assert.NotNull(_admin.Reports.StartFor(_user.Id));

        _admin.ServesAsAdmin = true;
        await coordinator.PublishPendingResultAsync(Ct);

        Assert.Null(_admin.Reports.StartFor(_user.Id));
    }

    [Fact]
    public async Task Alarm_VorDemBeendenDesAgents_VerschiebtDasUpdate_OhneBeginnMeldung()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        var coordinator = Coordinator(_user);
        _user.Service.AlarmStartsDuringHandover = () => _alarm = true;

        var result = await coordinator.RunAsync(Ct);

        Assert.Equal(RunStep.WaitingForAlarmEnd, result.Step);
        Assert.Empty(_user.Service.Installed);
        Assert.Empty(_starts);
        Assert.Contains(_rechecks, t => t > TimeSpan.Zero);
    }

    [Fact]
    public async Task AlarmWartezeit_ZaehltNichtGegenDieObergrenzeDerWiederholungen()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        var coordinator = Coordinator(_user, gateOptions: null);
        _gate.NoteAlarmEnded();

        for (var i = 0; i < 20; i++)
        {
            _rechecks.Clear();
            Assert.Equal(RunStep.WaitingForAlarmEnd, (await coordinator.RunAsync(Ct)).Step);
            Assert.NotEmpty(_rechecks);
        }
    }

    [Fact]
    public async Task NachAlarmende_GiltDieSperrzeit_DanachBeginntDasUpdate()
    {
        ReleaseAll();
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        var coordinator = Coordinator(_user);
        _gate.NoteAlarmEnded();

        var blocked = await coordinator.RunAsync(Ct);
        Assert.Equal(RunStep.WaitingForAlarmEnd, blocked.Step);
        Assert.Empty(_user.Service.Installed);
        Assert.Contains(_rechecks, t => t > TimeSpan.FromMinutes(1) && t <= TimeSpan.FromMinutes(3));
        Assert.True(coordinator.WaitingForAlarmEnd);

        _kit.Clock.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
        Assert.Equal(RunStep.HandedToService, (await coordinator.RunAsync(Ct)).Step);
        Assert.False(coordinator.WaitingForAlarmEnd);
    }

    [Fact]
    public async Task NachStopp_InstalliertKeinPc_AuchNichtMitDerAltenFreigabe()
    {
        var old = ReleaseAll();
        var stale = _kit.UserNode();
        stale.Approvals.Offer(old);
        _admin.Issuer!.Stop();
        var receivesStop = _kit.UserNode();
        receivesStop.Approvals.Offer(old);

        // Dieser PC kennt den Stopp schon aus dem Boot-Call.
        await Coordinator(receivesStop).OnAnnouncementAsync(new UpdateAnnouncement(1, 2, true, 1), Ct);
        Assert.Equal(RunStep.Stopped, (await Coordinator(receivesStop).RunAsync(Ct)).Step);
        Assert.Empty(receivesStop.Service.Installed);

        // Dieser PC kennt den Stopp noch nicht: Der Admin-PC bestätigt die Aktualität nicht.
        var result = await Coordinator(stale).RunAsync(Ct);
        Assert.NotEqual(RunStep.HandedToService, result.Step);
        Assert.Empty(stale.Service.Installed);
    }

    [Fact]
    public async Task Gegenprobe_OhneStopp_InstalliertDerSelbePc()
    {
        var old = ReleaseAll();
        var stale = _kit.UserNode();
        stale.Approvals.Offer(old);

        Assert.Equal(RunStep.HandedToService, (await Coordinator(stale).RunAsync(Ct)).Step);
    }

    [Fact]
    public async Task ReplayEinerAltenFreigabe_WirdNichtAngenommen_UndNichtInstalliert()
    {
        var first = ReleaseAll();
        _admin.Issuer!.Stop();
        var fresh = _kit.UserNode();
        fresh.Approvals.Offer(_admin.Approvals.Current()!.Envelope);

        Assert.Equal(Ablehnungsgrund.Veraltet, fresh.Approvals.Offer(first).Reason);
        Assert.Equal(RunStep.Stopped, (await Coordinator(fresh).RunAsync(Ct)).Step);
    }

    [Fact]
    public async Task AngehalteneVerteilung_LiefertNichtsAus_UndBestaetigtKeineAktualitaet()
    {
        var envelope = ReleaseAll();
        _admin.Halt.Halt(_admin.Approvals.Current()!.Approval, "1.0.1", 3);
        _user.Approvals.Offer(envelope);

        var result = await Coordinator(_user).RunAsync(Ct);

        Assert.Equal(RunStep.NoSource, result.Step);
        Assert.Empty(_user.Service.Installed);
        Assert.False(_user.Packages.Has("1.0.1"));
    }

    [Fact]
    public async Task Brueckenversion_WirdZuerstInstalliert_DannDieAktuelle()
    {
        var bridge = _kit.PackageFiles("1.0.0");
        var current = _kit.PackageFiles("1.0.2", from: "1.0.0");
        _admin.Packages.Import(bridge.ManifestFile, bridge.PackageFile);
        _admin.Packages.Import(current.ManifestFile, current.PackageFile);
        _admin.InstalledVersion = "1.0.2";
        Assert.True(_admin.Issuer!.Issue(_admin.AllRequest(bridge.Approved, current.Approved)).Success);
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);
        var coordinator = Coordinator(_user);

        Assert.Equal("1.0.0", (await coordinator.RunAsync(Ct)).Version);
        _user.InstalledVersion = "1.0.0";
        Assert.Equal("1.0.2", (await coordinator.RunAsync(Ct)).Version);
        Assert.Equal(["1.0.0", "1.0.2"], _user.Service.Installed);
    }

    [Fact]
    public async Task OhneBrueckenversionInDerFreigabe_BleibtEinZuAlterPcStehen()
    {
        var current = _kit.PackageFiles("1.0.2", from: "1.0.0");
        _admin.Packages.Import(current.ManifestFile, current.PackageFile);
        _admin.InstalledVersion = "1.0.2";
        Assert.True(_admin.Issuer!.Issue(_admin.AllRequest(current.Approved)).Success);
        _user.Approvals.Offer(_admin.Approvals.Current()!.Envelope);

        var result = await Coordinator(_user).RunAsync(Ct);

        Assert.Equal(RunStep.NeedsEarlierVersion, result.Step);
        Assert.Empty(_user.Service.Installed);
    }

    [Fact]
    public async Task VersionDieSchonGescheitertIst_WirdNichtNochEinmalVersucht()
    {
        var envelope = ReleaseAll();
        _user.Approvals.Offer(envelope);
        _user.FailedVersions.Add("1.0.1");

        Assert.Equal(RunStep.VersionFailedBefore, (await Coordinator(_user).RunAsync(Ct)).Step);
        Assert.Empty(_user.Service.Installed);
    }

    [Fact]
    public async Task Welle_AndereSindZuerstDran_DiesePcWartetUndPrueftSpaeterNochEinmal()
    {
        _user.Approvals.Offer(ReleaseAll());
        var hash = _user.Approvals.Current()!.ContentSha256;
        Guid[] others;
        do
        {
            others = [.. Enumerable.Range(0, 3).Select(_ => Guid.NewGuid())];
        }
        while (WavePolicy.Decide(_user.Id, true, others, [], "1.0.1", hash) != WaveDecision.Wait);

        var result = await Coordinator(_user, active: others).RunAsync(Ct);

        Assert.Equal(RunStep.WaitingForWave, result.Step);
        Assert.Empty(_user.Service.Installed);
        Assert.Single(_rechecks);
    }

    [Fact]
    public async Task Welle_NurBestaetigteGeraeteZaehlen_NichtBestaetigterPcWartetAufErstenErfolg()
    {
        _kit.Confirmed.All = false;
        _kit.Confirmed.Devices.Add(_admin.Id);
        _user.Approvals.Offer(ReleaseAll());

        Assert.Equal(RunStep.WaitingForWave, (await Coordinator(_user).RunAsync(Ct)).Step);

        // Gegenprobe: Meldet ein bestätigtes Gerät Erfolg, ist der PC danach dran.
        var done = _kit.UserNode();
        _kit.Confirmed.Devices.Add(done.Id);
        await _admin.Client.PostReportAsync(_admin.Endpoint, done.ReportSigner.Sign(new UpdateReport(done.Id, "1.0.1", true, "OK", 1, 1, 1))!, Ct);
        Assert.Equal(RunStep.HandedToService, (await Coordinator(_user).RunAsync(Ct)).Step);
    }

    [Fact]
    public async Task Welle_DrittesGescheitertesGeraet_HaeltAn_DieseRunSiehtDasAnhalten()
    {
        _user.Approvals.Offer(ReleaseAll());
        var failing = Enumerable.Range(0, 3).Select(_ => _kit.UserNode()).ToList();
        foreach (var node in failing)
        {
            await _admin.Client.PostReportAsync(_admin.Endpoint, node.ReportSigner.Sign(new UpdateReport(node.Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1))!, Ct);
        }

        var result = await Coordinator(_user).RunAsync(Ct);

        Assert.True(_admin.Halt.IsHalted(_admin.Approvals.Current()!.Approval));
        Assert.NotEqual(RunStep.HandedToService, result.Step);
        Assert.Empty(_user.Service.Installed);
    }

    [Fact]
    public async Task Ergebnis_FehltNachZweiterStufe_PlantErneutePruefung()
    {
        _user.LastResult = new UpdateResult("1.0.1", true, "OK", _kit.Clock.GetUtcNow());
        var coordinator = Coordinator(_user);
        await coordinator.PublishPendingResultAsync(Ct);
        _rechecks.Clear();

        // Der Nachfolger ist installiert, der Dienst hat sein Ergebnis noch nicht geschrieben.
        _user.InstalledVersion = "1.0.2";
        await coordinator.PublishPendingResultAsync(Ct);

        Assert.Single(_rechecks);
    }

    [Fact]
    public async Task Ergebnis_Rueckweg_PlantKeinePruefung()
    {
        _user.InstalledVersion = "1.0.0";
        _user.LastResult = new UpdateResult("1.0.1", false, "SelbsttestFehlgeschlagen", _kit.Clock.GetUtcNow());

        await Coordinator(_user).PublishPendingResultAsync(Ct);

        Assert.Empty(_rechecks);
    }

    [Fact]
    public async Task Ergebnis_WirdEinmalSigniertGemeldet_UndErreichtDenAdminPc()
    {
        _user.LastResult = new UpdateResult("1.0.1", true, "OK", _kit.Clock.GetUtcNow());
        var coordinator = Coordinator(_user);

        await coordinator.PublishPendingResultAsync(Ct);
        await coordinator.PublishPendingResultAsync(Ct);

        var report = _admin.Reports.For(_user.Id)!;
        Assert.True(report.Report.Success);
        Assert.Equal(1, report.Report.Sequence);
        Assert.True(_user.Audit.Has("update.result.success"));
    }

    [Fact]
    public async Task FehlgeschlagenesUpdate_WirdMitCodeGemeldet()
    {
        _user.LastResult = new UpdateResult("1.0.1", false, "SelbsttestFehlgeschlagen", _kit.Clock.GetUtcNow());

        await Coordinator(_user).PublishPendingResultAsync(Ct);

        var report = _admin.Reports.For(_user.Id)!.Report;
        Assert.False(report.Success);
        Assert.Equal("SelbsttestFehlgeschlagen", report.Code);
    }

    [Fact]
    public async Task Ergebnis_DasKeinenAdminPcErreicht_BleibtVorgemerktUndWirdWiederholt()
    {
        _user.LastResult = new UpdateResult("1.0.1", true, "OK", _kit.Clock.GetUtcNow());
        var dead = new TcpListener(IPAddress.Loopback, 0);
        dead.Start();
        var port = ((IPEndPoint)dead.LocalEndpoint).Port;
        dead.Stop();
        var peers = new List<PeerCandidate> { new(_admin.Id, new PeerEndpoint(IPAddress.Loopback, port)) };
        var offline = CoordinatorWithPeers(_user, peers);

        await offline.PublishPendingResultAsync(Ct);
        Assert.Null(_admin.Reports.For(_user.Id));

        peers[0] = new PeerCandidate(_admin.Id, _admin.Endpoint);
        await offline.PublishPendingResultAsync(Ct);
        Assert.True(_admin.Reports.For(_user.Id)!.Report.Success);
    }

    [Fact]
    public async Task Ablehnung_DurchDenDienst_WirdNichtAlsFehlgeschlagenesUpdateGemeldet()
    {
        var envelope = ReleaseAll();
        _user.Approvals.Offer(envelope);
        _admin.Sync.Reset();

        var result = await Coordinator(_user).RunAsync(Ct);

        Assert.Equal(RunStep.ServiceRefused, result.Step);
        Assert.Null(_admin.Reports.For(_user.Id));
        Assert.NotEmpty(_rechecks);
    }

    [Fact]
    public async Task Vertrauensliste_WirdVonEinemAdminPcGeholt_GeprueftUndDemDienstUebergeben()
    {
        var list = _kit.Trust.ListeBytes(nummer: 2, epoche: 2);
        Assert.Equal(TrustListOutcome.Accepted, (await _admin.TrustSync.AcceptAsync(list, Ct)).Outcome);
        Assert.True(_admin.Audit.Has("update.trustlist.revocation"));
        Assert.Single(_admin.Service.TrustLists);

        await Coordinator(_user).OnAnnouncementAsync(new UpdateAnnouncement(0, 0, false, 2), Ct);

        Assert.Equal(2, _user.TrustSync.CurrentList()!.Nummer);
        Assert.Equal([list], _user.Service.TrustLists);
    }

    [Fact]
    public async Task Vertrauensliste_AlteOderFremde_WirdAbgelehnt()
    {
        await _admin.TrustSync.AcceptAsync(_kit.Trust.ListeBytes(nummer: 3, epoche: 2), Ct);
        var foreignRoot = new VertrauenTestUmgebung(_kit.Trust.Anker.Kundengruppe);

        var replay = await _admin.TrustSync.AcceptAsync(_kit.Trust.ListeBytes(nummer: 2, epoche: 2), Ct);
        var foreign = await _admin.TrustSync.AcceptAsync(foreignRoot.ListeBytes(nummer: 9, epoche: 9), Ct);

        Assert.Equal(Ablehnungsgrund.Veraltet, replay.Reason);
        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, foreign.Reason);
        Assert.Equal(3, _admin.TrustSync.CurrentList()!.Nummer);
    }

    [Fact]
    public async Task Vertrauensliste_BekannteListe_WirdDemDienstErneutAngeboten()
    {
        var list = _kit.Trust.ListeBytes(nummer: 2, epoche: 1);
        _admin.Service.ReachTrustList = false;
        var first = await _admin.TrustSync.AcceptAsync(list, Ct);
        _admin.Service.ReachTrustList = true;
        var second = await _admin.TrustSync.AcceptAsync(list, Ct);

        Assert.False(first.ServiceUpdated);
        Assert.Equal(TrustListOutcome.Unchanged, second.Outcome);
        Assert.True(second.ServiceUpdated);
    }

    [Fact]
    public async Task ErsatzAdminPc_UebernimmtDieHoechsteNummer_BevorErAktualitaetBestaetigt()
    {
        ReleaseAll();
        _admin.Issuer!.Stop();
        _admin.InstalledVersion = "1.0.1";
        ReleaseAll();
        var replacement = _kit.AdminNode();
        replacement.InstalledVersion = "1.0.1";
        replacement.Packages.Import(_files.ManifestFile, _files.PackageFile);
        var reconciler = new ApprovalReconciler(replacement.Client, replacement.Approvals, replacement.Sync, replacement.Audit);

        Assert.False(replacement.Sync.IsSynced);
        var summary = await reconciler.ReconcileAsync([_admin.Endpoint], Ct);

        Assert.True(summary.Synced);
        Assert.Equal(1, summary.Adopted);
        Assert.Equal(3, replacement.Approvals.Highest!.Value.Nummer);
        var next = replacement.Issuer!.Issue(replacement.AllRequest(_files.Approved));
        Assert.True(next.Success);
        Assert.Equal(4, replacement.Approvals.Current()!.Approval.Number);
    }

    [Fact]
    public async Task Abgleich_ObneErreichbarenAdminPc_BleibtUngeglichen_UndOhneAndereAdminsIstErGeglichen()
    {
        var node = _kit.AdminNode();
        var dead = new TcpListener(IPAddress.Loopback, 0);
        dead.Start();
        var port = ((IPEndPoint)dead.LocalEndpoint).Port;
        dead.Stop();
        var reconciler = new ApprovalReconciler(node.Client, node.Approvals, node.Sync, node.Audit);

        Assert.False((await reconciler.ReconcileAsync([new PeerEndpoint(IPAddress.Loopback, port)], Ct)).Synced);
        Assert.False(node.Sync.IsSynced);
        Assert.True((await reconciler.ReconcileAsync([], Ct)).Synced);
        Assert.True(node.Sync.IsSynced);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task OhneErgebnisDesDienstes_WirdNurBeiAusstehenderMeldungNochmalGefragt(bool erwartet, int rechecks)
    {
        _user.LastResult = null;

        await Coordinator(_user, resultExpected: () => erwartet).PublishPendingResultAsync(Ct);

        Assert.Equal(rechecks, _rechecks.Count);
    }

    private UpdateCoordinator CoordinatorWithPeers(Node node, List<PeerCandidate> peers) =>
        new(new UpdateCoordinatorDeps
        {
            Self = node.Id,
            Device = () => new HaelpMi.Core.Updates.UpdateGeraet(HaelpMi.Core.Updates.UpdateArchitektur.X64, false, node.InstalledVersion),
            ProviderKeys = _kit.Update.Keys,
            Approvals = node.Approvals,
            Packages = node.Packages,
            Reports = node.Reports,
            ReportSigner = node.ReportSigner,
            TrustList = node.TrustSync,
            Client = node.Client,
            AdminPeers = () => peers,
            ActiveConfirmedDevices = () => [],
            Confirmed = _kit.Confirmed,
            Gate = new UpdateGate(() => false, _kit.Clock, new UpdateGateOptions()),
            Service = node.Service,
            ScheduleRecheck = _rechecks.Add,
            Delay = (_, _) => Task.CompletedTask,
            StateFile = Path.Combine(node.Dir, "gemeldet2.json"),
            Clock = _kit.Clock,
            Audit = node.Audit,
        });
}
