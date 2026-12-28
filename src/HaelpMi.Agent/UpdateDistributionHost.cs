using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Net;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Ipc;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Windows;

namespace HaelpMi.Agent;

/// <summary>Was der Host vom Agent braucht. Alles andere baut er selbst aus den festen Orten des Programms.</summary>
internal sealed class UpdateDistributionHostDeps
{
    public required DeploymentInfo Deployment { get; init; }
    public required Func<OwnSettings> Settings { get; init; }
    public required Func<IReadOnlyList<DeviceEntry>> Devices { get; init; }
    public required Func<bool> AlarmActive { get; init; }
    public required Action<string> Audit { get; init; }
    public required Func<string> InstalledVersion { get; init; }

    /// <summary>Stößt einen Boot-Call an, der den neuen Stand der Freigabe bekannt gibt.</summary>
    public required Action Announce { get; init; }

    /// <summary>Führt etwas auf dem Oberflächen-Thread aus.</summary>
    public required Action<Action> RunOnUi { get; init; }

    /// <summary>Der Kontakt des Installationspartners, falls hinterlegt.</summary>
    public Func<string?> SupportContact { get; init; } = () => null;

    /// <summary>Ist in dieser Sitzung das Dashboard offen?</summary>
    public required Func<bool> DashboardOpen { get; init; }

    /// <summary>Öffnet das Dashboard mit dem Reiter „Geräte / Updates“, sofern dieses Konto das darf und kein Alarm läuft.</summary>
    public required Action OpenDashboard { get; init; }
}

/// <summary>
/// Setzt die Update-Verteilung (AP 7) im Agent zusammen: Freigabe, Ablage, Meldungen, Abruf von Admin-PCs, Meldungen unten rechts und den
/// Dienst für den Reiter „Updates“. Läuft nur in Installationen mit Kundenwurzel; ohne sie gibt es keine Freigaben, und alles
/// bleibt beim manuellen Update. Hängt an Ereignissen (Start, Boot-Call eines Peers, Ende eines Alarms). Einzige Ausnahme: Ein Admin-PC, der noch keinen anderen erreicht hat, fragt in festem Abstand nach.
/// </summary>
internal sealed class UpdateDistributionHost : IAsyncDisposable
{
    private const string FolderName = "update";
    private readonly UpdateDistributionHostDeps _d;
    private readonly Vertrauensanker _anchor;
    private readonly string _folder;
    private readonly CancellationTokenSource _cts = new();
    private readonly ReconcileState _sync = new();
    private readonly UpdateDistributionServer _server;
    private readonly ReconcileTrigger _reconcile;
    private readonly DistributionClient _client;
    private readonly AdminPassBook _adminPasses;
    private System.Threading.Timer? _recheck;
    private readonly object _toastLock = new();
    private (UpdateToastKind Kind, string? Details, DateTimeOffset At)? _heldToast;

    public UpdateCoordinator Coordinator { get; }

    public UpdateAreaService Area { get; }

    public ApprovalStore Approvals { get; }

