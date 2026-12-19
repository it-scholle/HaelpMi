using System.Security.Cryptography;
using System.Text.Json;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateService;

/// <summary>Wer sich verbunden hat, vom Betriebssystem ermittelt (Prozess-ID des Pipe-Clients), nie vom Aufrufer behauptet.</summary>
public sealed record ClientInfo(int ProcessId);

public sealed class HandlerLimits
{
    public long MaxPackageBytes { get; init; } = 1024L * 1024 * 1024;

    public TimeSpan ReadTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Wer nach dem Verbinden nichts sendet, hält den Platz nur kurz; sonst ließen sich alle Plätze mit stillen Verbindungen besetzen.</summary>
    public TimeSpan FirstFrameTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>So lange darf der Agent für die Aktualitätsantwort eines Admin-PCs brauchen (Netzwerkweg).</summary>
    public TimeSpan ChallengeWait { get; init; } = TimeSpan.FromSeconds(60);

    public int MaxInstallAttempts { get; init; } = 6;

    public TimeSpan AttemptWindow { get; init; } = TimeSpan.FromMinutes(10);
}

/// <summary>Antwort auf „Status“. Enthält nichts, was nicht auch jeder angemeldete Nutzer wissen darf.</summary>
public sealed record ServiceStatus(
    string ServiceVersion,
    string InstalledVersion,
    string? UpdatePhase,
    long TrustListNumber,
    long TrustListEpoch,
    long ApprovalEpoch,
    long ApprovalNumber,
    bool ApprovalStopped,
    IReadOnlyList<string> FailedVersions,
    UpdateResult? LastResult,
    bool UpdatesPossible);

