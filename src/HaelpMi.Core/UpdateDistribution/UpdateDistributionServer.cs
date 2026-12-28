using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;

namespace HaelpMi.Core.UpdateDistribution;

public sealed class DistributionServerOptions
{
    public required Guid CustomerGroup { get; init; }

    /// <summary>Nur ein PC mit Admin-Ausweis liefert aus; auf allen anderen läuft dieser Dienst nicht.</summary>
    public required Func<bool> IsAdminDevice { get; init; }

    public required ApprovalStore Approvals { get; init; }

    public required PackageStore Packages { get; init; }

    public required FreshnessAnswerer Answerer { get; init; }

    public required ReportBook Reports { get; init; }

    public required WaveHalt Halt { get; init; }

    /// <summary>Die geltende Vertrauensliste im Original.</summary>
    public required Func<byte[]?> TrustList { get; init; }

    public IUpdateAudit Audit { get; init; } = NullUpdateAudit.Instance;

    /// <summary>Der eigene Admin-Ausweis (öffentlich, ohne Schlüssel).</summary>
    public Func<Vertrauen.Ausweis?> AdminPass { get; init; } = () => null;

    /// <summary>Höchstens so viele PCs laden gleichzeitig ein Paket; weitere bekommen „besetzt“ und versuchen es später.</summary>
    public int MaxParallelPackages { get; init; } = 3;

    public int MaxConnections { get; init; } = 32;

    public int MaxReportsPerAnswer { get; init; } = 500;

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan WriteTimeout { get; init; } = TimeSpan.FromSeconds(60);
}

