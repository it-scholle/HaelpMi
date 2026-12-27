using System.Net;
using System.Net.Sockets;
using System.Text;

namespace HaelpMi.Core.UpdateDistribution;

public sealed record PeerEndpoint(IPAddress Address, int Port);

/// <param name="Rejection"><c>null</c> bei Erfolg und bei einem Netzfehler (Gegenstelle nicht erreichbar, Zeitüberschreitung, Unsinn).</param>
public sealed record PeerReply(bool Ok, byte[] Payload, PeerRejection? Rejection)
{
    public static readonly PeerReply NetworkFailure = new(false, [], null);
}

public enum DownloadOutcome
{
    Complete,

    /// <summary>Die Verbindung brach ab; der bisherige Stand bleibt und der nächste Versuch setzt dort fort.</summary>
    Interrupted,
    Rejected,
    WrongSize,
}

public sealed record DownloadResult(DownloadOutcome Outcome, PeerRejection? Rejection = null);

/// <summary>Fragt einen Admin-PC auf Port 51506. Jede Antwort wird vom Aufrufer selbst geprüft; der Client glaubt der Gegenstelle nichts.</summary>
public sealed class DistributionClient(Func<(Guid Group, Guid Device)> identity, TimeSpan? requestTimeout = null, TimeSpan? transferTimeout = null)
{
    private readonly TimeSpan _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(10);
    private readonly TimeSpan _transferTimeout = transferTimeout ?? TimeSpan.FromSeconds(60);

    public Task<PeerReply> GetApprovalAsync(PeerEndpoint peer, CancellationToken ct) => CallAsync(peer, PeerFrame.GetApproval, [], ct);

    public Task<PeerReply> GetTrustListAsync(PeerEndpoint peer, CancellationToken ct) => CallAsync(peer, PeerFrame.GetTrustList, [], ct);

    /// <returns>Ungeprüft; <c>null</c> bei Fehler oder älterer Gegenstelle.</returns>
    public async Task<Vertrauen.Ausweis?> GetAdminPassAsync(PeerEndpoint peer, CancellationToken ct)
    {
        var reply = await CallAsync(peer, PeerFrame.GetAdminPass, [], ct);
        return reply.Ok && PeerWire.UnpackList(reply.Payload) is [var certificate, var issuer] ? new Vertrauen.Ausweis(certificate, issuer) : null;
    }

    public Task<PeerReply> GetManifestAsync(PeerEndpoint peer, string version, CancellationToken ct) =>
        CallAsync(peer, PeerFrame.GetManifest, [Encoding.ASCII.GetBytes(version)], ct);

    public Task<PeerReply> RequestFreshnessAsync(PeerEndpoint peer, byte[] challenge, string approvalSha256, CancellationToken ct) =>
        CallAsync(peer, PeerFrame.Freshness, [challenge, Encoding.ASCII.GetBytes(approvalSha256)], ct);

    public Task<PeerReply> PostReportAsync(PeerEndpoint peer, byte[] reportEnvelope, CancellationToken ct) =>
        CallAsync(peer, PeerFrame.PostReport, [reportEnvelope], ct);

    /// <returns>Die Meldungen im Original (jede muss der Aufrufer selbst prüfen), <c>null</c> bei Fehler.</returns>
    public async Task<List<byte[]>?> GetReportsAsync(PeerEndpoint peer, CancellationToken ct)
    {
        var reply = await CallAsync(peer, PeerFrame.GetReports, [], ct);
        return reply.Ok ? PeerWire.UnpackList(reply.Payload) : null;
    }

    /// <summary>
    /// Lädt das Paket ab der aktuellen Länge von <paramref name="target"/> weiter und hängt es an. Die Länge steht im Manifest;
    /// nennt die Gegenstelle eine andere, wird abgebrochen. Der Hash wird erst vom Aufrufer über die ganze Datei geprüft.
    /// </summary>
    public async Task<DownloadResult> DownloadPackageAsync(PeerEndpoint peer, string version, long expectedSize, FileStream target, CancellationToken ct)
    {
        var offset = target.Length;
        try
        {
            using var client = new TcpClient();
            using var connect = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connect.CancelAfter(_requestTimeout);
            await client.ConnectAsync(peer.Address, peer.Port, connect.Token);
            await using var stream = client.GetStream();

            var (group, device) = identity();
            var offsetBytes = new byte[8];
            System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(offsetBytes, offset);
            await PeerWire.WriteAsync(stream, PeerFrame.GetPackage, PeerWire.Request(group, device, Encoding.ASCII.GetBytes(version), offsetBytes), connect.Token);

            var first = await PeerWire.ReadAsync(stream, 64, connect.Token);
            if (first is not { } head)
            {
                return new DownloadResult(DownloadOutcome.Interrupted);
            }

            if (head.Type == PeerFrame.Rejected)
            {
                return new DownloadResult(DownloadOutcome.Rejected, head.Payload.Length == 1 ? (PeerRejection)head.Payload[0] : null);
            }

            if (head.Type != PeerFrame.Ok || head.Payload.Length != 8
                || System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(head.Payload) != expectedSize || offset > expectedSize)
            {
                return new DownloadResult(DownloadOutcome.WrongSize);
            }

            target.Seek(0, SeekOrigin.End);
            while (true)
            {
                using var step = CancellationTokenSource.CreateLinkedTokenSource(ct);
                step.CancelAfter(_transferTimeout);
                var frame = await PeerWire.ReadAsync(stream, PeerWire.ChunkSize, step.Token);
                if (frame is not { } chunk)
                {
                    return new DownloadResult(DownloadOutcome.Interrupted);
                }

                if (chunk.Type == PeerFrame.End)
                {
                    await target.FlushAsync(ct);
                    return target.Length == expectedSize ? new DownloadResult(DownloadOutcome.Complete) : new DownloadResult(DownloadOutcome.WrongSize);
                }

                if (chunk.Type != PeerFrame.Chunk || target.Length + chunk.Payload.Length > expectedSize)
                {
                    return new DownloadResult(DownloadOutcome.WrongSize);
                }

                await target.WriteAsync(chunk.Payload, ct);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is IOException or SocketException or InvalidDataException or OperationCanceledException)
        {
            await target.FlushAsync(CancellationToken.None);
            return new DownloadResult(DownloadOutcome.Interrupted);
        }
    }

    private async Task<PeerReply> CallAsync(PeerEndpoint peer, PeerFrame type, ReadOnlyMemory<byte>[] args, CancellationToken ct)
    {
        try
        {
            using var client = new TcpClient();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(_requestTimeout);
            await client.ConnectAsync(peer.Address, peer.Port, timeout.Token);
            await using var stream = client.GetStream();
            var (group, device) = identity();
            await PeerWire.WriteAsync(stream, type, PeerWire.Request(group, device, args), timeout.Token);
            return await PeerWire.ReadAsync(stream, PeerWire.MaxFrame, timeout.Token) switch
            {
                { Type: PeerFrame.Ok } ok => new PeerReply(true, ok.Payload, null),
                { Type: PeerFrame.Rejected, Payload.Length: 1 } no => new PeerReply(false, [], (PeerRejection)no.Payload[0]),
                _ => PeerReply.NetworkFailure,
            };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is IOException or SocketException or InvalidDataException or OperationCanceledException)
        {
            return PeerReply.NetworkFailure;
        }
    }
}
