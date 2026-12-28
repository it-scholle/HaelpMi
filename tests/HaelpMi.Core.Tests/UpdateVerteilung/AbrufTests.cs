using System.Net;
using System.Net.Sockets;
using System.Text;
using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Abruf vom Admin-PC über TCP (echte Verbindung auf Loopback): Freigabe, Manifest, Paket, Aktualität, Meldungen.</summary>
public sealed class AbrufTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _admin;
    private readonly Node _user;
    private readonly (string ManifestFile, string PackageFile, ApprovedPackage Approved) _files;

    public AbrufTests()
    {
        _admin = _kit.AdminNode();
        _user = _kit.UserNode();
        _files = _kit.PackageFiles("1.0.1");
        Assert.True(_admin.Packages.Import(_files.ManifestFile, _files.PackageFile).Success);
        _admin.InstalledVersion = "1.0.1";
        Assert.True(_admin.Issuer!.Issue(_admin.AllRequest(_files.Approved)).Success);
        _admin.Sync.MarkSynced();
        _admin.StartServer();
    }

    public void Dispose() => _kit.Dispose();

    private static CancellationToken Ct => CancellationToken.None;

    private async Task<PeerReply> Raw(PeerFrame type, Guid? group = null, Guid? requester = null, params byte[][] args)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(_admin.Endpoint.Address, _admin.Endpoint.Port);
        await using var stream = client.GetStream();
        await PeerWire.WriteAsync(stream, type, PeerWire.Request(group ?? _kit.Trust.Anker.Kundengruppe, requester ?? _user.Id, args.Select(a => (ReadOnlyMemory<byte>)a).ToArray()), CancellationToken.None);
        return await PeerWire.ReadAsync(stream, PeerWire.MaxFrame, CancellationToken.None) switch
        {
            { Type: PeerFrame.Ok } ok => new PeerReply(true, ok.Payload, null),
            { Type: PeerFrame.Rejected } no => new PeerReply(false, [], (PeerRejection)no.Payload[0]),
            _ => PeerReply.NetworkFailure,
        };
    }

    [Fact]
    public async Task Freigabe_WirdAusgeliefert_UndVomEmpfaengerGeprueft()
    {
        var reply = await _user.Client.GetApprovalAsync(_admin.Endpoint, Ct);

        Assert.True(reply.Ok);
        Assert.True(_user.Approvals.Offer(reply.Payload).Ok);
        Assert.Equal(_admin.Approvals.Current()!.ContentSha256, _user.Approvals.Current()!.ContentSha256);
    }

    [Fact]
    public async Task EinPcOhneAdminAusweis_LiefertNichtsAus()
    {
        _admin.ServesAsAdmin = false;

        var reply = await _user.Client.GetApprovalAsync(_admin.Endpoint, Ct);

        Assert.Equal(PeerRejection.NotServing, reply.Rejection);
    }

    [Fact]
    public async Task AndereKundengruppe_BekommtKeineAntwort()
    {
        var reply = await Raw(PeerFrame.GetApproval, group: Guid.NewGuid());

        Assert.False(reply.Ok);
        Assert.Null(reply.Rejection);

        // Gegenprobe: Mit der richtigen Kundengruppe antwortet derselbe PC.
        Assert.True((await Raw(PeerFrame.GetApproval)).Ok);
    }

    [Fact]
    public async Task UnsinnAufDemPort_WirdAbgelehnt_UndDerPortBleibtErreichbar()
    {
        using (var client = new TcpClient())
        {
            await client.ConnectAsync(_admin.Endpoint.Address, _admin.Endpoint.Port);
            await using var stream = client.GetStream();
            await stream.WriteAsync(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3 }, Ct);
            // Unter Windows kommt statt des Verbindungsendes ein Zurücksetzen der Verbindung; beides heißt „abgelehnt“.
            var answered = 0;
            try
            {
                answered = await stream.ReadAsync(new byte[16], Ct);
            }
            catch (IOException)
            {
            }

            Assert.Equal(0, answered);
        }

        Assert.True((await _user.Client.GetApprovalAsync(_admin.Endpoint, Ct)).Ok);
    }

    [Fact]
    public async Task Manifest_WirdNurAusgeliefert_WennEsDerFreigabeEntspricht()
    {
        var reply = await _user.Client.GetManifestAsync(_admin.Endpoint, "1.0.1", Ct);
        Assert.True(reply.Ok);
        Assert.Equal(_files.Approved.ManifestSha256, UpdateApproval.Sha256Hex(reply.Payload));

        Assert.Equal(PeerRejection.NotFound, (await _user.Client.GetManifestAsync(_admin.Endpoint, "1.0.2", Ct)).Rejection);
        Assert.Equal(PeerRejection.Invalid, (await Raw(PeerFrame.GetManifest, args: Encoding.ASCII.GetBytes("../../x"))).Rejection);
    }

    [Fact]
    public async Task VertauschtesManifestAufDemAdminPc_WirdNichtAusgeliefert()
    {
        var other = _kit.PackageFiles("1.0.1", from: "0.48.1");
        File.Copy(other.ManifestFile, Path.Combine(_admin.Dir, "pakete", "1.0.1", "paket.manifest"), overwrite: true);

        Assert.Equal(PeerRejection.NotFound, (await _user.Client.GetManifestAsync(_admin.Endpoint, "1.0.1", Ct)).Rejection);
    }

    [Fact]
    public async Task Paket_WirdVollstaendigGeladen()
    {
        var manifest = UpdateManifestOf(_files.ManifestFile);
        await using var part = new FileStream(Path.Combine(_user.Dir, "teil"), FileMode.Create, FileAccess.ReadWrite);

        var result = await _user.Client.DownloadPackageAsync(_admin.Endpoint, "1.0.1", manifest.Groesse, part, Ct);

        Assert.Equal(DownloadOutcome.Complete, result.Outcome);
        part.Position = 0;
        Assert.Equal(File.ReadAllBytes(_files.PackageFile), await ReadAll(part));
    }

    [Fact]
    public async Task AbgebrochenerAbruf_WirdAnDerAbbruchstelleFortgesetzt()
    {
        var size = UpdateManifestOf(_files.ManifestFile).Groesse;
        var whole = File.ReadAllBytes(_files.PackageFile);
        var path = Path.Combine(_user.Dir, "teil");
        File.WriteAllBytes(path, whole[..70_000]);
        await using var part = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);

        var result = await _user.Client.DownloadPackageAsync(_admin.Endpoint, "1.0.1", size, part, Ct);

        Assert.Equal(DownloadOutcome.Complete, result.Outcome);
        part.Position = 0;
        Assert.Equal(whole, await ReadAll(part));
    }

    [Fact]
    public async Task FalscheGroesseImManifest_BrichtDenAbrufAb()
    {
        await using var part = new FileStream(Path.Combine(_user.Dir, "teil"), FileMode.Create, FileAccess.ReadWrite);

        var result = await _user.Client.DownloadPackageAsync(_admin.Endpoint, "1.0.1", 12345, part, Ct);

        Assert.Equal(DownloadOutcome.WrongSize, result.Outcome);
    }

    [Fact]
    public async Task Paket_WirdNichtMehrAusgeliefert_NachStoppAnhaltenOderBeiFreigabeNurFuerEinenPc()
    {
        var manifest = UpdateManifestOf(_files.ManifestFile);
        await using var part = new FileStream(Path.Combine(_user.Dir, "teil"), FileMode.Create, FileAccess.ReadWrite);
        var approval = _admin.Approvals.Current()!.Approval;

        _admin.Halt.Halt(approval, "1.0.1", 3);
        Assert.Equal(PeerRejection.NotServing, (await _user.Client.DownloadPackageAsync(_admin.Endpoint, "1.0.1", manifest.Groesse, part, Ct)).Rejection);
        Assert.Equal(PeerRejection.NotServing, (await _user.Client.GetManifestAsync(_admin.Endpoint, "1.0.1", Ct)).Rejection);

        // Die Freigabe selbst wird weiter ausgeliefert: Ein Stopp muss alle erreichen.
        Assert.True((await _user.Client.GetApprovalAsync(_admin.Endpoint, Ct)).Ok);

        // Gegenprobe: Eine neue, höhere Freigabe hebt das Anhalten auf.
        Assert.True(_admin.Issuer!.Issue(_admin.AllRequest(_files.Approved)).Success);
        Assert.Equal(DownloadOutcome.Complete, (await _user.Client.DownloadPackageAsync(_admin.Endpoint, "1.0.1", manifest.Groesse, part, Ct)).Outcome);
    }

    [Fact]
    public async Task NachStopp_WirdNichtsMehrAusgeliefert_DerStoppSelbstSchon()
    {
        var stop = _admin.Issuer!.Stop();

        Assert.Equal(PeerRejection.NotServing, (await _user.Client.GetManifestAsync(_admin.Endpoint, "1.0.1", Ct)).Rejection);
        var approval = await _user.Client.GetApprovalAsync(_admin.Endpoint, Ct);
        Assert.Equal(stop.Envelope, approval.Payload);
    }

    [Fact]
    public async Task HoechstensDreiPcsLadenGleichzeitig_DerVierteBekommtBesetzt()
    {
        var kit = new VerteilungKit();
        var admin = kit.AdminNode();
        var big = new byte[40 * 1024 * 1024];
        new Random(1).NextBytes(big);
        var files = kit.PackageFiles("1.0.1", package: big);
        admin.Packages.Import(files.ManifestFile, files.PackageFile);
        admin.InstalledVersion = "1.0.1";
        admin.Issuer!.Issue(admin.AllRequest(files.Approved));
        admin.StartServer(maxParallelPackages: 3);
        var holders = new List<TcpClient>();
        try
        {
            for (var i = 0; i < 3; i++)
            {
                var holder = new TcpClient();
                await holder.ConnectAsync(admin.Endpoint.Address, admin.Endpoint.Port);
                var stream = holder.GetStream();
                var offset = new byte[8];
                await PeerWire.WriteAsync(stream, PeerFrame.GetPackage, PeerWire.Request(kit.Trust.Anker.Kundengruppe, Guid.NewGuid(), Encoding.ASCII.GetBytes("1.0.1"), offset), CancellationToken.None);
                Assert.Equal(PeerFrame.Ok, (await PeerWire.ReadAsync(stream, 64, CancellationToken.None))!.Value.Type);
                holders.Add(holder);
            }

            using var fourth = new TcpClient();
            await fourth.ConnectAsync(admin.Endpoint.Address, admin.Endpoint.Port);
            var s4 = fourth.GetStream();
            await PeerWire.WriteAsync(s4, PeerFrame.GetPackage, PeerWire.Request(kit.Trust.Anker.Kundengruppe, Guid.NewGuid(), Encoding.ASCII.GetBytes("1.0.1"), new byte[8]), CancellationToken.None);
            var reply = await PeerWire.ReadAsync(s4, 64, CancellationToken.None);

            Assert.Equal(PeerFrame.Rejected, reply!.Value.Type);
            Assert.Equal((byte)PeerRejection.Busy, reply.Value.Payload[0]);
        }
        finally
        {
            holders.ForEach(h => h.Dispose());
            kit.Dispose();
        }
    }

    [Fact]
    public async Task Aktualitaet_WirdUeberTcpBestaetigt_UndVomDienstGeprueft()
    {
        var current = _admin.Approvals.Current()!;
        var verifier = new FreshnessVerifier(_kit.Clock, TimeSpan.FromSeconds(60));
        var challenge = verifier.Issue();

        var reply = await _user.Client.RequestFreshnessAsync(_admin.Endpoint, challenge.Value, current.ContentSha256, Ct);

        Assert.True(reply.Ok);
        Assert.Null(verifier.Verify(challenge, reply.Payload, current.Verified, _user.Id, _user.TrustSync.CurrentList()!));
    }

    [Fact]
    public async Task Aktualitaet_WirdNachStoppVerweigert()
    {
        var hash = _admin.Approvals.Current()!.ContentSha256;
        _admin.Issuer!.Stop();

        Assert.Equal(PeerRejection.Refused, (await _user.Client.RequestFreshnessAsync(_admin.Endpoint, new byte[32], hash, Ct)).Rejection);
    }

    [Fact]
    public async Task Aktualitaet_UnsinnigeEingaben_WerdenAbgelehnt()
    {
        var hash = Encoding.ASCII.GetBytes(_admin.Approvals.Current()!.ContentSha256);

        Assert.Equal(PeerRejection.Invalid, (await Raw(PeerFrame.Freshness, args: [new byte[3], hash])).Rejection);
        Assert.Equal(PeerRejection.Invalid, (await Raw(PeerFrame.Freshness, args: [new byte[32], new byte[5]])).Rejection);
    }

    [Fact]
    public async Task Meldung_KommtAnUndHaeltNachDreiFehlschlaegenDieVerteilungAn()
    {
        var devices = Enumerable.Range(0, 3).Select(_ => _kit.UserNode()).ToList();
        foreach (var device in devices)
        {
            var report = new UpdateReport(device.Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1);
            Assert.True((await device.Client.PostReportAsync(_admin.Endpoint, device.ReportSigner.Sign(report)!, Ct)).Ok);
        }

        Assert.True(_admin.Halt.IsHalted(_admin.Approvals.Current()!.Approval));
        Assert.Equal(PeerRejection.NotServing, (await _user.Client.GetManifestAsync(_admin.Endpoint, "1.0.1", Ct)).Rejection);
        Assert.True(_admin.Audit.Has("update.distribution.halted"));
    }

    [Fact]
    public async Task Meldung_ImNamenEinesAnderenPcs_WirdAbgelehnt()
    {
        var other = _kit.UserNode();
        var forged = _user.ReportSigner.Sign(new UpdateReport(other.Id, "1.0.1", false, "SelbsttestFehlgeschlagen", 1, 1, 1))!;

        Assert.Equal(PeerRejection.Refused, (await _user.Client.PostReportAsync(_admin.Endpoint, forged, Ct)).Rejection);
        Assert.Null(_admin.Reports.For(other.Id));
    }

    [Fact]
    public async Task Meldungen_KoennenAbgeholtUndEinzelnGeprueftWerden()
    {
        await _user.Client.PostReportAsync(_admin.Endpoint, _user.ReportSigner.Sign(new UpdateReport(_user.Id, "1.0.1", true, "OK", 1, 1, 1))!, Ct);
        var third = _kit.UserNode();

        var envelopes = await third.Client.GetReportsAsync(_admin.Endpoint, Ct);

        Assert.Single(envelopes!);
        Assert.Equal(ReportOutcome.Accepted, third.Reports.Accept(envelopes![0]).Outcome);
        Assert.True(third.Reports.For(_user.Id)!.Report.Success);
    }

    [Fact]
    public async Task Vertrauensliste_WirdAusgeliefert()
    {
        var reply = await _user.Client.GetTrustListAsync(_admin.Endpoint, Ct);

        Assert.True(reply.Ok);
        Assert.Equal(_kit.InitialList, reply.Payload);
    }

    [Fact]
    public async Task NichtErreichbarerAdminPc_IstEinNetzfehler_KeineAblehnung()
    {
        var dead = new TcpListener(IPAddress.Loopback, 0);
        dead.Start();
        var port = ((IPEndPoint)dead.LocalEndpoint).Port;
        dead.Stop();

        var reply = await _user.Client.GetApprovalAsync(new PeerEndpoint(IPAddress.Loopback, port), Ct);

        Assert.False(reply.Ok);
        Assert.Null(reply.Rejection);
    }

    private static HaelpMi.Core.Updates.UpdateManifest UpdateManifestOf(string file) =>
        HaelpMi.Core.Updates.UpdateManifestFormat.Lese(File.ReadAllBytes(file))!.Manifest;

    private static async Task<byte[]> ReadAll(Stream stream)
    {
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }
}