/// <summary>
/// Gegenstelle für den Abruf auf Port 51506, nur auf Admin-PCs. Liefert Freigabe, Manifest und Paket nur aus, solange die
/// Freigabe für alle Geräte gilt, nicht gestoppt und nicht angehalten ist. User-PCs geben nichts weiter. Eine Antwort enthält nie
/// mehr, als der Anfragende ohnehin prüfen kann: Freigabe, Manifest und Paket sind signiert, Meldungen und Aktualitätsantworten
/// ebenso.
/// </summary>
public sealed class UpdateDistributionServer(DistributionServerOptions options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _packageSlots = new(options.MaxParallelPackages, options.MaxParallelPackages);
    private readonly SemaphoreSlim _connections = new(options.MaxConnections, options.MaxConnections);
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;

    /// <summary>Der tatsächlich belegte Port (bei <c>0</c> als Wunsch der vom System vergebene).</summary>
    public int Port => ((IPEndPoint?)_listener?.LocalEndpoint)?.Port ?? 0;

    public void Start(int port)
    {
        if (_listener is not null || !options.IsAdminDevice())
        {
            return;
        }

        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        _cts = new CancellationTokenSource();
        _acceptLoop = AcceptLoopAsync(_listener, _cts.Token);
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                continue;
            }

            if (!_connections.Wait(0, CancellationToken.None))
            {
                client.Dispose();
                continue;
            }

            _ = Task.Run(() => HandleAsync(client, ct), CancellationToken.None);
        }
    }

    private async Task HandleAsync(TcpClient client, CancellationToken ct)
    {
        try
        {
            using (client)
            {
                await using var stream = client.GetStream();
                await ServeAsync(stream, ct);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or OperationCanceledException or SocketException or ObjectDisposedException or ArgumentException)
        {
            // Die Gegenstelle hat abgebrochen oder Unsinn gesendet; ein Abruf lässt sich jederzeit wiederholen.
        }
        finally
        {
            _connections.Release();
        }
    }

    /// <summary>Bearbeitet eine Verbindung. Öffentlich, damit Tests ohne Netz laufen.</summary>
    public async Task ServeAsync(Stream stream, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.RequestTimeout);
        if (await PeerWire.ReadAsync(stream, PeerWire.MaxFrame, timeout.Token) is not { } frame)
        {
            return;
        }

        var argCount = frame.Type switch
        {
            PeerFrame.GetApproval or PeerFrame.GetTrustList or PeerFrame.GetReports or PeerFrame.GetAdminPass => 0,
            PeerFrame.GetManifest or PeerFrame.PostReport => 1,
            PeerFrame.GetPackage or PeerFrame.Freshness => 2,
            _ => -1,
        };
        if (argCount < 0 || PeerWire.ParseRequest(frame.Payload, argCount) is not { } request)
        {
            await RejectAsync(stream, PeerRejection.Invalid, ct);
            return;
        }

        if (!CustomerGroupFilter.Matches(request.Group, options.CustomerGroup, "Update-Abruf", request.Requester) || request.Requester == Guid.Empty)
        {
            return;
        }

        if (!options.IsAdminDevice())
        {
            await RejectAsync(stream, PeerRejection.NotServing, ct);
            return;
        }

        if (frame.Type is PeerFrame.GetManifest or PeerFrame.GetPackage or PeerFrame.Freshness)
        {
            // Auch Meldungen, die auf anderem Weg ankamen, können das Anhalten auslösen.
            WaveHaltEvaluator.Evaluate(options.Approvals, options.Reports, options.Halt);
        }

        switch (frame.Type)
        {
            case PeerFrame.GetApproval:
                await ReplyAsync(stream, options.Approvals.Current()?.Envelope, ct);
                break;
            case PeerFrame.GetAdminPass:
                await ReplyAsync(stream, options.AdminPass() is { } pass ? PeerWire.PackList([pass.Geraet.ToArray(), pass.Zwischenstelle.ToArray()]) : null, ct);
                break;
            case PeerFrame.GetTrustList:
                await ReplyAsync(stream, options.TrustList(), ct);
                break;
            case PeerFrame.GetReports:
                await ReplyAsync(stream, PeerWire.PackList(FitToFrame(options.Reports.Envelopes(options.MaxReportsPerAnswer))), ct);
                break;
            case PeerFrame.PostReport:
                await HandleReportAsync(stream, request.Args[0], ct);
                break;
            case PeerFrame.GetManifest:
                await HandleManifestAsync(stream, request.Args[0], ct);
                break;
            case PeerFrame.GetPackage:
                await HandlePackageAsync(stream, request.Requester, request.Args[0], request.Args[1], ct);
                break;
            case PeerFrame.Freshness:
                await HandleFreshnessAsync(stream, request.Requester, request.Args[0], request.Args[1], ct);
                break;
        }
    }

    private static List<byte[]> FitToFrame(IReadOnlyList<byte[]> envelopes)
    {
        var fit = new List<byte[]>();
        var size = 64;
        foreach (var envelope in envelopes)
        {
            size += envelope.Length + 8;
            if (size > PeerWire.MaxFrame)
            {
                break;
            }

            fit.Add(envelope);
        }

        return fit;
    }

    private async Task HandleReportAsync(Stream stream, byte[] envelope, CancellationToken ct)
    {
        var result = options.Reports.Accept(envelope);
        if (result.Outcome != ReportOutcome.Accepted)
        {
            options.Audit.Record("update.report.rejected", "-", result.Outcome.ToString());
            await RejectAsync(stream, PeerRejection.Refused, ct);
            return;
        }

        WaveHaltEvaluator.Evaluate(options.Approvals, options.Reports, options.Halt);
        await PeerWire.WriteAsync(stream, PeerFrame.Ok, ReadOnlyMemory<byte>.Empty, ct);
    }

    private async Task HandleManifestAsync(Stream stream, byte[] versionBytes, CancellationToken ct)
    {
        if (await ServedPackageAsync(stream, versionBytes, ct) is not { } served)
        {
            return;
        }

        await PeerWire.WriteAsync(stream, PeerFrame.Ok, served.ManifestFile, ct);
    }

    private async Task HandlePackageAsync(Stream stream, Guid requester, byte[] versionBytes, byte[] offsetBytes, CancellationToken ct)
    {
        if (offsetBytes.Length != 8 || await ServedPackageAsync(stream, versionBytes, ct) is not { } served)
        {
            if (offsetBytes.Length != 8)
            {
                await RejectAsync(stream, PeerRejection.Invalid, ct);
            }

            return;
        }

        if (!_packageSlots.Wait(0, CancellationToken.None))
        {
            await RejectAsync(stream, PeerRejection.Busy, ct);
            return;
        }

        try
        {
            var offset = System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(offsetBytes);
            await using var package = options.Packages.OpenPackage(served.Version);
            if (package is null || package.Length != served.Manifest.Groesse || offset < 0 || offset > package.Length)
            {
                await RejectAsync(stream, PeerRejection.Invalid, ct);
                return;
            }

            package.Position = offset;
            var total = new byte[8];
            System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(total, package.Length);
            await PeerWire.WriteAsync(stream, PeerFrame.Ok, total, ct);

            var buffer = new byte[PeerWire.ChunkSize];
            int read;
            while ((read = await package.ReadAsync(buffer, ct)) > 0)
            {
                using var write = CancellationTokenSource.CreateLinkedTokenSource(ct);
                write.CancelAfter(options.WriteTimeout);
                await PeerWire.WriteAsync(stream, PeerFrame.Chunk, buffer.AsMemory(0, read), write.Token);
            }

            await PeerWire.WriteAsync(stream, PeerFrame.End, ReadOnlyMemory<byte>.Empty, ct);
            options.Audit.Record("update.package.served", served.Version, $"device={requester:D} offset={offset}");
        }
        finally
        {
            _packageSlots.Release();
        }
    }

    private async Task HandleFreshnessAsync(Stream stream, Guid requester, byte[] challenge, byte[] approvalHash, CancellationToken ct)
    {
        if (challenge.Length is < 16 or > 64 || approvalHash.Length != 64)
        {
            await RejectAsync(stream, PeerRejection.Invalid, ct);
            return;
        }

        var answer = options.Answerer.Answer(challenge, requester, Encoding.ASCII.GetString(approvalHash));
        if (answer.Envelope is null)
        {
            await RejectAsync(stream, PeerRejection.Refused, ct);
            return;
        }

        await PeerWire.WriteAsync(stream, PeerFrame.Ok, answer.Envelope, ct);
    }

    private sealed record Served(string Version, UpdateManifest Manifest, byte[] ManifestFile);

    /// <summary>Gemeinsame Bedingungen für Manifest und Paket; sendet bei „nein“ selbst die Ablehnung.</summary>
    private async Task<Served?> ServedPackageAsync(Stream stream, byte[] versionBytes, CancellationToken ct)
    {
        var version = Encoding.ASCII.GetString(versionBytes);
        if (!UpdateApproval.IsVersion(version))
        {
            await RejectAsync(stream, PeerRejection.Invalid, ct);
            return null;
        }

        if (options.Approvals.Current() is not { } current
            || current.Approval is not { Stopped: false, Scope: ApprovalScope.AllDevices } approval
            || options.Halt.IsHalted(approval))
        {
            await RejectAsync(stream, PeerRejection.NotServing, ct);
            return null;
        }

        var package = approval.Packages.FirstOrDefault(p => p.Version == version);
        var file = package is null || !options.Packages.Has(version) ? null : options.Packages.ReadManifest(version);
        if (package is null || file is null || !string.Equals(UpdateApproval.Sha256Hex(file), package.ManifestSha256, StringComparison.Ordinal))
        {
            await RejectAsync(stream, PeerRejection.NotFound, ct);
            return null;
        }

        var manifest = UpdateManifestFormat.Lese(file)?.Manifest;
        if (manifest is null || !CryptographicOperations.FixedTimeEquals(manifest.PaketSha256, Convert.FromHexString(package.PackageSha256)))
        {
            await RejectAsync(stream, PeerRejection.NotFound, ct);
            return null;
        }

        return new Served(version, manifest, file);
    }

    private static Task ReplyAsync(Stream stream, byte[]? payload, CancellationToken ct) =>
        payload is { Length: > 0 }
            ? PeerWire.WriteAsync(stream, PeerFrame.Ok, payload, ct)
            : RejectAsync(stream, PeerRejection.NotFound, ct);

    private static Task RejectAsync(Stream stream, PeerRejection kind, CancellationToken ct) =>
        PeerWire.WriteAsync(stream, PeerFrame.Rejected, new[] { (byte)kind }, ct);

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        _listener?.Stop();
        if (_acceptLoop is not null)
        {
            await _acceptLoop;
        }

        _cts?.Dispose();
    }
}