    private UpdateDistributionHost(UpdateDistributionHostDeps deps, Vertrauensanker anchor)
    {
        _d = deps;
        _anchor = anchor;
        _folder = Path.Combine(AppPaths.RootFolder, FolderName);
        Directory.CreateDirectory(_folder);
        var self = deps.Settings().DeviceId;
        var audit = new DelegateUpdateAudit(deps.Audit);
        var providerKeys = Anbieterschluesselsatz.Fuer(deps.Deployment.IsTestInstaller, deps.Deployment.TestAnbieterSchluessel);
        var storage = new WindowsSchluesselverwaltung();
        var ausweise = new Ausweisablage(AppContext.BaseDirectory);
        Ausweis? Device() => ausweise.Lade(Schluesselzweck.Geraet);
        Ausweis? Admin() => DashboardMayAdminister() ? ausweise.Lade(Schluesselzweck.Admin) : null;
        var signer = new UmschlagErsteller(anchor, storage);

        var service = new UpdateServiceLink(new UpdateServiceClient());
        Trust = new TrustListSync(
            () => anchor, () => ausweise.LadeVertrauensliste(), Path.Combine(_folder, "trustlist.bin"),
            (bytes, ct) => service.SubmitTrustListAsync(bytes, ct), audit);
        Approvals = new ApprovalStore(Path.Combine(_folder, "approval.json"), Trust.CurrentList, () => self, audit);
        Packages = new PackageStore(Path.Combine(_folder, "packages"), providerKeys);
        var halt = new WaveHalt(Path.Combine(_folder, "halt.json"), audit);
        Confirmed = new ApprovedDevices(self, SignedConfiguration);
        Reports = new ReportBook(
            Path.Combine(_folder, "reports.json"), Trust.CurrentList, Confirmed, () => SignedConfiguration()?.Verzeichnis,
            startAllowed: start => Approvals.Current()?.Approval is { } approval && approval.Epoch == start.ApprovalEpoch
                && approval.Packages.Any(p => p.Version == start.Version));
        var reportSigner = new ReportSigner(signer, Device);
        _client = new DistributionClient(() => (deps.Deployment.CustomerGroupId, self));
        _adminPasses = new AdminPassBook(Path.Combine(_folder, "admins.json"), Trust.CurrentList);
        var gate = new UpdateGate(deps.AlarmActive, TimeProvider.System, new UpdateGateOptions());
        var isAdminPc = deps.Deployment.Role == Role.Admin;
        var answerer = new FreshnessAnswerer(signer, Device, () => Device() is { } passport ? AusweisAuskunft.Fingerabdruck(passport, anchor) : null, Approvals, _sync, halt, audit);

        Coordinator = new UpdateCoordinator(new UpdateCoordinatorDeps
        {
            Self = self,
            Device = () => new UpdateGeraet(UpdateGeraet.AktuelleArchitektur(), deps.Deployment.IsTestInstaller, deps.InstalledVersion()),
            ProviderKeys = providerKeys,
            Approvals = Approvals,
            Packages = Packages,
            Reports = Reports,
            ReportSigner = reportSigner,
            TrustList = Trust,
            Client = _client,
            AdminPeers = AdminPeers,
            ActiveConfirmedDevices = ActiveConfirmed,
            Confirmed = Confirmed,
            Gate = gate,
            Service = service,
            LocalAnswerer = isAdminPc ? answerer : null,
            InstallStarting = ShowStartToast,
            InstallAborted = WithdrawStartToast,
            ResultAvailable = OnResult,
            ResultExpected = () => File.Exists(StartMarker),
            ScheduleRecheck = ScheduleRecheck,
            Delay = Task.Delay,
            StateFile = Path.Combine(_folder, "state.json"),
            Clock = TimeProvider.System,
            Audit = audit,
        });
        Gate = gate;
        var reconciler = new ApprovalReconciler(_client, Approvals, _sync, audit);
        _reconcile = new ReconcileTrigger(
            _sync, ct => reconciler.ReconcileAsync([.. AdminPeers().Select(p => p.Endpoint)], ct), TimeProvider.System, ReconcileUserInterval);
        _server = new UpdateDistributionServer(new DistributionServerOptions
        {
            CustomerGroup = deps.Deployment.CustomerGroupId,
            IsAdminDevice = () => isAdminPc && ausweise.Lade(Schluesselzweck.Admin) is not null,
            Approvals = Approvals,
            Packages = Packages,
            Answerer = answerer,
            Reports = Reports,
            Halt = halt,
            TrustList = Trust.CurrentBytes,
            Audit = audit,
            AdminPass = () => ausweise.Lade(Schluesselzweck.Admin),
        });

        var issuer = new ApprovalIssuer(
            signer, Admin, Trust.CurrentList, Approvals, deps.InstalledVersion, audit, () => Environment.MachineName, TimeProvider.System);
        Area = new UpdateAreaService(new UpdateAreaDeps
        {
            Self = self,
            IsAdminPc = () => isAdminPc,
            CanAdminister = () => Admin() is not null,
            Approvals = Approvals,
            Issuer = issuer,
            Packages = Packages,
            ProviderKeys = providerKeys,
            TrustList = Trust,
            Reports = Reports,
            Halt = halt,
            Confirmed = Confirmed,
            Service = service,
            Devices = BuildDeviceViews,
            OwnName = () => deps.Settings().ComputerName is { Length: > 0 } name ? name : Environment.MachineName,
            OwnRoom = () => deps.Settings().RoomName,
            InstalledVersion = deps.InstalledVersion,
            OwnRun = BuildOwnRun,
            Distributors = () => Device() is { } passport && AusweisAuskunft.Fingerabdruck(passport, anchor) is { } print
                ? AdminPassBook.Distributors(print, self, _adminPasses.AdminDevices(), SignedConfiguration())
                : [],
            StartOwnUpdate = StartOwnUpdateAsync,
            OwnUpdateWaiting = () => Coordinator.WaitingForAlarmEnd,
            Announce = deps.Announce,
            AdminPcCount = () => isAdminPc ? 1 + AdminPeers().Count : 0,
            Synced = () => _sync.MayConfirm || !isAdminPc,
            SnapshotRequested = () =>
            {
                if (isAdminPc)
                {
                    _ = ReconcileQuietlyAsync(_reconcile.OnUserActivityAsync);
                    _ = LearnAdminPassesAsync(AdminPeers());
                }
            },
            SupportContact = deps.SupportContact,
        });
    }

