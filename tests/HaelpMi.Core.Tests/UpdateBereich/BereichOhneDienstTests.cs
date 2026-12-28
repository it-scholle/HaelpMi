using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Der Bereich „Updates“ lädt auch, wenn der Update-Dienst fehlt oder nicht antwortet (er startet auf manchen PCs verzögert).</summary>
public sealed class BereichOhneDienstTests
{
    private sealed class HangingLink : IUpdateServiceLink
    {
        public Task<ServiceStatus?> GetStatusAsync(CancellationToken ct) => new TaskCompletionSource<ServiceStatus?>().Task;

        public Task<ServiceReply> InstallAsync(ReadOnlyMemory<byte> m, ReadOnlyMemory<byte> a, Stream p, Func<byte[], CancellationToken, Task<byte[]>> f, Func<Task<bool>> b, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<bool> SubmitTrustListAsync(ReadOnlyMemory<byte> list, CancellationToken ct) => Task.FromResult(false);
    }

    private sealed class ThrowingLink : IUpdateServiceLink
    {
        public Task<ServiceStatus?> GetStatusAsync(CancellationToken ct) => throw new IOException("Pipe fehlt");

        public Task<ServiceReply> InstallAsync(ReadOnlyMemory<byte> m, ReadOnlyMemory<byte> a, Stream p, Func<byte[], CancellationToken, Task<byte[]>> f, Func<Task<bool>> b, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<bool> SubmitTrustListAsync(ReadOnlyMemory<byte> list, CancellationToken ct) => Task.FromResult(false);
    }

    [Fact]
    public async Task AntwortetDerDienstNie_LiefertDerStandTrotzdemInnerhalbDerFrist()
    {
        using var k = new BereichKit(link: new HangingLink(), serviceTimeout: TimeSpan.FromMilliseconds(300));

        var reply = await k.Send(UpdateAreaAction.GetSnapshot).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(UpdateAreaCode.Ok, reply.Code);
        Assert.NotNull(reply.Snapshot);
        Assert.False(reply.Snapshot!.ServiceReachable);
    }

    [Fact]
    public async Task FehltDerDienst_LiefertDerStandOhneIhn()
    {
        using var k = new BereichKit(link: new ThrowingLink());

        var reply = await k.Send(UpdateAreaAction.GetSnapshot).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(UpdateAreaCode.Ok, reply.Code);
        Assert.False(reply.Snapshot!.ServiceReachable);
    }

    [Fact]
    public async Task HaengtDerGanzeStand_KommtEinFehlercodeStattEndlosemLaden()
    {
        // Die Frist für den Dienst ist länger als die Gesamtfrist: erzwingt den Abbruch des ganzen Stands.
        using var k = new BereichKit(link: new HangingLink(), serviceTimeout: TimeSpan.FromSeconds(30), snapshotTimeout: TimeSpan.FromMilliseconds(300));

        var reply = await k.Send(UpdateAreaAction.GetSnapshot).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(UpdateAreaCode.Failed, reply.Code);
        Assert.Null(reply.Snapshot);
    }
}