/// <summary>
/// Verarbeitet eine Verbindung zum Dienst: genau vier Befehle (Status, Update prüfen und installieren, Vertrauensliste
/// übernehmen, Agent meldet sich bereit). Der Dienst glaubt dem Aufrufer nichts: Wer ihn aufruft, kann höchstens ein echtes,
/// freigegebenes, neueres Update starten. Pfade, Argumente und Versionsnummern nimmt er nicht an; das Paket reist als Daten
/// und landet in einem Ordner, den nur SYSTEM und Administratoren ändern dürfen.
/// </summary>
public sealed class UpdateServiceHandler(
    UpdateChecker checker,
    UpdatePreparer preparer,
    UpdateServicePaths paths,
    Func<UpdateDevice> device,
    ServiceStateStore state,
    UpdateJournalStore journal,
    AgentHandshake handshake,
    TrustListStore trustList,
    ServiceAuditLog audit,
    string serviceVersion,
    Func<string> installedVersion,
    Func<string?> blockReason,
    HandlerLimits limits,
    TimeProvider clock)
{
    private const string Module = "UpdateService";
    private readonly SemaphoreSlim _installGate = new(1, 1);
    private readonly AttemptLimiter _installLimiter = new(clock, limits.MaxInstallAttempts, limits.AttemptWindow);

    public async Task HandleAsync(Stream stream, ClientInfo client, CancellationToken ct)
    {
        try
        {
            var first = await ReadAsync(stream, 256 * 1024, limits.FirstFrameTimeout, ct);
            if (first is not { } frame)
            {
                return;
            }

            switch (frame.Type)
            {
                case FrameType.Status:
                    await WriteStatusAsync(stream, ct);
                    break;
                case FrameType.TrustList:
                    await HandleTrustListAsync(stream, frame.Payload, ct);
                    break;
                case FrameType.AgentReady:
                    await HandleAgentReadyAsync(stream, client, frame.Payload, ct);
                    break;
                case FrameType.Install:
                    await HandleInstallAsync(stream, frame.Payload, ct);
                    break;
                default:
                    await RejectAsync(stream, RejectionKind.Invalid, ct);
                    break;
            }
        }
        catch (ProtocolException)
        {
            await TryRejectAsync(stream, RejectionKind.Invalid);
        }
        catch (OperationCanceledException)
        {
            // Zeitlimit oder Dienst wird beendet: die Verbindung schließt der Aufrufer.
        }
        catch (IOException)
        {
            // Der Client hat die Verbindung beendet.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            audit.Append(Module, "request.failed", "-", "-", "-", ex.GetType().Name);
            await TryRejectAsync(stream, RejectionKind.Failed);
        }
    }

    private async Task WriteStatusAsync(Stream stream, CancellationToken ct)
    {
        var data = state.Load();
        var list = trustList.Current();
        var status = new ServiceStatus(
            serviceVersion,
            installedVersion(),
            journal.Load()?.Phase.ToString(),
            list?.Nummer ?? 0,
            list?.Epoche ?? 0,
            data.ApprovalEpoch,
            data.ApprovalNumber,
            data.ApprovalStopped,
            data.FailedVersions,
            journal.LoadResult(),
            blockReason() is null && list is not null);
        await Protocol.WriteAsync(stream, FrameType.StatusReply, JsonSerializer.SerializeToUtf8Bytes(status), ct);
    }

    private async Task HandleTrustListAsync(Stream stream, byte[] payload, CancellationToken ct)
    {
        // Ohne Zähler: Eine Ablehnung kostet nur eine Signaturprüfung, eine Annahme ändert bei gleicher Liste nichts. Ein Zähler würde jedem lokalen Nutzer erlauben, die Verteilung einer Sperre auszusperren.
        if (trustList.Submit(payload) is { } reason)
        {
            audit.Append(Module, "trustlist.rejected", "-", "-", "-", reason.ToString());
            await RejectAsync(stream, RejectionKind.Invalid, ct);
            return;
        }

        await Protocol.WriteAsync(stream, FrameType.Ok, ReadOnlyMemory<byte>.Empty, ct);
    }

    private async Task HandleAgentReadyAsync(Stream stream, ClientInfo client, byte[] payload, CancellationToken ct)
    {
        var fields = Protocol.Split(payload, 2);
        AgentSelfTestReport? report = null;
        try
        {
            report = fields is null ? null : JsonSerializer.Deserialize<AgentSelfTestReport>(fields[1], new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
        }

        var token = fields is null ? null : System.Text.Encoding.ASCII.GetString(fields[0]);
        if (report is null || !handshake.TryAccept(client.ProcessId, token, report))
        {
            await RejectAsync(stream, RejectionKind.Invalid, ct);
            return;
        }

        await Protocol.WriteAsync(stream, FrameType.Ok, ReadOnlyMemory<byte>.Empty, ct);
    }

    private async Task HandleInstallAsync(Stream stream, byte[] payload, CancellationToken ct)
    {
        if (blockReason() is { } blocked)
        {
            audit.Append(Module, "update.refused", "-", "-", "-", blocked);
            await RejectAsync(stream, RejectionKind.NotReady, ct);
            return;
        }

        if (!_installGate.Wait(0, CancellationToken.None))
        {
            await RejectAsync(stream, RejectionKind.Busy, ct);
            return;
        }

        string? partFile = null;
        try
        {
            var fields = Protocol.Split(payload, 2);
            if (fields is null)
            {
                await RejectAsync(stream, RejectionKind.Invalid, ct);
                return;
            }

            var pre = checker.PreCheck(fields[0], fields[1]);
            if (!pre.Accepted || pre.Manifest!.Groesse > limits.MaxPackageBytes || pre.Manifest.Groesse < 1)
            {
                await RejectAsync(stream, RejectionKind.Invalid, ct);
                return;
            }

            // Erst ab hier zählt ein Versuch: Müll scheitert vorher und darf den Zähler nicht verbrauchen.
            if (!_installLimiter.TryAcquire())
            {
                await RejectAsync(stream, RejectionKind.TooOften, ct);
                return;
            }

            await Protocol.WriteAsync(stream, FrameType.Ok, ReadOnlyMemory<byte>.Empty, ct);

            Directory.CreateDirectory(paths.PackageFolder);
            partFile = paths.PackageFile(pre.Manifest.Version) + ".part";
            if (!await ReceivePackageAsync(stream, partFile, pre.Manifest.Groesse, ct))
            {
                await RejectAsync(stream, RejectionKind.Invalid, ct);
                return;
            }

            using (var copy = File.OpenRead(partFile))
            {
                if (checker.CheckPackage(pre, copy) is not null)
                {
                    await RejectAsync(stream, RejectionKind.Invalid, ct);
                    return;
                }
            }

            var packageFile = paths.PackageFile(pre.Manifest.Version);
            File.Move(partFile, packageFile, overwrite: true);
            partFile = null;

            var challenge = checker.IssueChallenge();
            await Protocol.WriteAsync(stream, FrameType.Challenge, challenge.Value, ct);
            if (await ReadAsync(stream, Protocol.MaxFrame, limits.ChallengeWait, ct) is not { Type: FrameType.FreshnessResponse } answer
                || checker.VerifyFreshness(challenge, answer.Payload, pre) is not null)
            {
                await RejectAsync(stream, RejectionKind.Invalid, ct);
                return;
            }

            // Letzte Prüfung unmittelbar vor dem Beenden des Agents: Ein Alarm, der seit der Übergabe begonnen hat, geht vor.
            await Protocol.WriteAsync(stream, FrameType.AlarmQuery, ReadOnlyMemory<byte>.Empty, ct);
            if (await ReadAsync(stream, Protocol.MaxFrame, limits.ChallengeWait, ct) is not { Type: FrameType.AlarmAnswer, Payload.Length: 1 } alarm)
            {
                await RejectAsync(stream, RejectionKind.Failed, ct);
                return;
            }

            if (alarm.Payload[0] != 0)
            {
                audit.Append(Module, "update.deferred", pre.Manifest.Version, "-", "-", "Alarm");
                await RejectAsync(stream, RejectionKind.AlarmActive, ct);
                return;
            }

            try
            {
                preparer.Prepare(new UpdateJob(pre.Manifest.Version, device().Properties.InstallierteVersion, Convert.ToHexStringLower(pre.Manifest.PaketSha256), pre.Manifest.Groesse));
            }
            catch (PreparationException ex)
            {
                await RejectAsync(stream, ex.Code == "Beschaeftigt" ? RejectionKind.Busy : RejectionKind.Failed, ct);
                return;
            }

            await Protocol.WriteAsync(stream, FrameType.Ok, ReadOnlyMemory<byte>.Empty, ct);
        }
        finally
        {
            if (partFile is not null)
            {
                TryDelete(partFile);
            }

            _installGate.Release();
        }
    }

    /// <returns><c>false</c>, wenn mehr oder weniger Bytes kommen, als das Manifest nennt.</returns>
    private async Task<bool> ReceivePackageAsync(Stream stream, string file, long expectedBytes, CancellationToken ct)
    {
        await using var target = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None);
        long total = 0;
        while (await ReadAsync(stream, Protocol.MaxFrame, limits.ReadTimeout, ct) is { } frame)
        {
            if (frame.Type == FrameType.PackageEnd)
            {
                return total == expectedBytes;
            }

            total += frame.Payload.Length;
            if (frame.Type != FrameType.PackageChunk || total > expectedBytes)
            {
                return false;
            }

            await target.WriteAsync(frame.Payload, ct);
        }

        return false;
    }

    private static async Task<(FrameType Type, byte[] Payload)?> ReadAsync(Stream stream, int maxPayload, TimeSpan timeout, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);
        return await Protocol.ReadAsync(stream, maxPayload, linked.Token);
    }

    private static Task RejectAsync(Stream stream, RejectionKind kind, CancellationToken ct) =>
        Protocol.WriteAsync(stream, FrameType.Rejected, new[] { (byte)kind }, ct);

    private static async Task TryRejectAsync(Stream stream, RejectionKind kind)
    {
        try
        {
            await RejectAsync(stream, kind, CancellationToken.None);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // Die Gegenstelle ist weg.
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (IOException)
        {
            // Der Ordner ist nur für SYSTEM beschreibbar; ein Rest wird beim nächsten Versuch überschrieben.
        }
    }
}