    public TrustListSync Trust { get; }

    public PackageStore Packages { get; }

    public ReportBook Reports { get; }

    public IConfirmedDevices Confirmed { get; }

    public UpdateGate Gate { get; }

    /// <summary>
    /// Baut den Host, wenn diese Installation eine Kundenwurzel hat.
    /// </summary>
    /// <returns><c>null</c> ohne Kundenwurzel: Dann bleibt es beim manuellen Update.</returns>
    public static UpdateDistributionHost? TryCreate(UpdateDistributionHostDeps deps)
    {
        if (deps.Deployment.LadeVertrauensanker() is not { } anchor)
        {
            BetriebsLog.Info("Update", "Keine Kundenwurzel: Updates bleiben manuell, keine Verteilung.");
            return null;
        }

        return new UpdateDistributionHost(deps, anchor);
    }

    private bool DashboardMayAdminister() => _d.Deployment.Role == Role.Admin && HaelpMi.Core.Runtime.DashboardAccessGuard.CurrentUserMayOpenDashboard(_d.Deployment);

    // ------------------------------------------------------------------ Start und Ereignisse

    private static readonly TimeSpan ReconcileUserInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan ReconcileRetryInterval = TimeSpan.FromSeconds(45);

    /// <summary>Beim Start: Port öffnen (nur Admin-PCs), mit den anderen Admin-PCs abgleichen, dann prüfen, ob ein Update ansteht.</summary>
    public async Task StartAsync()
    {
        try
        {
            if (_d.Deployment.Role == Role.Admin)
            {
                try
                {
                    _server.Start(AppConstants.UpdatePackageTcpPort);
                    // Der erste Boot-Call ging raus, bevor der Port offen war: Erst jetzt können andere Admin-PCs hier abgleichen.
                    _d.Announce();
                }
                catch (System.Net.Sockets.SocketException ex)
                {
                    BetriebsLog.Fehler("Update", $"Port {AppConstants.UpdatePackageTcpPort} ist belegt: Dieser PC verteilt keine Updates, bis er neu gestartet wird.", ex);
                }

                _ = LearnAdminPassesAsync(AdminPeers());
                _ = ReconcileQuietlyAsync(ct => _reconcile.RetryUntilSyncedAsync(ReconcileRetryInterval, ct));
                await _reconcile.StartupAsync(_cts.Token);
            }

            await Coordinator.StartAsync(_cts.Token);
            _ = WatchForSilentFailureAsync();
        }
        catch (Exception ex)
        {
            BetriebsLog.Fehler("Update", "Start der Update-Verteilung fehlgeschlagen. Der Alarm ist nicht betroffen.", ex);
        }
    }

    /// <summary>Lebenszeichen eines anderen PCs: Ist es ein Admin-PC und steht der Abgleich noch aus, wird er nachgeholt.</summary>
    public Task OnDeviceSeenAsync(DeviceEntry device) =>
        device.Role == Role.Admin && !device.Removed && device.DeviceId != _d.Settings().DeviceId && _d.Deployment.Role == Role.Admin
            ? Task.WhenAll(
                ReconcileQuietlyAsync(_reconcile.OnAdminSeenAsync),
                LearnAdminPassesAsync([.. AdminPeers().Where(p => p.DeviceId == device.DeviceId)]))
            : Task.CompletedTask;

