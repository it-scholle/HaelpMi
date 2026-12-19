using System.Diagnostics;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateArea;

public sealed class UpdateAreaDeps
{
    public required Guid Self { get; init; }

    /// <summary>Dieser PC hat die Rolle Admin.</summary>
    public required Func<bool> IsAdminPc { get; init; }

    /// <summary>Dieses Windows-Konto besitzt den Admin-Schlüssel dieses PCs.</summary>
    public required Func<bool> CanAdminister { get; init; }

    public required ApprovalStore Approvals { get; init; }
    public required ApprovalIssuer Issuer { get; init; }
    public required PackageStore Packages { get; init; }
    public required Anbieterschluesselsatz ProviderKeys { get; init; }
    public required TrustListSync TrustList { get; init; }
    public required ReportBook Reports { get; init; }
    public required WaveHalt Halt { get; init; }
    public required IConfirmedDevices Confirmed { get; init; }
    public required IUpdateServiceLink Service { get; init; }

    /// <summary>Die anderen PCs, wie der Agent sie kennt. Dieser PC steht nicht darin.</summary>
    public required Func<IReadOnlyList<DeviceView>> Devices { get; init; }

    public required Func<string> OwnName { get; init; }
    public required Func<string> OwnRoom { get; init; }
    public required Func<string> InstalledVersion { get; init; }
    /// <summary>Baut den Lauf dieses PCs aus dem schon abgefragten Dienststand (<c>null</c>: Dienst nicht erreichbar); darf nicht selbst auf den Dienst warten.</summary>
    public required Func<ServiceStatus?, OwnPcRunStatus> OwnRun { get; init; }

    /// <summary>Fingerabdrücke der Admin-PCs, die das Update ausliefern; mindestens der eigene.</summary>
    public required Func<IReadOnlyList<Fingerabdruck>> Distributors { get; init; }

    /// <summary>Beginnt das Update auf diesem PC (ohne Hinweisfenster: Der Admin hat es gerade selbst ausgelöst).</summary>
    public required Func<string, CancellationToken, Task<RunResult>> StartOwnUpdate { get; init; }

    /// <summary>Gibt den neuen Stand den anderen PCs bekannt (Boot-Call).</summary>
    public required Action Announce { get; init; }

    public required Func<int> AdminPcCount { get; init; }
    public required Func<bool> Synced { get; init; }
    public Func<string?> SupportContact { get; init; } = () => null;
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Frist für die Abfrage des Update-Dienstes; danach gilt er als nicht erreichbar.</summary>
    public TimeSpan ServiceTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Frist für den ganzen Stand; danach liefert der Bereich keinen Stand, statt endlos zu laden.</summary>
    public TimeSpan SnapshotTimeout { get; init; } = TimeSpan.FromSeconds(20);
}

/// <summary>
/// Alles, was der Bereich „Updates“ im Dashboard tut, auf der Seite des Agents (der allein Schlüssel, Ablage und Netz hält):
/// Dateien prüfen und einlesen, freigeben, anhalten, erneut freigeben, Sicherheitsliste einlesen und den Stand als
/// <see cref="UpdateAreaSnapshot"/> liefern. Texte entstehen erst in den Fenstern.
/// </summary>
public sealed class UpdateAreaService
{
    private readonly UpdateAreaDeps _d;
    private readonly object _lock = new();
    private ConflictInfo? _conflict;

    public UpdateAreaService(UpdateAreaDeps deps)
    {
        _d = deps;
        _d.Approvals.Conflicted += OnConflict;
    }

