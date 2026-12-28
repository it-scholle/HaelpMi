using System.Net;
using System.Net.Sockets;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Normalfall: Nur ein Admin-PC ist an. Er gibt trotzdem frei und holt den Stand der anderen nach, sobald sie antworten.</summary>
public sealed class AlleinAdminTests : IDisposable
{
    private readonly VerteilungKit _kit = new();
    private readonly Node _other;
    private readonly Node _alone;
    private readonly (string ManifestFile, string PackageFile, ApprovedPackage Approved) _files;
    private readonly ReconcileTrigger _trigger;
    private PeerEndpoint _peer;

    public AlleinAdminTests()
    {
        _other = _kit.AdminNode();
        _alone = _kit.AdminNode();
        _files = _kit.PackageFiles("1.0.1");
        foreach (var node in new[] { _other, _alone })
        {
            Assert.True(node.Packages.Import(_files.ManifestFile, _files.PackageFile).Success);
            node.InstalledVersion = "1.0.1";
        }

        _other.StartServer();
        _peer = Unreachable();
        var reconciler = new ApprovalReconciler(_alone.Client, _alone.Approvals, _alone.Sync, _alone.Audit);
        _trigger = new ReconcileTrigger(_alone.Sync, ct => reconciler.ReconcileAsync([_peer], ct), TimeProvider.System, TimeSpan.FromSeconds(60));
    }

    public void Dispose() => _kit.Dispose();

    private static CancellationToken Ct => CancellationToken.None;

    private static PeerEndpoint Unreachable()
    {
        var dead = new TcpListener(IPAddress.Loopback, 0);
        dead.Start();
        var port = ((IPEndPoint)dead.LocalEndpoint).Port;
        dead.Stop();
        return new PeerEndpoint(IPAddress.Loopback, port);
    }

    [Fact]
    public async Task OhneAntwort_ArbeitetDerAdminPcAllein_UndGibtFrei()
    {
        Assert.False(_alone.Sync.MayConfirm);

        var summary = await _trigger.StartupAsync(Ct);

        Assert.False(summary!.Synced);
        Assert.True(_alone.Sync.MayConfirm);
        Assert.False(_alone.Sync.IsSynced);
        Assert.True(_alone.Issuer!.Issue(_alone.AllRequest(_files.Approved)).Success);
    }

    [Fact]
    public async Task SpaetererAdminPc_HoehereNummerWirdUebernommen_AuchEinStopp()
    {
        Assert.True(_other.Issuer!.Issue(_other.AllRequest(_files.Approved)).Success);
        Assert.True(_other.Issuer!.Stop().Success);
        await _trigger.StartupAsync(Ct);
        Assert.Null(_alone.Approvals.Current());
        _peer = _other.Endpoint;

        var summary = await _trigger.OnAdminSeenAsync(Ct);

        Assert.Equal(1, summary!.Adopted);
        Assert.True(_alone.Approvals.Current()!.Approval.Stopped);
        Assert.Equal(2, _alone.Approvals.Current()!.Approval.Number);
        Assert.True(_alone.Issuer!.Issue(_alone.AllRequest(_files.Approved)).Success);
        Assert.Equal(3, _alone.Approvals.Current()!.Approval.Number);
    }

    [Fact]
    public async Task OhneLebenszeichen_HoltDerWiederholerDenStandNach_UndHoertDannAuf()
    {
        Assert.True(_other.Issuer!.Issue(_other.AllRequest(_files.Approved)).Success);
        await _trigger.StartupAsync(Ct);
        _peer = _other.Endpoint;

        var summary = await _trigger.RetryUntilSyncedAsync(TimeSpan.FromMilliseconds(20), Ct).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(1, summary!.Adopted);
        Assert.True(_alone.Sync.IsSynced);
        Assert.Null(await _trigger.OnAdminSeenAsync(Ct));
    }
}