    // Für die Verteiler der nächsten Freigabe; der andere Admin-PC kann dann schon aus sein.
    private async Task LearnAdminPassesAsync(IReadOnlyList<PeerCandidate> peers)
    {
        try
        {
            var known = _adminPasses.AdminDevices();
            foreach (var peer in peers.Where(p => !known.Contains(p.DeviceId)))
            {
                if (await _client.GetAdminPassAsync(peer.Endpoint, _cts.Token) is { } pass)
                {
                    _adminPasses.Accept(pass);
                }
            }
        }
        catch (Exception ex) when (!_cts.IsCancellationRequested)
        {
            BetriebsLog.Warnung("Update", "Ein Admin-Ausweis konnte nicht übernommen werden. Das wird beim nächsten Lebenszeichen wiederholt.", ex);
        }
        catch (OperationCanceledException)
        {
            // Der Agent wird beendet.
        }
    }

    // Nach dem Start: Ein übernommener Stand (höhere Freigabe oder Stopp) wird angewendet und weitergegeben.
    private async Task ReconcileQuietlyAsync(Func<CancellationToken, Task<ReconcileSummary?>> reconcile)
    {
        try
        {
            if (await reconcile(_cts.Token) is { Adopted: > 0 })
            {
                _d.Announce();
                await Coordinator.RunAsync(_cts.Token);
            }
        }
        catch (Exception ex) when (!_cts.IsCancellationRequested)
        {
            BetriebsLog.Fehler("Update", "Abgleich mit den anderen Admin-PCs fehlgeschlagen. Er wird beim nächsten Lebenszeichen wiederholt.", ex);
        }
        catch (OperationCanceledException)
        {
            // Der Agent wird beendet.
        }
    }

    /// <summary>Wird mit dem Boot-Call eines Peers aufgerufen.</summary>
    public async Task OnAnnouncementAsync(PeerUpdateAnnouncementInfo peer)
    {
        try
        {
            await Coordinator.OnAnnouncementAsync(peer.Announcement, _cts.Token);
        }
        catch (Exception ex) when (!_cts.IsCancellationRequested)
        {
            BetriebsLog.Fehler("Update", "Freigabe eines anderen PCs konnte nicht verarbeitet werden.", ex);
        }
    }

    public async Task OnAlarmEndedAsync()
    {
        try
        {
            Gate.NoteAlarmEnded();
            ShowHeldToast();
            await Coordinator.OnAlarmEnded(_cts.Token);
        }
        catch (Exception ex) when (!_cts.IsCancellationRequested)
        {
            BetriebsLog.Fehler("Update", "Update nach dem Ende eines Alarms konnte nicht fortgesetzt werden.", ex);
        }
    }

    /// <summary>Der Stand für den Boot-Call; <c>null</c>, solange es weder Freigabe noch Sicherheitsliste gibt.</summary>
    public UpdateAnnouncement? Announcement()
    {
        var highest = Approvals.Highest;
        var list = Trust.CurrentList();
        return highest is null && list is null
            ? null
            : new UpdateAnnouncement(highest?.Epoche ?? 0, highest?.Nummer ?? 0, highest?.Gestoppt ?? false, list?.Nummer ?? 0);
    }

    // ------------------------------------------------------------------ Geräte

    private IReadOnlyList<PeerCandidate> AdminPeers()
    {
        var self = _d.Settings().DeviceId;
        var peers = new List<PeerCandidate>();
        foreach (var device in _d.Devices().Where(d => d.Role == Role.Admin && !d.Removed && d.DeviceId != self))
        {
            if (IPAddress.TryParse(device.IpAddress, out var address))
            {
                peers.Add(new PeerCandidate(device.DeviceId, new PeerEndpoint(address, AppConstants.UpdatePackageTcpPort)));
            }
        }

        return peers;
    }

    private static AngenommeneKonfiguration? SignedConfiguration() =>
        KonfigurationsVertrauen.Aktuell?.LadeGespeicherte() is { Gueltig: true } loaded ? loaded.Wert : null;

