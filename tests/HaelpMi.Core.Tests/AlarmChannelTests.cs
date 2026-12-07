using System.Net;
using System.Net.Sockets;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Storage;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Issue #9 (Fast User Switching ohne Logout/Reboot): deckt die Primary/Satellite-
/// Entscheidung von <see cref="AlarmChannel"/> über echten Loopback-TCP + einen echten
/// Named Pipe ab (kein Mock - beide sind reine lokale IPC, verändern das ausführende
/// System nicht, gleiches Prinzip wie die bestehenden AlarmTcpListener-Tests in
/// NetworkingTests.cs).
/// </summary>
public class AlarmChannelTests
{
    private static LiveIdentity MakeIdentity(Guid customerGroupId, Guid deviceId) =>
        new(customerGroupId, deviceId, "PC", "User", "Raum", "1", Role.User, false, "9.9.9", 0, DateTimeOffset.UtcNow);

    [Fact]
    public async Task SecondInstance_BecomesSatellite_AndReceivesAlarmRelayedFromPrimary()
    {
        var customerGroupId = Guid.NewGuid();
        var receiverDeviceId = Guid.NewGuid();
        var identity = MakeIdentity(customerGroupId, receiverDeviceId);
        var port = GetFreeTcpPort();

        await using var primary = new AlarmChannel(() => identity);
        await using var satellite = new AlarmChannel(() => identity);

        primary.Start(port);
        Assert.True(primary.IsPrimary);

        var satelliteReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        satellite.AlarmReceived += (_, _) => satelliteReceived.TrySetResult();

        satellite.Start(port);
        Assert.False(satellite.IsPrimary);

        // Alarm mehrfach senden statt fest zu verzögern - der Satellite verbindet sich
        // asynchron über den Relay-Pipe, ein einzelner Sendeversuch könnte zu früh kommen.
        var senderIdentity = MakeIdentity(customerGroupId, Guid.NewGuid());
        var target = new DeviceEntry { DeviceId = receiverDeviceId, IpAddress = "127.0.0.1", TcpPort = port };
        var profile = new AlarmProfile { Text = "Testalarm", ResponseThreshold = 1 };
        var sender = new AlarmSender();

        using var overallTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!satelliteReceived.Task.IsCompleted && !overallTimeout.IsCancellationRequested)
        {
            await sender.SendAsync(profile, Guid.NewGuid(), senderIdentity, new[] { target });
            await Task.WhenAny(satelliteReceived.Task, Task.Delay(TimeSpan.FromMilliseconds(300)));
        }

