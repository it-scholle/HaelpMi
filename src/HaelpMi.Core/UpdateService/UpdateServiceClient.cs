using System.IO.Pipes;
using System.Text.Json;
using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateService.Windows;

namespace HaelpMi.Core.UpdateService;

/// <summary>Antwort des Dienstes auf einen Befehl: <c>Rejection</c> nur bei einer Ablehnung, <c>Payload</c> nur bei Status und Challenge.</summary>
public sealed record ServiceReply(bool Ok, RejectionKind? Rejection, byte[] Payload);

/// <summary>
/// Gegenstelle des Dienstes im Agent (und im Helfer). Prüft vor jeder Nachricht, dass am anderen Ende der installierte Dienst läuft; sonst
/// könnte ein anderer Prozess den Pipe-Namen belegen und Pakete, Freigaben und Einmalwerte abfangen.
/// </summary>
public sealed class UpdateServiceClient(string? pipeName = null, bool verifyServer = true)
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
    private readonly string _pipeName = pipeName ?? AppConstants.UpdateServiceIpcPipeName;

    public async Task<ServiceStatus?> GetStatusAsync(CancellationToken ct = default)
    {
        await using var connection = await ConnectAsync(ct);
        await Protocol.WriteAsync(connection, FrameType.Status, ReadOnlyMemory<byte>.Empty, ct);
        return await Protocol.ReadAsync(connection, Protocol.MaxFrame, ct) is { Type: FrameType.StatusReply } reply
            ? JsonSerializer.Deserialize<ServiceStatus>(reply.Payload)
            : null;
    }

    public async Task<ServiceReply> SubmitTrustListAsync(ReadOnlyMemory<byte> trustList, CancellationToken ct = default)
    {
        await using var connection = await ConnectAsync(ct);
        await Protocol.WriteAsync(connection, FrameType.TrustList, trustList, ct);
        return await ReadReplyAsync(connection, ct);
    }

    public async Task<ServiceReply> ReportReadyAsync(string token, AgentSelfTestReport report, CancellationToken ct = default)
    {
        await using var connection = await ConnectAsync(ct);
        var payload = Protocol.Join(System.Text.Encoding.ASCII.GetBytes(token), JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        await Protocol.WriteAsync(connection, FrameType.AgentReady, payload, ct);
        return await ReadReplyAsync(connection, ct);
    }

    /// <summary>
    /// Übergibt Manifest, Freigabe und Paket als Daten, nie als Pfad. Der Dienst prüft alles selbst.
    /// </summary>
    /// <param name="requestFreshness">
    /// Holt die Aktualitätsantwort eines in der Freigabe genannten Admin-PCs zur Challenge des Dienstes (Netzwerkweg im Agent).
    /// </param>
    /// <param name="alarmBlocked">
    /// Antwort auf die letzte Frage des Dienstes vor dem Beenden des Agents: <c>true</c>, wenn ein Alarm läuft oder die Sperrzeit danach gilt.
    /// </param>
    public async Task<ServiceReply> InstallAsync(
        ReadOnlyMemory<byte> manifest, ReadOnlyMemory<byte> approval, Stream package,
        Func<byte[], CancellationToken, Task<byte[]>> requestFreshness, Func<Task<bool>> alarmBlocked, CancellationToken ct = default)
    {
        await using var connection = await ConnectAsync(ct);
        await Protocol.WriteAsync(connection, FrameType.Install, Protocol.Join(manifest, approval), ct);
        if (await ReadReplyAsync(connection, ct) is { Ok: false } refused)
        {
            return refused;
        }

        var buffer = new byte[Protocol.ChunkSize];
        int read;
        while ((read = await package.ReadAsync(buffer, ct)) > 0)
        {
            await Protocol.WriteAsync(connection, FrameType.PackageChunk, buffer.AsMemory(0, read), ct);
        }

        await Protocol.WriteAsync(connection, FrameType.PackageEnd, ReadOnlyMemory<byte>.Empty, ct);

        var challenge = await ReadReplyAsync(connection, ct);
        if (!challenge.Ok || challenge.Payload.Length == 0)
        {
            return challenge with { Ok = false };
        }

        var answer = await requestFreshness(challenge.Payload, ct);
        await Protocol.WriteAsync(connection, FrameType.FreshnessResponse, answer, ct);

        var next = await Protocol.ReadAsync(connection, Protocol.MaxFrame, ct);
        if (next is not { Type: FrameType.AlarmQuery })
        {
            return ToReply(next);
        }

        await Protocol.WriteAsync(connection, FrameType.AlarmAnswer, new byte[] { await alarmBlocked() ? (byte)1 : (byte)0 }, ct);
        return await ReadReplyAsync(connection, ct);
    }

    private static async Task<ServiceReply> ReadReplyAsync(Stream stream, CancellationToken ct) =>
        ToReply(await Protocol.ReadAsync(stream, Protocol.MaxFrame, ct));

    private static ServiceReply ToReply((FrameType Type, byte[] Payload)? frame) =>
        frame switch
        {
            { Type: FrameType.Ok or FrameType.Challenge or FrameType.StatusReply } f => new ServiceReply(true, null, f.Payload),
            { Type: FrameType.Rejected, Payload.Length: 1 } f => new ServiceReply(false, (RejectionKind)f.Payload[0], []),
            _ => new ServiceReply(false, RejectionKind.Failed, []),
        };

    private async Task<NamedPipeClientStream> ConnectAsync(CancellationToken ct)
    {
        var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, System.Security.Principal.TokenImpersonationLevel.Identification);
        try
        {
            await client.ConnectAsync(ConnectTimeout, ct);
            if (verifyServer && !PipePeer.ServerIsInstalledService(client, out var reason))
            {
                throw new IOException($"Die Gegenstelle der Pipe ist nicht der installierte Update-Dienst: {reason} Lösung: HälpMi über den Installer neu installieren (Programme-Ordner) und den Dienst „HaelpMiUpdateService“ starten.");
            }

            return client;
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }
}
