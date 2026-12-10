using System.Net;
using System.Net.Sockets;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Ein belegter Alarmport darf nicht still bleiben und muss sich nach Freigabe nachträglich binden lassen (#347).</summary>
// Feste Relay-Pipe-Namen: parallel laufende Kanal-Tests würden sich gegenseitig zum Satellite machen.
[CollectionDefinition("Alarmkanal", DisableParallelization = true)]
public class AlarmkanalSammlung;

[Collection("Alarmkanal")]
public class PortBindungTests
{
    private static LiveIdentity MakeIdentity() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "PC", "User", "Raum", "1", Role.User, false, "9.9.9", 0, DateTimeOffset.UtcNow);

    private static int GetFreeTcpPort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        while (!condition() && !cts.IsCancellationRequested)
        {
            await Task.Delay(100);
        }
    }

    [Fact]
    public void Backoff_WaechstBisZurObergrenzeUndZaehltVersuche()
    {
        var backoff = new BindBackoff(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(8), new Random(1));

        var waits = Enumerable.Range(0, 8).Select(_ => backoff.Naechster()).ToList();

        Assert.Equal(8, backoff.Versuche);
        Assert.InRange(waits[0], TimeSpan.FromSeconds(0.75), TimeSpan.FromSeconds(1.25));
        Assert.True(waits[3] > waits[0]);
        Assert.All(waits, w => Assert.True(w <= TimeSpan.FromSeconds(8)));
        Assert.True(waits[^1] >= TimeSpan.FromSeconds(6), "Am Ende liegt der Abstand nahe der Obergrenze.");
    }

    [Fact]
    public void AntwortetLokal_UnterscheidetBelegtMitAnnahmeVonNiemand()
    {
        var port = GetFreeTcpPort();
        Assert.False(PortBindung.AntwortetLokal(port, TimeSpan.FromMilliseconds(500)));

        using var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        Assert.True(PortBindung.AntwortetLokal(port, TimeSpan.FromMilliseconds(500)));
    }

    [Fact]
    public async Task AlarmChannel_BindetNachtraeglich_WennDerBelegendeProzessDenPortFreigibt()
    {
        var port = GetFreeTcpPort();
        var fremd = new TcpListener(IPAddress.Any, port);
        fremd.Start();

        await using var channel = new AlarmChannel(MakeIdentity);
        channel.Start(port);
        Assert.False(channel.IsPrimary);

        fremd.Stop();

        await WaitUntilAsync(() => channel.IsPrimary, TimeSpan.FromSeconds(40));
        Assert.True(channel.IsPrimary, "Der Kanal hat den freigegebenen Port nicht nachträglich gebunden.");
    }

    [Fact]
    public async Task AlarmFeedbackChannel_BindetNachtraeglich_WennDerBelegendeProzessDenPortFreigibt()
    {
        var port = GetFreeTcpPort();
        var fremd = new TcpListener(IPAddress.Any, port);
        fremd.Start();

        await using var channel = new AlarmFeedbackChannel(MakeIdentity);
        channel.Start(port);
        Assert.False(channel.IsPrimary);

        fremd.Stop();

        await WaitUntilAsync(() => channel.IsPrimary, TimeSpan.FromSeconds(40));
        Assert.True(channel.IsPrimary, "Der Kanal hat den freigegebenen Port nicht nachträglich gebunden.");
    }
}
