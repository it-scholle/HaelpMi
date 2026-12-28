using System.Text.Json;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

public sealed record PeerCandidate(Guid DeviceId, PeerEndpoint Endpoint);

public sealed class UpdateCoordinatorOptions
{
    /// <summary>Wann ein wartender PC es erneut versucht, wenn bis dahin nichts Neues gemeldet wurde (nur solange ein Update aussteht).</summary>
    public TimeSpan RecheckAfter { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>Obergrenze der Wiederholungen je Freigabe; danach wartet der PC auf die nächste Meldung oder den nächsten Start.</summary>
    public int MaxRechecks { get; init; } = 12;

    /// <summary>Wann es nach einer Ablehnung durch den Dienst wegen eines Alarms erneut versucht wird (Ende des Alarms löst es ohnehin aus).</summary>
    public TimeSpan AlarmRetryAfter { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>So lange darf die Beginn-Meldung die Übergabe an den Dienst höchstens aufhalten.</summary>
    public TimeSpan StartSendTimeout { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>So lange bleibt die Meldung „wird eingespielt“ mindestens sichtbar, bevor der Dienst den Agent beendet.</summary>
    public TimeSpan StartNoticeTime { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Abstand zwischen zwei Zustellversuchen der Beginn-Meldung innerhalb dieser Frist.</summary>
    public TimeSpan StartSendRetryAfter { get; init; } = TimeSpan.FromMilliseconds(500);
}

public sealed class UpdateCoordinatorDeps
{
    public required Guid Self { get; init; }

    public required Func<UpdateGeraet> Device { get; init; }

    public required Anbieterschluesselsatz ProviderKeys { get; init; }

    public required ApprovalStore Approvals { get; init; }

    public required PackageStore Packages { get; init; }

    public required ReportBook Reports { get; init; }

    public required ReportSigner ReportSigner { get; init; }

    public required TrustListSync TrustList { get; init; }

    public required DistributionClient Client { get; init; }

    /// <summary>Bekannte Admin-PCs mit Adresse, ohne diesen PC.</summary>
    public required Func<IReadOnlyList<PeerCandidate>> AdminPeers { get; init; }

    /// <summary>Bestätigte PCs, die sich seit der Freigabe gemeldet haben, ohne diesen PC.</summary>
    public required Func<IReadOnlyList<Guid>> ActiveConfirmedDevices { get; init; }

    public required IConfirmedDevices Confirmed { get; init; }

    public required UpdateGate Gate { get; init; }

    public required IUpdateServiceLink Service { get; init; }

    /// <summary>Nur auf Admin-PCs: bestätigt die Aktualität ohne Netzweg, wenn dieser PC in der Freigabe als Verteiler steht.</summary>
    public FreshnessAnswerer? LocalAnswerer { get; init; }

    /// <summary>Meldet, dass die Installation gleich beginnt (Meldung am PC); wird vor der Übergabe an den Dienst aufgerufen und darf nie blockieren.</summary>
    public Action<string>? InstallStarting { get; init; }

    /// <summary>Der Dienst hat nach der Beginn-Meldung doch abgelehnt (z. B. beschäftigt): Die Markierung für die Fehlermeldung entfällt.</summary>
    public Action? InstallAborted { get; init; }

    /// <summary>Meldet ein neues Ergebnis des Dienstes samt eindeutigem Schlüssel; kann bei erneutem Versuch zu derselben Meldung mehrfach kommen.</summary>
    public Action<UpdateResult, string>? ResultAvailable { get; init; }

    /// <summary>Ob noch ein Update-Ergebnis aussteht: Der Start wurde gemeldet, das Ende noch nicht.</summary>
    public Func<bool>? ResultExpected { get; init; }

    /// <summary>Stößt einen einmaligen späteren Versuch an. Nie ein fester Takt: Es läuft nur, solange ein Update aussteht.</summary>
    public required Action<TimeSpan> ScheduleRecheck { get; init; }

    public required Func<TimeSpan, CancellationToken, Task> Delay { get; init; }

    public required string StateFile { get; init; }

    public required TimeProvider Clock { get; init; }

    public IUpdateAudit Audit { get; init; } = NullUpdateAudit.Instance;

    public UpdateCoordinatorOptions Options { get; init; } = new();
}

public enum RunStep
{
    Busy,
    NoApproval,
    Stopped,
    ServiceUnavailable,
    UpToDate,
    VersionFailedBefore,
    NeedsEarlierVersion,
    NoSource,
    WaitingForWave,
    Halted,
    WaitingForAlarmEnd,

    /// <summary>Der Dienst hat das Update angenommen und beginnt jetzt; der Agent wird dabei beendet und neu gestartet.</summary>
    HandedToService,

    ServiceRefused,
}

public sealed record RunResult(RunStep Step, string? Version = null, RejectionKind? Rejection = null);

/// <summary>
/// Der Ablauf auf jedem PC vom Hinweis „es gibt eine Freigabe“ bis zur Übergabe an den Update-Dienst: Freigabe holen und prüfen,
/// Paket wählen (Brückenversion zuerst), Welle abwarten, nie während eines Alarms und der Sperrzeit danach, ohne Hinweis am PC, Abruf vom Admin-PC,
/// Übergabe samt Aktualitätsprüfung. Danach installiert der Dienst; das Ergebnis meldet der Agent nach dem Neustart
/// (<see cref="PublishPendingResultAsync"/>). Ausgelöst wird er nur von Ereignissen (Start, Boot-Call eines Peers, Ende eines
/// Alarms); im Leerlauf ohne ausstehendes Update läuft nichts.
/// </summary>
public sealed class UpdateCoordinator(UpdateCoordinatorDeps d)
{
    private bool _startAnnounced;
    private readonly SemaphoreSlim _single = new(1, 1);
    private int _rechecks;
    private string? _recheckFor;
    private volatile bool _waiting;
    private volatile bool _waitingForAlarmEnd;

    /// <summary>Ein Update steht für diesen PC an und beginnt erst nach dem Alarm bzw. der Sperrzeit danach.</summary>
    public bool WaitingForAlarmEnd => _waitingForAlarmEnd && d.Approvals.Current() is { Approval.Stopped: false };

    /// <summary>Vom Boot-Call eines Peers: Gibt es eine neuere Freigabe oder Vertrauensliste, wird sie geholt und geprüft.</summary>
    public async Task OnAnnouncementAsync(UpdateAnnouncement announcement, CancellationToken ct)
    {
        var changed = false;
        if (announcement.TrustListNumber > (d.TrustList.CurrentList()?.Nummer ?? 0))
        {
            changed |= await FetchTrustListAsync(ct);
        }

        var theirs = new FreigabeStand(announcement.ApprovalEpoch, announcement.ApprovalNumber, announcement.Stopped);
        if (announcement.ApprovalEpoch > 0 && (d.Approvals.Highest is not { } own || theirs.CompareTo(own) > 0))
        {
            changed |= await FetchApprovalAsync(ct);
        }

        if (changed || _waiting)
        {
            await RunAsync(ct);
        }
    }

    /// <summary>Vom Start des Agents: Vertrauensliste an den Dienst, Ergebnis des letzten Updates melden, dann prüfen.</summary>
    public async Task StartAsync(CancellationToken ct)
    {
        if (d.TrustList.CurrentBytes() is { } list)
        {
            await d.Service.SubmitTrustListAsync(list, ct);
        }

        await RunAsync(ct);
    }

    public Task OnAlarmEnded(CancellationToken ct) => _waiting ? RunAsync(ct) : Task.CompletedTask;

    public async Task<RunResult> RunAsync(CancellationToken ct)
    {
        if (!await _single.WaitAsync(0, ct))
        {
            return new RunResult(RunStep.Busy);
        }

        try
        {
            await PublishPendingResultAsync(ct);
            var result = await RunCoreAsync(ct);
            LogStep(result);
            if (_resultRecheckDue)
            {
                // Ein späterer Recheck aus RunCoreAsync ersetzt den Timer; der kürzere gilt, die Welle plant sich beim nächsten Lauf neu.
                d.ScheduleRecheck(ResultRecheckAfter);
            }

            _waitingForAlarmEnd = result.Step == RunStep.WaitingForAlarmEnd;
            _waiting = result.Step is RunStep.WaitingForWave or RunStep.WaitingForAlarmEnd
                or RunStep.NoSource or RunStep.ServiceRefused;
            return result;
        }
        catch
        {
            _waitingForAlarmEnd = false;
            throw;
        }
        finally
        {
            _single.Release();
        }
    }

    private static readonly TimeSpan ResultRecheckAfter = TimeSpan.FromSeconds(15);
    private const int MaxResultRechecks = 8;
    private int _resultRechecks;
    private bool _resultRecheckDue;

    // Ohne diese Zeile ist nicht erkennbar, auf welchen PC ein wartender PC in der Welle wartet.
    private void LogWaveWait(string version)
    {
        var active = d.ActiveConfirmedDevices();
        var reports = d.Reports.Reports().Where(r => r.Report.Version == version).ToList();
        BetriebsLog.Info("Update",
            $"Welle: wartet. Aktive bestätigte PCs: {string.Join(", ", active)}; Meldungen zu {version}: {reports.Count} (Erfolg: {reports.Count(r => r.Report.Success)}, bestätigt: {reports.Count(r => r.Confirmed)}).");
    }

    private (RunStep Step, string? Version)? _lastLogged;

    // Nur bei einem Wechsel, sonst eine Zeile je Prüfung; ohne diese Zeile ist nicht erkennbar, worauf ein PC mit ausstehendem Update wartet.
    private void LogStep(RunResult result)
    {
        if (_lastLogged == (result.Step, result.Version))
        {
            return;
        }

        _lastLogged = (result.Step, result.Version);
        BetriebsLog.Info("Update", $"Verteilung: Schritt {result.Step}, Version {result.Version ?? "-"}.");
    }

    private async Task<RunResult> RunCoreAsync(CancellationToken ct)
    {
        if (d.Approvals.Current() is not { } current)
        {
            return new RunResult(RunStep.NoApproval);
        }

        var approval = current.Approval;
        if (approval.Stopped)
        {
            return new RunResult(RunStep.Stopped);
        }

        if (await d.Service.GetStatusAsync(ct) is not { UpdatesPossible: true } status)
        {
            BetriebsLog.Warnung("Update", "Der Update-Dienst nimmt keine Updates an (nicht erreichbar, Vertrauensliste fehlt oder Ordner unsicher).");
            return new RunResult(RunStep.ServiceUnavailable);
        }

        var picked = await PickPackageAsync(current, status, ct);
        if (picked.Result is { } early)
        {
            return early;
        }

        var package = picked.Package!;
        var version = package.Manifest.Version;
        if (approval.Scope == ApprovalScope.AllDevices)
        {
            await RefreshReportsAsync(ct);
            switch (WavePolicy.Decide(
                d.Self, d.Confirmed.IsConfirmed(d.Self), d.ActiveConfirmedDevices(), d.Reports.Reports(), version, current.ContentSha256, current.Approval.Epoch, current.Approval.Number, d.Confirmed.Count))
            {
                case WaveDecision.Halted:
                    d.Audit.Record("update.distribution.halted-seen", version, "Dieser PC aktualisiert nicht");
                    return new RunResult(RunStep.Halted, version);
                case WaveDecision.Done:
                    return new RunResult(RunStep.UpToDate, version);
                case WaveDecision.Wait:
                    LogWaveWait(version);
                    return Recheck(version, new RunResult(RunStep.WaitingForWave, version), d.Options.RecheckAfter);
            }
        }

        if (d.Gate.Decide() is { Step: GateStep.WaitForAlarmEnd } blocked)
        {
            return blocked.Until is { } until
                ? Recheck(version, new RunResult(RunStep.WaitingForAlarmEnd, version), until - d.Clock.GetUtcNow() + TimeSpan.FromSeconds(1), countsAgainstLimit: false)
                : new RunResult(RunStep.WaitingForAlarmEnd, version);
        }

        if (approval.Scope == ApprovalScope.AllDevices)
        {
            await d.Delay(d.Gate.NextJitter(), ct);
        }

        if (!await EnsurePackageAsync(package, ct))
        {
            return Recheck(version, new RunResult(RunStep.NoSource, version), d.Options.RecheckAfter);
        }

        // Ein Alarm kann während Jitter und Abruf begonnen haben.
        if (d.Gate.Decide() is { Step: GateStep.WaitForAlarmEnd } late)
        {
            return late.Until is { } until
                ? Recheck(version, new RunResult(RunStep.WaitingForAlarmEnd, version), until - d.Clock.GetUtcNow() + TimeSpan.FromSeconds(1), countsAgainstLimit: false)
                : new RunResult(RunStep.WaitingForAlarmEnd, version);
        }

        // Zurückgenommen wird nur, was dieser Versuch selbst gemeldet hat.
        _sentStart = null;
        await using var file = d.Packages.OpenPackage(version)!;
        var reply = await d.Service.InstallAsync(package.ManifestFile, current.Envelope, file, RequestFreshnessAsync, () => AlarmBlockedBeforeStopAsync(version, ct), ct);
        if (!reply.Ok && _startAnnounced)
        {
            _startAnnounced = false;
            d.InstallAborted?.Invoke();
        }

        if (!reply.Ok)
        {
            await WithdrawStartAsync(ct);
        }

        d.Audit.Record("update.install.requested", version, reply.Ok ? "OK" : reply.Rejection?.ToString() ?? "Fehler");
        return reply.Ok
            ? new RunResult(RunStep.HandedToService, version)
            : reply.Rejection == RejectionKind.AlarmActive
                ? Recheck(version, new RunResult(RunStep.WaitingForAlarmEnd, version), d.Options.AlarmRetryAfter, countsAgainstLimit: false)
                : Recheck(version, new RunResult(RunStep.ServiceRefused, version, reply.Rejection), d.Options.RecheckAfter);
    }

    // Die Meldung „wird eingespielt“ kommt erst mit der letzten Freigabe des Dienstes, damit sie nie vor einem abgelehnten Versuch erscheint.
    private async Task<bool> AlarmBlockedBeforeStopAsync(string version, CancellationToken ct)
    {
        if (d.Gate.AlarmBlocked())
        {
            return true;
        }

        // Vor der Antwort an den Dienst: Danach beendet er den Agent.
        await SendStartAsync(version, ct);

        // Ein Alarm kann während der Zustellung begonnen haben.
        var blocked = d.Gate.AlarmBlocked();
        if (!blocked)
        {
            _startAnnounced = true;
            d.InstallStarting?.Invoke(version);
            await d.Delay(d.Options.StartNoticeTime, CancellationToken.None);
            blocked = d.Gate.AlarmBlocked();
        }

        return blocked;
    }

    private UpdateStart? _sentStart;

    private string PendingStartFile => d.StateFile + ".start";

    // Auf einem Admin-PC kennt die eigene Ansicht den Lauf vom Update-Dienst; gemeldet wird er den anderen Admin-PCs.
    private async Task SendStartAsync(string version, CancellationToken ct)
    {
        var highest = d.Approvals.Highest;
        var start = new UpdateStart(
            d.Self, version, d.Reports.NextSequence(d.Self), d.Clock.GetUtcNow().ToUnixTimeMilliseconds(), Aborted: false,
            highest?.Epoche ?? 0, highest?.Nummer ?? 0);
        if (d.AdminPeers().Count == 0 || d.ReportSigner.Sign(start) is not { } envelope)
        {
            return;
        }

        _sentStart = start;
        DeletePending(PendingWithdrawalFile);
        if (!await DeliverAsync(envelope, ct))
        {
            // Der neue Agent stellt sie nach, solange der Dienst noch am selben Update arbeitet.
            WritePending(PendingStartFile, envelope);
        }
    }

    private async Task WithdrawStartAsync(CancellationToken ct)
    {
        if (_sentStart is not { } start)
        {
            return;
        }

        _sentStart = null;
        DeletePending(PendingStartFile);
        if (d.ReportSigner.Sign(start with { Aborted = true }) is { } envelope && !await DeliverAsync(envelope, ct))
        {
            WritePending(PendingWithdrawalFile, envelope);
        }
    }

    private string PendingWithdrawalFile => d.StateFile + ".abort";

    /// <returns><c>true</c>, wenn mindestens ein Admin-PC die Meldung innerhalb der Frist angenommen hat.</returns>
    private async Task<bool> DeliverAsync(byte[] envelope, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(d.Options.StartSendTimeout);
        try
        {
            while (true)
            {
                // Ein ausgeschalteter zweiter Admin-PC darf die Annahme durch den ersten nicht verwerfen: jeder Abruf endet für sich.
                var replies = await Task.WhenAll(d.AdminPeers().Select(p => PostStartAsync(p, envelope, limit.Token, ct)));
                if (replies.Any(r => r.Ok))
                {
                    return true;
                }

                // Eine Ablehnung ändert sich durch Wiederholen nicht (z. B. Admin-PC mit älterer Version).
                if (replies.Length == 0 || replies.All(r => r.Rejection is not null))
                {
                    return false;
                }

                await Task.Delay(d.Options.StartSendRetryAfter, limit.Token);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            BetriebsLog.Info("Update", "Die Beginn-Meldung erreichte in der Frist keinen Admin-PC.");
            return false;
        }
    }

    private async Task<PeerReply> PostStartAsync(PeerCandidate peer, byte[] envelope, CancellationToken limit, CancellationToken ct)
    {
        try
        {
            return await d.Client.PostReportAsync(peer.Endpoint, envelope, limit);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return PeerReply.NetworkFailure;
        }
    }

    private async Task RepeatPendingStartAsync(ServiceStatus status, CancellationToken ct)
    {
        // Ist der Dienst fertig, ersetzt das Ergebnis den Beginn; eine Rücknahme bleibt dagegen nötig, denn es gibt kein Ergebnis.
        if (status.UpdatePhase is not { Length: > 0 })
        {
            DeletePending(PendingStartFile);
        }

        await RepeatPendingAsync(PendingStartFile, ct);
        await RepeatPendingAsync(PendingWithdrawalFile, ct);
    }

    private async Task RepeatPendingAsync(string path, CancellationToken ct)
    {
        try
        {
            if (File.Exists(path) && await DeliverAsync(await File.ReadAllBytesAsync(path, ct), ct))
            {
                DeletePending(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BetriebsLog.Warnung("Update", "Eine vorgemerkte Beginn-Meldung konnte nicht gelesen werden.", ex);
        }
    }

    private void WritePending(string path, byte[] envelope)
    {
        try
        {
            File.WriteAllBytes(path, envelope);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            BetriebsLog.Warnung("Update", "Die Beginn-Meldung konnte nicht vorgemerkt werden.", ex);
        }
    }

    private void DeletePending(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
        {
            BetriebsLog.Warnung("Update", "Die vorgemerkte Beginn-Meldung konnte nicht gelöscht werden.", ex);
        }
    }

    // Wartezeiten wegen eines Alarms zählen nicht gegen die Obergrenze: Sie enden von selbst und dürfen das Update nicht liegen lassen.
    private RunResult Recheck(string version, RunResult result, TimeSpan after, bool countsAgainstLimit = true)
    {
        if (_recheckFor != version)
        {
            _recheckFor = version;
            _rechecks = 0;
        }

        if (!countsAgainstLimit || _rechecks++ < d.Options.MaxRechecks)
        {
            d.ScheduleRecheck(after < TimeSpan.Zero ? TimeSpan.Zero : after);
        }

        return result;
    }

    private sealed record Picked(RunResult? Result, PickedPackage? Package);

    private sealed record PickedPackage(UpdateManifest Manifest, byte[] ManifestFile, ApprovedPackage Approved);

    /// <summary>Das nächste freigegebene Paket, das dieser PC braucht: zuerst die Brückenversion, dann die aktuelle.</summary>
    private async Task<Picked> PickPackageAsync(StoredApproval current, ServiceStatus status, CancellationToken ct)
    {
        var device = d.Device();
        var anyEligibleSource = true;
        foreach (var package in current.Approval.Packages.OrderBy(p => p.Version, VersionComparer.Instance))
        {
            var file = d.Packages.Has(package.Version) ? d.Packages.ReadManifest(package.Version) : await FetchManifestAsync(package, ct);
            if (file is null || !string.Equals(UpdateApproval.Sha256Hex(file), package.ManifestSha256, StringComparison.Ordinal))
            {
                anyEligibleSource = false;
                continue;
            }

            var authentic = UpdateManifestPruefer.PruefeEchtheit(file, d.ProviderKeys);
            if (!authentic.Gueltig || authentic.Manifest!.Version != package.Version)
            {
                d.Audit.Record("update.manifest.rejected", package.Version, authentic.Grund?.ToString() ?? "Version");
                continue;
            }

            var fit = UpdateManifestPruefer.PruefeFuerGeraet(authentic.Manifest, device);
            if (fit.Gueltig)
            {
                return status.FailedVersions.Contains(package.Version)
                    ? new Picked(new RunResult(RunStep.VersionFailedBefore, package.Version), null)
                    : new Picked(null, new PickedPackage(authentic.Manifest, file, package));
            }

            if (fit.Grund == UpdateAblehnung.AusgangsversionZuAlt)
            {
                return new Picked(new RunResult(RunStep.NeedsEarlierVersion, package.Version), null);
            }
        }

        return new Picked(new RunResult(anyEligibleSource ? RunStep.UpToDate : RunStep.NoSource), null);
    }

    private async Task<byte[]?> FetchManifestAsync(ApprovedPackage package, CancellationToken ct)
    {
        foreach (var peer in d.AdminPeers())
        {
            var reply = await d.Client.GetManifestAsync(peer.Endpoint, package.Version, ct);
            if (reply.Ok && string.Equals(UpdateApproval.Sha256Hex(reply.Payload), package.ManifestSha256, StringComparison.Ordinal))
            {
                return reply.Payload;
            }
        }

        return null;
    }

    /// <summary>Stellt sicher, dass das geprüfte Paket lokal liegt; lädt es sonst von einem Admin-PC, fortsetzbar.</summary>
    private async Task<bool> EnsurePackageAsync(PickedPackage picked, CancellationToken ct)
    {
        var version = picked.Manifest.Version;
        if (d.Packages.Has(version) && IsIntact(version, picked.Manifest))
        {
            return true;
        }

        foreach (var peer in d.AdminPeers())
        {
            Directory.CreateDirectory(d.Packages.FolderFor(version));
            DownloadResult result;
            await using (var part = new FileStream(d.Packages.PartFile(version), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                result = await d.Client.DownloadPackageAsync(peer.Endpoint, version, picked.Manifest.Groesse, part, ct);
            }

            if (result.Outcome != DownloadOutcome.Complete)
            {
                if (result.Outcome == DownloadOutcome.WrongSize)
                {
                    d.Packages.DiscardPart(version);
                }

                continue;
            }

            await using (var part = File.OpenRead(d.Packages.PartFile(version)))
            {
                if (!UpdateManifestPruefer.PruefePaket(picked.Manifest, part).Gueltig)
                {
                    d.Audit.Record("update.package.rejected", version, "PaketVeraendert");
                    d.Packages.DiscardPart(version);
                    continue;
                }
            }

            d.Packages.Commit(version, picked.ManifestFile);
            d.Audit.Record("update.package.downloaded", version, $"von={peer.DeviceId:D}");
            return true;
        }

        return false;
    }

    private bool IsIntact(string version, UpdateManifest manifest)
    {
        using var file = d.Packages.OpenPackage(version);
        return file is not null && UpdateManifestPruefer.PruefePaket(manifest, file).Gueltig;
    }

    private async Task<byte[]> RequestFreshnessAsync(byte[] challenge, CancellationToken ct)
    {
        if (d.Approvals.Current() is not { } current)
        {
            return [];
        }

        if (d.LocalAnswerer?.Answer(challenge, d.Self, current.ContentSha256) is { Envelope: { } own })
        {
            return own;
        }

        foreach (var peer in d.AdminPeers())
        {
            var reply = await d.Client.RequestFreshnessAsync(peer.Endpoint, challenge, current.ContentSha256, ct);
            if (reply.Ok)
            {
                return reply.Payload;
            }
        }

        return [];
    }

    private async Task<bool> FetchApprovalAsync(CancellationToken ct)
    {
        foreach (var peer in d.AdminPeers())
        {
            var reply = await d.Client.GetApprovalAsync(peer.Endpoint, ct);
            if (reply.Ok && d.Approvals.Offer(reply.Payload).Outcome == OfferOutcome.Accepted)
            {
                _rechecks = 0;
                return true;
            }
        }

        return false;
    }

    private async Task<bool> FetchTrustListAsync(CancellationToken ct)
    {
        foreach (var peer in d.AdminPeers())
        {
            var reply = await d.Client.GetTrustListAsync(peer.Endpoint, ct);
            if (reply.Ok && (await d.TrustList.AcceptAsync(reply.Payload, ct)).Outcome == TrustListOutcome.Accepted)
            {
                return true;
            }
        }

        return false;
    }

    private async Task RefreshReportsAsync(CancellationToken ct)
    {
        foreach (var peer in d.AdminPeers())
        {
            if (await d.Client.GetReportsAsync(peer.Endpoint, ct) is { } envelopes)
            {
                foreach (var envelope in envelopes)
                {
                    d.Reports.Accept(envelope);
                }
            }
        }
    }

    /// <summary>
    /// Meldet den Ausgang des letzten Updates (Erfolg oder Fehlercode des Helfers), signiert mit dem Geräteschlüssel. Eine Meldung
    /// geht nur einmal hinaus; erreicht sie keinen Admin-PC, bleibt sie vorgemerkt und wird beim nächsten Anlass wiederholt.
    /// Ablehnungen des Dienstes (z. B. fehlende Aktualitätsantwort) sind kein gescheitertes Update und werden nie gemeldet.
    /// </summary>
    public async Task PublishPendingResultAsync(CancellationToken ct)
    {
        _resultRecheckDue = false;
        if (await d.Service.GetStatusAsync(ct) is not { } status)
        {
            AwaitResult();
            return;
        }

        await RepeatPendingStartAsync(status, ct);
        if (status.LastResult is not { } result)
        {
            AwaitResult();
            return;
        }

        // Bei einem zweistufigen Update (Brückenversion, dann Nachfolger) startet der neue Agent, bevor der Dienst das Ergebnis der letzten
        // Stufe geschrieben hat; ohne weiteren Anlass bliebe die Meldung aus und die übrigen PCs warteten in der Welle auf diesen PC.
        var key = $"{result.Version}|{result.Time:O}";
        var alreadyReported = ReadReportedKey() == key;
        if (status.InstalledVersion is { } installed && UpdateApproval.IsVersion(installed)
            && VersionComparer.Instance.Compare(result.Version, installed) < 0)
        {
            ScheduleResultRecheck();
        }
        else if (alreadyReported)
        {
            AwaitResult();
        }
        else
        {
            _resultRechecks = 0;
        }

        if (alreadyReported)
        {
            BetriebsLog.Info("Update", $"Kein neues Ergebnis zu melden (letztes Ergebnis des Dienstes: Version {result.Version}, installiert: {status.InstalledVersion}).");
            return;
        }

        d.ResultAvailable?.Invoke(result, key);

        var highest = d.Approvals.Highest;
        var report = new UpdateReport(
            d.Self, result.Version, result.Success, result.Success ? "OK" : result.Code, d.Reports.NextSequence(d.Self),
            highest?.Epoche ?? 0, highest?.Nummer ?? 0);
        if (!UpdateApproval.IsVersion(report.Version) || d.ReportSigner.Sign(report) is not { } envelope)
        {
            return;
        }

        var delivered = d.Reports.Accept(envelope).Outcome == ReportOutcome.Accepted && d.Reports.For(d.Self) is not null;
        var reachedAdmin = false;
        foreach (var peer in d.AdminPeers())
        {
            reachedAdmin |= (await d.Client.PostReportAsync(peer.Endpoint, envelope, ct)).Ok;
        }

        d.Audit.Record(result.Success ? "update.result.success" : "update.result.failed", result.Version, result.Success ? "OK" : result.Code);
        if (reachedAdmin || d.AdminPeers().Count == 0 && delivered)
        {
            File.WriteAllText(d.StateFile, JsonSerializer.Serialize(new { lastReported = key }));
        }
    }

    // Der Helfer schreibt das Ergebnis erst nach dem Selbsttest, der neue Agent fragt aber schon beim Start. Ohne diesen zweiten
    // Blick fehlt die Meldung „Aktualisiert“ bis zum nächsten Anlass.
    private void AwaitResult()
    {
        if (d.ResultExpected?.Invoke() == true)
        {
            ScheduleResultRecheck();
        }
    }

    private void ScheduleResultRecheck()
    {
        if (_resultRechecks++ < MaxResultRechecks)
        {
            _resultRecheckDue = true;
            d.ScheduleRecheck(ResultRecheckAfter);
        }
    }

    private string? ReadReportedKey()
    {
        try
        {
            return File.Exists(d.StateFile) && JsonDocument.Parse(File.ReadAllText(d.StateFile)).RootElement.TryGetProperty("lastReported", out var value)
                ? value.GetString()
                : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }
}