    private IReadOnlyList<Guid> ActiveConfirmed()
    {
        var self = _d.Settings().DeviceId;
        var since = Approvals.Current()?.Approval.IssuedAt ?? DateTimeOffset.UtcNow.AddDays(-1);
        return [.. _d.Devices().Where(d => !d.Removed && d.DeviceId != self && d.LastSeenUtc >= since && Confirmed.IsConfirmed(d.DeviceId)).Select(d => d.DeviceId)];
    }

    private IReadOnlyList<DeviceView> BuildDeviceViews()
    {
        var self = _d.Settings().DeviceId;
        var since = Approvals.Current()?.Approval.IssuedAt ?? DateTimeOffset.UtcNow.AddDays(-1);
        return
        [
            .. _d.Devices().Where(d => !d.Removed && d.DeviceId != self)
                .Select(d => DeviceView.Aus(d, Confirmed.IsConfirmed(d.DeviceId), d.LastSeenUtc >= since)),
        ];
    }

    private OwnPcRunStatus BuildOwnRun(ServiceStatus? status) =>
        OwnPcRunStatus.Build(
            _d.InstalledVersion(), status?.LastResult, DateTimeOffset.UtcNow,
            since => status is null ? 0 : BetriebsLogFehlerZaehler.Zaehle(AppPaths.RootFolder, since));

    // ------------------------------------------------------------------ Hinweis, Wiederholung, eigenes Update

    // ------------------------------------------------------------------ Meldungen unten rechts

    private string StartMarker => Path.Combine(_folder, "start-toast.json");

    private string ToastKeyFile => Path.Combine(_folder, "result-toast.json");

    private void ShowStartToast(string version)
    {
        if (_d.AlarmActive())
        {
            return;
        }

        try
        {
            var marker = new UpdateStartMarker(version, DateTimeOffset.UtcNow, _d.DashboardOpen(), CurrentSession());
            File.WriteAllText(StartMarker, JsonSerializer.Serialize(marker));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BetriebsLog.Warnung("Update", "Die Markierung für die Meldung „Aktualisiert“ konnte nicht geschrieben werden.", ex);
        }

        ShowToast(UpdateToastKind.Starting);
    }

    private void WithdrawStartToast()
    {
        TryDelete(StartMarker);
        _d.RunOnUi(() => UpdateResultToastWindow.CloseStarting());
    }

    private static int CurrentSession()
    {
        using var process = Process.GetCurrentProcess();
        return process.SessionId;
    }

    private UpdateStartMarker? ReadStartMarker()
    {
        try
        {
            return File.Exists(StartMarker) ? JsonSerializer.Deserialize<UpdateStartMarker>(File.ReadAllText(StartMarker)) : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            BetriebsLog.Warnung("Update", "Die Markierung zum Update-Beginn ist nicht lesbar.", ex);
            return null;
        }
    }

    private void OnResult(UpdateResult result, string key)
    {
        if (ReadToastKey() == key)
        {
            return;
        }

        try
        {
            File.WriteAllText(ToastKeyFile, JsonSerializer.Serialize(new { key }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BetriebsLog.Warnung("Update", "Der Stand der Update-Meldung konnte nicht gespeichert werden.", ex);
        }

        var marker = ReadStartMarker();
        TryDelete(StartMarker);
        BetriebsLog.Info("Update", $"Ergebnis des Updates auf {result.Version}: {(result.Success ? "Erfolg" : "Fehlschlag, alter Stand")}.");
        if (result.Success)
        {
            ShowToast(UpdateToastKind.Done);
        }
        else if (UpdateFollowUp.ShouldReportFailure(result, _d.InstalledVersion(), DateTimeOffset.UtcNow))
        {
            ShowToast(UpdateToastKind.Failed, UpdateToastModel.FailureDetails(result.Version, result.Time, result.Code, _d.SupportContact()));
        }
        else
        {
            return;
        }

        ReopenDashboard(marker, result.Version);
    }

    // Helfer hängt oder ist gescheitert, ohne ein Ergebnis festzuhalten: einmal nach der Frist nachsehen, kein Takt.
    private async Task WatchForSilentFailureAsync()
    {
        try
        {
            if (ReadStartMarker() is not { Version: { } version, At: { } at } marker)
            {
                return;
            }

            var wait = at + UpdateFollowUp.SilenceLimit - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, _cts.Token);
            }

            var status = await new UpdateServiceLink(new UpdateServiceClient()).GetStatusAsync(_cts.Token);
            if (ReadStartMarker() != marker
                || !UpdateFollowUp.IsSilentFailure(marker, status?.LastResult, _d.InstalledVersion(), DateTimeOffset.UtcNow))
            {
                return;
            }

            TryDelete(StartMarker);
            BetriebsLog.Warnung("Update", $"Keine Rückmeldung zum Update auf {version}.");
            ShowToast(UpdateToastKind.Failed, UpdateToastModel.FailureDetails(version, at, code: null, _d.SupportContact()));
            ReopenDashboard(marker, version);
        }
        catch (OperationCanceledException)
        {
            // Der Agent wird beendet.
        }
        catch (Exception ex)
        {
            BetriebsLog.Fehler("Update", "Die Prüfung auf ein Update ohne Rückmeldung ist gescheitert.", ex);
        }
    }