    public async Task<UpdateAreaReply> HandleAsync(UpdateAreaRequest request, CancellationToken ct)
    {
        switch (request.Action)
        {
            case UpdateAreaAction.GetSnapshot:
                return await GetSnapshotReplyAsync(ct);
            case UpdateAreaAction.CheckFiles:
                return CheckFiles(request);
            case UpdateAreaAction.ImportFiles:
                return await ImportAsync(request, ct);
            case UpdateAreaAction.ApproveThisPc:
                return await ApproveThisPcAsync(ct);
            case UpdateAreaAction.ApproveDevice:
                return await ApproveDeviceAsync(request.DeviceId, ct);
            case UpdateAreaAction.ApproveAll:
                return await ApproveAllAsync(ct);
            case UpdateAreaAction.Stop:
                return await IssueAsync(() => _d.Issuer.Stop(), ct);
            case UpdateAreaAction.Resign:
                return await IssueAsync(() => _d.Issuer.Resign(), ct);
            case UpdateAreaAction.CheckTrustList:
                return CheckTrustList(request);
            case UpdateAreaAction.AcceptTrustList:
                return await AcceptTrustListAsync(request, ct);
            default:
                return new UpdateAreaReply(UpdateAreaCode.Failed);
        }
    }

    /// <summary>Der Stand mit Gesamtfrist: Bei Fehler oder Zeitüberschreitung kommt <see cref="UpdateAreaCode.Failed"/>, die Anzeige zeigt dann „nicht verfügbar“.</summary>
    private async Task<UpdateAreaReply> GetSnapshotReplyAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_d.SnapshotTimeout);
        try
        {
            var work = Task.Run(() => SnapshotAsync(limit.Token), CancellationToken.None);
            var done = await Task.WhenAny(work, Task.Delay(_d.SnapshotTimeout, ct));
            if (done == work)
            {
                return new UpdateAreaReply(UpdateAreaCode.Ok, await work);
            }

            limit.Cancel();
            _ = work.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            BetriebsLog.Warnung("Update", $"Stand des Bereichs Updates nach {watch.ElapsedMilliseconds} ms abgebrochen (Frist {_d.SnapshotTimeout.TotalSeconds:0} s).");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            BetriebsLog.Warnung("Update", $"Stand des Bereichs Updates nach {watch.ElapsedMilliseconds} ms abgebrochen.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            BetriebsLog.Fehler("Update", "Stand des Bereichs Updates konnte nicht erstellt werden.", ex);
        }

        return new UpdateAreaReply(UpdateAreaCode.Failed, Detail: "SnapshotTimeoutOrError");
    }

    /// <summary>Fragt den Update-Dienst mit Frist; ohne Antwort gilt er als nicht erreichbar (<c>null</c>), der Bereich lädt trotzdem.</summary>
    private async Task<ServiceStatus?> ServiceStatusAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_d.ServiceTimeout);
        try
        {
            var query = _d.Service.GetStatusAsync(limit.Token);
            var done = await Task.WhenAny(query, Task.Delay(_d.ServiceTimeout, ct));
            if (done == query)
            {
                var status = await query;
                LogStep("Update-Dienst", watch, status is null ? "nicht erreichbar" : "erreichbar");
                return status;
            }

            limit.Cancel();
            _ = query.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            BetriebsLog.Warnung("Update", $"Update-Dienst antwortet nicht innerhalb von {_d.ServiceTimeout.TotalSeconds:0} s; der Stand wird ohne ihn gezeigt.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            BetriebsLog.Warnung("Update", "Update-Dienst nicht abfragbar; der Stand wird ohne ihn gezeigt.", ex);
        }

        return null;
    }

    private static void LogStep(string step, Stopwatch watch, string result)
    {
        var text = $"Stand Updates, Schritt {step}: {watch.ElapsedMilliseconds} ms ({result})";
        if (watch.ElapsedMilliseconds >= 1000)
        {
            BetriebsLog.Info("Update", text);
        }
        else
        {
            BetriebsLog.Debug("Update", text);
        }
    }

    private T Timed<T>(string step, Func<T> work)
    {
        var watch = Stopwatch.StartNew();
        var result = work();
        LogStep(step, watch, "ok");
        return result;
    }

    private UpdateAreaCode? NotAllowed() =>
        !_d.IsAdminPc() ? UpdateAreaCode.NotAdmin : !_d.CanAdminister() ? UpdateAreaCode.NoAdminKey : null;

    // ---------------------------------------------------------------- Einlesen

    private UpdateAreaReply CheckFiles(UpdateAreaRequest request)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        var main = _d.Packages.Check(request.Manifest ?? "", request.Package ?? "");
        if (!main.Success)
        {
            return FromImportFailure(main);
        }

        var bridge = BridgeNeeded(main.Manifest!);
        return new UpdateAreaReply(UpdateAreaCode.Ok, Version: main.Manifest!.Version, BridgeVersion: bridge);
    }

    private async Task<UpdateAreaReply> ImportAsync(UpdateAreaRequest request, CancellationToken ct)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        var main = _d.Packages.Import(request.Manifest ?? "", request.Package ?? "");
        if (!main.Success)
        {
            return FromImportFailure(main);
        }

        if (request.BridgeManifest is { Length: > 0 } && request.BridgePackage is { Length: > 0 })
        {
            var bridge = _d.Packages.Import(request.BridgeManifest, request.BridgePackage);
            if (!bridge.Success)
            {
                return FromImportFailure(bridge);
            }
        }

        return new UpdateAreaReply(UpdateAreaCode.Ok, await SnapshotAsync(ct), main.Manifest!.Version);
    }

    private static UpdateAreaReply FromImportFailure(ImportResult result) => new(
        result.Failure switch
        {
            ImportFailure.PackageDoesNotMatch => UpdateAreaCode.ImportMismatch,
            ImportFailure.AlreadyImportedDifferently => UpdateAreaCode.ImportDifferent,
            ImportFailure.Io => UpdateAreaCode.ImportIo,
            _ => UpdateAreaCode.ImportInvalid,
        },
        Detail: result.Reason?.ToString() ?? result.Failure?.ToString());

    /// <summary>Die Brückenversion, die zusätzlich einzulesen ist: nötig, wenn ein bekannter PC älter ist als die kleinste Ausgangsversion.</summary>
    private string? BridgeNeeded(UpdateManifest manifest)
    {
        if (!Programmversion.TryParse(manifest.KleinsteAusgangsversion, out var minimum) || _d.Packages.Has(manifest.KleinsteAusgangsversion)
            || manifest.KleinsteAusgangsversion == manifest.Version)
        {
            return null;
        }

        var oldest = _d.Devices().Select(d => d.ProgramVersion).Append(_d.InstalledVersion())
            .Where(v => v is not null && Programmversion.TryParse(v, out _))
            .Any(v => Programmversion.TryParse(v!, out var parsed) && parsed.CompareTo(minimum) < 0);
        return oldest ? manifest.KleinsteAusgangsversion : null;
    }

    // ---------------------------------------------------------------- Freigeben

    private async Task<UpdateAreaReply> ApproveThisPcAsync(CancellationToken ct)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        if (BuildPackages() is not { } packages)
        {
            return new UpdateAreaReply(UpdateAreaCode.NoImportedUpdate);
        }

        var result = _d.Issuer.Issue(new ApprovalRequest(ApprovalScope.ThisDevice, _d.Self, packages.Packages, _d.Distributors()));
        if (!result.Success)
        {
            return new UpdateAreaReply(Map(result.Failure), Detail: result.Failure?.ToString());
        }

        _d.Announce();
        var run = await _d.StartOwnUpdate(packages.Newest, ct);
        return run.Step is RunStep.HandedToService or RunStep.Busy or RunStep.Postponed or RunStep.WaitingForAlarmEnd or RunStep.UpToDate
            ? new UpdateAreaReply(UpdateAreaCode.Ok, await SnapshotAsync(ct), packages.Newest, run.Step.ToString())
            : new UpdateAreaReply(UpdateAreaCode.Refused, await SnapshotAsync(ct), packages.Newest, run.Step.ToString());
    }

    /// <summary>
    /// Bietet genau einem PC das neueste eingelesene Update an. Es gilt immer nur die jüngste Freigabe; sie ersetzt eine laufende
    /// Freigabe für alle PCs. Darum ist das nur erlaubt, solange keine solche läuft (diese PCs holen sich das Update selbst).
    /// </summary>
    private async Task<UpdateAreaReply> ApproveDeviceAsync(Guid? deviceId, CancellationToken ct)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        if (deviceId is not { } id || id == Guid.Empty)
        {
            return new UpdateAreaReply(UpdateAreaCode.NothingToDo);
        }

        if (id == _d.Self)
        {
            return await ApproveThisPcAsync(ct);
        }

        if (_d.Devices().All(d => d.Id != id) || !_d.Confirmed.IsConfirmed(id))
        {
            return new UpdateAreaReply(UpdateAreaCode.NothingToDo);
        }

        if (BuildPackages() is not { } packages)
        {
            return new UpdateAreaReply(UpdateAreaCode.NoImportedUpdate);
        }

        if (_d.Approvals.Current() is { Approval: { Scope: ApprovalScope.AllDevices, Stopped: false } } or { Approval.Stopped: true })
        {
            return new UpdateAreaReply(UpdateAreaCode.Refused);
        }

        if (DeviceUpdateOffer.IsOutdated(_d.InstalledVersion(), packages.Newest))
        {
            return new UpdateAreaReply(UpdateAreaCode.OwnPcNotUpdated);
        }

        // Ein zweites Angebot würde das erste ersetzen, solange das erste Gerät erreichbar ist und das Update noch nicht hat.
        if (_d.Approvals.Current() is { Approval: { Scope: ApprovalScope.ThisDevice, DeviceId: { } other } } && other != _d.Self
            && _d.Devices().FirstOrDefault(d => d.Id == other) is { Online: true } target
            && DeviceUpdateOffer.IsOutdated(target.ProgramVersion, packages.Newest))
        {
            return new UpdateAreaReply(UpdateAreaCode.OfferPending);
        }

        var result = _d.Issuer.Issue(new ApprovalRequest(ApprovalScope.ThisDevice, id, packages.Packages, _d.Distributors()));
        if (!result.Success)
        {
            return new UpdateAreaReply(Map(result.Failure), Detail: result.Failure?.ToString());
        }

        _d.Announce();
        return new UpdateAreaReply(UpdateAreaCode.Ok, await SnapshotAsync(ct), packages.Newest);
    }

    private async Task<UpdateAreaReply> ApproveAllAsync(CancellationToken ct)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        if (BuildPackages() is not { } packages)
        {
            return new UpdateAreaReply(UpdateAreaCode.NoImportedUpdate);
        }

        var result = _d.Issuer.Issue(new ApprovalRequest(ApprovalScope.AllDevices, null, packages.Packages, _d.Distributors()));
        if (!result.Success)
        {
            return new UpdateAreaReply(Map(result.Failure), Detail: result.Failure?.ToString());
        }

        lock (_lock)
        {
            _conflict = null;
        }

        _d.Announce();
        return new UpdateAreaReply(UpdateAreaCode.Ok, await SnapshotAsync(ct), packages.Newest);
    }

    private async Task<UpdateAreaReply> IssueAsync(Func<IssueResult> issue, CancellationToken ct)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        var result = issue();
        if (!result.Success)
        {
            return new UpdateAreaReply(Map(result.Failure), Detail: result.Failure?.ToString());
        }

        _d.Announce();
        return new UpdateAreaReply(UpdateAreaCode.Ok, await SnapshotAsync(ct));
    }

    private static UpdateAreaCode Map(IssueFailure? failure) => failure switch
    {
        IssueFailure.NoTrustList => UpdateAreaCode.NoTrustList,
        IssueFailure.NoAdminIdentity => UpdateAreaCode.NoAdminKey,
        IssueFailure.OwnPcNotUpdated => UpdateAreaCode.OwnPcNotUpdated,
        IssueFailure.NothingToStop or IssueFailure.NothingToResign => UpdateAreaCode.NothingToDo,
        _ => UpdateAreaCode.Failed,
    };

    /// <summary>Das neueste eingelesene Update, dazu die Brückenversion, falls sie eingelesen ist und das Update sie verlangt.</summary>
    private (IReadOnlyList<ApprovedPackage> Packages, string Newest)? BuildPackages()
    {
        var versions = _d.Packages.Versions().OrderBy(v => v, VersionComparer.Instance).ToList();
        if (versions.Count == 0)
        {
            return null;
        }

        var newest = versions[^1];
        var manifest = Manifest(newest);
        if (manifest is null)
        {
            return null;
        }

        var list = new List<ApprovedPackage>();
        if (manifest.KleinsteAusgangsversion != newest && _d.Packages.Has(manifest.KleinsteAusgangsversion) && Describe(manifest.KleinsteAusgangsversion) is { } bridge)
        {
            list.Add(bridge);
        }

        if (Describe(newest) is not { } approved)
        {
            return null;
        }

        list.Add(approved);
        return (list, newest);
    }

    private UpdateManifest? Manifest(string version) =>
        _d.Packages.ReadManifest(version) is { } file && UpdateManifestPruefer.PruefeEchtheit(file, _d.ProviderKeys) is { Gueltig: true } ok
            ? ok.Manifest
            : null;

    private ApprovedPackage? Describe(string version)
    {
        if (_d.Packages.ReadManifest(version) is not { } file || Manifest(version) is not { } manifest)
        {
            return null;
        }

        return new ApprovedPackage(version, UpdateApproval.Sha256Hex(file), Convert.ToHexStringLower(manifest.PaketSha256));
    }

    // ---------------------------------------------------------------- Sicherheitsliste

    private UpdateAreaReply CheckTrustList(UpdateAreaRequest request)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        var bytes = ReadList(request.TrustList, out var failure);
        if (bytes is null)
        {
            return failure!;
        }

        var before = _d.TrustList.CurrentList()?.Nummer;
        return FromTrust(_d.TrustList.Check(bytes), before);
    }

    private async Task<UpdateAreaReply> AcceptTrustListAsync(UpdateAreaRequest request, CancellationToken ct)
    {
        if (NotAllowed() is { } denied)
        {
            return new UpdateAreaReply(denied);
        }

        var bytes = ReadList(request.TrustList, out var failure);
        if (bytes is null)
        {
            return failure!;
        }

        var before = _d.TrustList.CurrentList()?.Nummer;
        var result = await _d.TrustList.AcceptAsync(bytes, ct);
        var reply = FromTrust(result, before);
        if (!reply.Ok)
        {
            return reply;
        }

        _d.Announce();
        return reply with { Snapshot = await SnapshotAsync(ct), Code = result.ServiceUpdated ? UpdateAreaCode.Ok : UpdateAreaCode.TrustServiceFailed };
    }

    private static byte[]? ReadList(string? file, out UpdateAreaReply? failure)
    {
        try
        {
            failure = null;
            return File.ReadAllBytes(file ?? "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            failure = new UpdateAreaReply(UpdateAreaCode.TrustInvalid, Detail: ex.GetType().Name);
            return null;
        }
    }

    private static UpdateAreaReply FromTrust(TrustListResult result, long? before) =>
        result.Outcome == TrustListOutcome.Rejected
            ? new UpdateAreaReply(
                result.Reason switch
                {
                    Ablehnungsgrund.Veraltet or Ablehnungsgrund.EpocheVeraltet => UpdateAreaCode.TrustOld,
                    Ablehnungsgrund.FalscheKundengruppe => UpdateAreaCode.TrustForeign,
                    _ => UpdateAreaCode.TrustInvalid,
                },
                Detail: result.Reason?.ToString())
            : new UpdateAreaReply(UpdateAreaCode.Ok, TrustNumber: result.Number, PreviousTrustNumber: before);

    // ---------------------------------------------------------------- Stand

    private void OnConflict(UpdateApproval winner, UpdateApproval loser)
    {
        lock (_lock)
        {
            _conflict = new ConflictInfo(Info(winner, "-"), Info(loser, "-"), "A");
        }
    }

    private static ReleaseInfo Info(UpdateApproval approval, string hash) => new(
        approval.Packages.Select(p => p.Version).OrderBy(v => v, VersionComparer.Instance).LastOrDefault() ?? "-",
        approval.Scope == ApprovalScope.AllDevices, approval.Stopped, approval.IssuedBy, approval.IssuedAt, approval.Epoch, approval.Number, hash);

    public async Task<UpdateAreaSnapshot> SnapshotAsync(CancellationToken ct)
    {
        var now = _d.Clock.GetUtcNow();
        var current = _d.Approvals.Current();
        var installed = _d.InstalledVersion();
        var status = await ServiceStatusAsync(ct);
        var imported = Timed("Importierte Updates", () => _d.Packages.Versions().OrderBy(v => v, VersionComparer.Instance)
            .Select(ImportedInfo).OfType<ImportedUpdate>().ToList());
        var newest = imported.LastOrDefault()?.Version;
        var outdated = _d.Approvals.Outdated();
        var autoHalt = current is { Approval.Stopped: false } c ? _d.Halt.Info(c.Approval) : null;
        var release = current is null ? null : Info(current.Approval, current.ContentSha256);
        ConflictInfo? conflict;
        lock (_lock)
        {
            if (_conflict is { } known && (current is null || current.Approval.Number > Math.Max(known.A.Number, known.B.Number)))
            {
                _conflict = null;
            }

            conflict = _conflict;
        }

        var failedVersion = status?.FailedVersions.OrderBy(v => v, VersionComparer.Instance).LastOrDefault();
        var rows = Timed("PC-Liste", () => BuildRows(current?.Approval, now));
        var confirmed = _d.Confirmed.Count > 0 ? _d.Confirmed.Count : rows.Count(r => r.State != PcState.NotConfirmed);
        var admin = _d.IsAdminPc() && _d.CanAdminister();
        var synced = _d.Synced();
        var snapshot = new UpdateAreaSnapshot
        {
            CreatedAt = now,
            IsAdminPc = _d.IsAdminPc(),
            CanAdminister = admin,
            Task = UpdateTask.NoAdmin,
            OwnName = _d.OwnName(),
            OwnRoom = _d.OwnRoom(),
            InstalledVersion = installed,
            Imported = imported,
            NewestImported = newest,
            OwnFailedVersion = failedVersion,
            OwnFailureCode = status?.LastResult is { Success: false } last ? last.Code : null,
            Release = release,
            AutoHalt = autoHalt is null ? null : new AutoHaltInfo(autoHalt.Version, autoHalt.At, autoHalt.FailedDevices),
            Conflict = conflict,
            OwnRun = OwnRun(status),
            Rows = rows,
            TotalPcs = rows.Count,
            ConfirmedPcs = confirmed,
            UpToDatePcs = rows.Count(r => r.State == PcState.Current),
            HaltThreshold = WavePolicy.HaltThreshold(_d.Confirmed.Count),
            AdminPcCount = _d.AdminPcCount(),
            Syncing = admin && !synced,
            TrustListNumber = _d.TrustList.CurrentList()?.Nummer ?? 0,
            ServiceReachable = status is not null,
            OwnUpdateRunning = status?.UpdatePhase is { Length: > 0 },
            TechnicalLines = TechnicalLines(current, status),
            SupportContact = _d.SupportContact(),
        };
        return snapshot with { Task = ChooseTask(snapshot, outdated is not null) };
    }

    private OwnRunInfo? OwnRun(ServiceStatus? status)
    {
        var run = _d.OwnRun(status);
        return new OwnRunInfo(run.Version, run.Runtime is not null, (long)(run.Runtime?.TotalSeconds ?? 0), run.ErrorCount, run.MinimumReached, run.ShouldWarn);
    }

    private ImportedUpdate? ImportedInfo(string version)
    {
        if (Manifest(version) is not { } manifest || _d.Packages.ReadManifest(version) is not { } file)
        {
            return null;
        }

        return new ImportedUpdate(version, manifest.KleinsteAusgangsversion, manifest.Groesse, UpdateApproval.Sha256Hex(file), Convert.ToHexStringLower(manifest.PaketSha256));
    }

    internal static UpdateTask ChooseTask(UpdateAreaSnapshot s, bool needsResign)
    {
        if (!s.CanAdminister)
        {
            return UpdateTask.NoAdmin;
        }

        if (s.Syncing)
        {
            return UpdateTask.Syncing;
        }

        if (s.Conflict is not null)
        {
            return UpdateTask.Conflict;
        }

        if (needsResign)
        {
            return UpdateTask.Resign;
        }

        // Eine neuere eingelesene Version löst die laufende Verteilung der alten ab: Ihre Freigabe ersetzt die geltende.
        var newerThanRelease = s.Release is { } release && s.NewestImported is { } imported
            && VersionComparer.Instance.Compare(imported, release.Version) > 0;
        if (s.Release is { AllDevices: true, Stopped: false } && !newerThanRelease)
        {
            return s.AutoHalt is not null ? UpdateTask.AutoHalted : UpdateTask.Running;
        }

        if (s.NewestImported is not { } newest || VersionComparer.Instance.Compare(newest, s.InstalledVersion) < 0
            || s.OwnFailedVersion == newest)
        {
            return UpdateTask.ReadFiles;
        }

        return VersionComparer.Instance.Compare(newest, s.InstalledVersion) > 0 ? UpdateTask.UpdateThisPc : UpdateTask.ApproveAll;
    }

    private List<PcRow> BuildRows(UpdateApproval? approval, DateTimeOffset now)
    {
        var devices = _d.Devices().ToList();
        var own = new DeviceView(_d.Self, _d.OwnName(), _d.OwnRoom(), _d.InstalledVersion(), Confirmed: true, Online: true);
        var all = new List<DeviceView> { own };
        all.AddRange(devices.Where(d => d.Id != _d.Self));
        var reports = _d.Reports.Reports();
        var table = UpdateOverview.Build(approval, all, reports);
        var halted = approval is not null && _d.Halt.IsHalted(approval);
        var stopped = approval is { Stopped: true };
        var rows = new List<PcRow>();
        foreach (var row in table)
        {
            var report = reports.FirstOrDefault(r => r.Report.DeviceId == row.Device.Id);
            var state = row.State switch
            {
                DeviceUpdateState.NoRelease => PcState.NoRelease,
                DeviceUpdateState.Current => PcState.Current,
                DeviceUpdateState.Failed => PcState.Failed,
                _ when !_d.Confirmed.IsConfirmed(row.Device.Id) && row.Device.Id != _d.Self => PcState.NotConfirmed,
                _ when halted || stopped => PcState.Halted,
                _ => row.Device.Online ? PcState.Pending : PcState.Offline,
            };
            rows.Add(new PcRow(
                row.Device.Id, row.Device.Name, row.Device.Room, row.Device.ProgramVersion ?? report?.Report.Version, state, row.FailureCode,
                null, row.Device.Id == _d.Self));
        }

        return [.. rows.OrderBy(r => !r.IsThisPc).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private List<string> TechnicalLines(StoredApproval? current, ServiceStatus? status)
    {
        var lines = new List<string>();
        if (current is not null)
        {
            lines.Add(UpdateTexts.Get("Tech.Approval", current.Approval.Number, current.Approval.Epoch, current.ContentSha256));
        }

        lines.Add(UpdateTexts.Get("Tech.TrustList", _d.TrustList.CurrentList()?.Nummer ?? 0));
        foreach (var version in _d.Packages.Versions())
        {
            if (ImportedInfo(version) is { } info)
            {
                lines.Add(UpdateTexts.Get("Tech.OwnFiles", info.Version, info.PackageSize));
                lines.Add(UpdateTexts.Get("Tech.Checksum", info.PackageSha256));
            }
        }

        if (status is { LastResult: { } result })
        {
            lines.Add(UpdateTexts.Get("Tech.LastReport", _d.OwnName(), result.Success ? result.Version : result.Code, result.Time.ToString("dd.MM. HH:mm")));
        }

        return lines;
    }
}