        Assert.True(satelliteReceived.Task.IsCompleted, "Satellite hat den über die Primary relayten Alarm nicht empfangen.");
    }

    /// <summary>
    /// Der Agent startet den Kanal auf dem UI-Thread. Liefe der Empfang dort weiter, hielte er das Alarmfenster auf,
    /// und ein Fehler beim Öffnen risse die Verbindung zur Primary ab, ohne Ton und ohne Log.
    /// </summary>
    [Fact]
    public async Task SatelliteStartedOnUiContext_HandlesAlarmOutsideOfIt()
    {
        var customerGroupId = Guid.NewGuid();
        var receiverDeviceId = Guid.NewGuid();
        var identity = MakeIdentity(customerGroupId, receiverDeviceId);
        var port = GetFreeTcpPort();

        await using var primary = new AlarmChannel(() => identity);
        await using var satellite = new AlarmChannel(() => identity);
        primary.Start(port);

        var kontextBeimEmpfang = new TaskCompletionSource<SynchronizationContext?>(TaskCreationOptions.RunContinuationsAsynchronously);
        satellite.AlarmReceived += (_, _) => kontextBeimEmpfang.TrySetResult(SynchronizationContext.Current);

        var uiKontext = new UiKontextErsatz();
        var vorher = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(uiKontext);
        try
        {
            satellite.Start(port);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(vorher);
        }

        Assert.False(satellite.IsPrimary);
        var senderIdentity = MakeIdentity(customerGroupId, Guid.NewGuid());
        var target = new DeviceEntry { DeviceId = receiverDeviceId, IpAddress = "127.0.0.1", TcpPort = port };
        var sender = new AlarmSender();
        using var overallTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!kontextBeimEmpfang.Task.IsCompleted && !overallTimeout.IsCancellationRequested)
        {
            await sender.SendAsync(new AlarmProfile { Text = "Testalarm", ResponseThreshold = 1 }, Guid.NewGuid(), senderIdentity, new[] { target });
            await Task.WhenAny(kontextBeimEmpfang.Task, Task.Delay(TimeSpan.FromMilliseconds(300)));
        }

        Assert.True(kontextBeimEmpfang.Task.IsCompleted, "Satellite hat den Alarm nicht empfangen.");
        Assert.IsNotType<UiKontextErsatz>(await kontextBeimEmpfang.Task);
    }

    private sealed class UiKontextErsatz : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => ThreadPool.QueueUserWorkItem(_ =>
        {
            SetSynchronizationContext(this);
            try
            {
                d(state);
            }
            finally
            {
                SetSynchronizationContext(null);
            }
        });
    }

    [Fact]
    public async Task PrimaryDisposed_SatellitePromotesItselfToNewPrimary()
    {
        var identity = MakeIdentity(Guid.NewGuid(), Guid.NewGuid());
        var port = GetFreeTcpPort();

        var primary = new AlarmChannel(() => identity);
        await using var satellite = new AlarmChannel(() => identity);

        primary.Start(port);
        satellite.Start(port);

        // Dem Satellite Zeit geben, sich mit der Primary zu verbinden, bevor diese verschwindet.
        await Task.Delay(TimeSpan.FromSeconds(1));

        await primary.DisposeAsync();

        var promoted = false;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!timeout.IsCancellationRequested)
        {
            if (satellite.IsPrimary)
            {
                promoted = true;
                break;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        Assert.True(promoted, "Satellite hat den freigewordenen TCP-Port nach Wegfall der Primary nicht übernommen.");
    }

    [Fact]
    public async Task Primary_PopupSuppressed_WithoutSatellite_SendsNoAck()
    {
        // Nutzerwechsel: die eigene Sitzung ist weggeschaltet, die neue hat noch keinen Agent - niemand sieht das Popup.
        var customerGroupId = Guid.NewGuid();
        var receiverDeviceId = Guid.NewGuid();
        var identity = MakeIdentity(customerGroupId, receiverDeviceId);
        var port = GetFreeTcpPort();

        await using var primary = new AlarmChannel(() => identity);
        primary.AlarmReceived += (_, args) => args.ReportDisplayed(false);
        primary.Start(port);

        var result = await SendOneAsync(customerGroupId, receiverDeviceId, port);

        Assert.Equal(0, result.AckedCount);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Primary_PopupSuppressed_AcksOnlyIfSatelliteDisplays(bool satelliteDisplays, int expectedAcks)
    {
        var customerGroupId = Guid.NewGuid();
        var receiverDeviceId = Guid.NewGuid();
        var identity = MakeIdentity(customerGroupId, receiverDeviceId);
        var port = GetFreeTcpPort();

        await using var primary = new AlarmChannel(() => identity);
        await using var satellite = new AlarmChannel(() => identity);
        primary.AlarmReceived += (_, args) => args.ReportDisplayed(false);
        var satelliteReceived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        satellite.AlarmReceived += (_, args) =>
        {
            args.ReportDisplayed(satelliteDisplays);
            satelliteReceived.TrySetResult();
        };

        primary.Start(port);
        satellite.Start(port);
        Assert.False(satellite.IsPrimary);

        // Der Satellite verbindet sich asynchron; erst messen, wenn er relayte Alarme sicher bekommt.
        using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!satelliteReceived.Task.IsCompleted && !connectTimeout.IsCancellationRequested)
        {
            await SendOneAsync(customerGroupId, receiverDeviceId, port);
            await Task.WhenAny(satelliteReceived.Task, Task.Delay(TimeSpan.FromMilliseconds(300)));
        }
        Assert.True(satelliteReceived.Task.IsCompleted, "Satellite hat den über die Primary relayten Alarm nicht empfangen.");
        // Die Anmeldung als antwortfähig liest die Primary asynchron; erst danach zählt die Antwort.
        await Task.Delay(TimeSpan.FromMilliseconds(300));

        var result = await SendOneAsync(customerGroupId, receiverDeviceId, port);

        Assert.Equal(expectedAcks, result.AckedCount);
    }

    private static Task<AlarmSendResult> SendOneAsync(Guid customerGroupId, Guid receiverDeviceId, int port)
    {
        var senderIdentity = MakeIdentity(customerGroupId, Guid.NewGuid());
        var target = new DeviceEntry { DeviceId = receiverDeviceId, IpAddress = "127.0.0.1", TcpPort = port };
        return new AlarmSender().SendAsync(new AlarmProfile { Text = "Testalarm", ResponseThreshold = 1 }, Guid.NewGuid(), senderIdentity, new[] { target });
    }

    private static int GetFreeTcpPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