    private void ReopenDashboard(UpdateStartMarker? marker, string version)
    {
        if (!DashboardMayAdminister()
            || !UpdateFollowUp.DashboardWasOpen(
                marker, Approvals.Current()?.Approval, _d.Settings().DeviceId, version, CurrentSession(), DateTimeOffset.UtcNow))
        {
            return;
        }

        _d.RunOnUi(_d.OpenDashboard);
    }

    private string? ReadToastKey()
    {
        try
        {
            if (!File.Exists(ToastKeyFile))
            {
                return null;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(ToastKeyFile));
            return document.RootElement.TryGetProperty("key", out var value) ? value.GetString() : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BetriebsLog.Warnung("Update", "Eine Hilfsdatei der Update-Meldung konnte nicht gelöscht werden.", ex);
        }
    }

    /// <summary>Nie über einem Alarm: Während eines Alarms wird die Meldung zurückgehalten und danach einmal gezeigt, wenn sie noch frisch ist.</summary>
    private void ShowToast(UpdateToastKind kind, string? details = null)
    {
        if (_d.AlarmActive())
        {
            lock (_toastLock)
            {
                _heldToast = (kind, details, DateTimeOffset.UtcNow);
            }

            return;
        }

        _d.RunOnUi(() =>
        {
            try
            {
                if (_d.AlarmActive())
                {
                    lock (_toastLock)
                    {
                        _heldToast = (kind, details, DateTimeOffset.UtcNow);
                    }

                    return;
                }

                new UpdateResultToastWindow(kind, details).Show();
            }
            catch (Exception ex)
            {
                BetriebsLog.Fehler("Update", "Die Update-Meldung konnte nicht angezeigt werden. Das Update und der Alarm sind nicht betroffen.", ex);
            }
        });
    }

    private void ShowHeldToast()
    {
        (UpdateToastKind Kind, string? Details, DateTimeOffset At)? held;
        lock (_toastLock)
        {
            held = _heldToast;
            _heldToast = null;
        }

        if (held is { } toast && DateTimeOffset.UtcNow - toast.At < HeldToastMaxAge)
        {
            ShowToast(toast.Kind, toast.Details);
        }
    }

    private static readonly TimeSpan HeldToastMaxAge = TimeSpan.FromMinutes(10);

    private void ScheduleRecheck(TimeSpan after)
    {
        var old = Interlocked.Exchange(ref _recheck, new System.Threading.Timer(
            _ => _ = RunQuietlyAsync(), null, after < TimeSpan.Zero ? TimeSpan.Zero : after, Timeout.InfiniteTimeSpan));
        old?.Dispose();
    }

    private async Task RunQuietlyAsync()
    {
        try
        {
            await Coordinator.RunAsync(_cts.Token);
        }
        catch (Exception ex) when (!_cts.IsCancellationRequested)
        {
            BetriebsLog.Fehler("Update", "Erneute Prüfung des Updates fehlgeschlagen. Der Alarm ist nicht betroffen.", ex);
        }
    }

    /// <summary>„Aktualisieren“ für diesen PC: Der Admin hat es gerade selbst ausgelöst.</summary>
    private Task<RunResult> StartOwnUpdateAsync(string version, CancellationToken ct) => Coordinator.RunAsync(ct);

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        _recheck?.Dispose();
        await _server.DisposeAsync();
        _cts.Dispose();
    }
}
