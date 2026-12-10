using System.IO.Pipes;
using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.UpdateService.Windows;

namespace HaelpMi.UpdateService;

/// <summary>
/// Der Windows-Dienst (SYSTEM): nimmt über die lokale Named Pipe genau vier Befehle an und spricht nie ins Netz. Prüfung,
/// Ablage und Vorbereitung eines Updates liegen in <see cref="UpdateServiceHandler"/>; die Installation selbst übernimmt der
/// Helfer, weil der Installer auch diesen Dienst ersetzt.
/// </summary>
public sealed class UpdateServiceWorker
{
    private const int MaxInstances = 32;
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromMinutes(15);

    /// <param name="entered">Zeitpunkt, zu dem <c>Main</c> begann; dient der Startzeit-Zeile im Dienst-Log.</param>
    public async Task RunAsync(DateTimeOffset entered, CancellationToken stoppingToken)
    {
        var paths = UpdateServicePaths.ForThisMachine();
        var composition = new ServiceComposition(paths);
        var blockReason = Start(composition);
        LogStartTimes(composition, entered);

        var anchor = composition.LoadAnchor();
        var trustList = composition.CreateTrustListStore(anchor);
        var clock = TimeProvider.System;
        var environment = new WindowsUpdateEnvironment(paths, () => null);
        var preparer = new UpdatePreparer(paths, environment, composition.Journal, composition.Audit);
        preparer.DiscardStalePreparation();
        var handler = new UpdateServiceHandler(
            composition.CreateChecker(trustList, anchor, clock),
            preparer,
            paths,
            () => composition.ReadDevice(anchor),
            composition.State,
            composition.Journal,
            composition.Handshake,
            trustList,
            composition.Audit,
            ServiceComposition.ServiceVersion,
            composition.InstalledVersion,
            () => blockReason,
            new HandlerLimits(),
            clock);

        await AcceptLoopAsync(handler, composition, stoppingToken);
    }

    // Macht einen späteren Fehler 1053 messbar: Zeit bis Main (Prozessstart, Laden der Laufzeit) und Zeit der Initialisierung danach.
    private static void LogStartTimes(ServiceComposition composition, DateTimeOffset entered)
    {
        try
        {
            var processStart = new DateTimeOffset(System.Diagnostics.Process.GetCurrentProcess().StartTime);
            composition.Log.Info(
                "Start",
                $"Prozessstart bis Main {(entered - processStart).TotalMilliseconds:F0} ms, Main bis Dienst bereit {(DateTimeOffset.UtcNow - entered).TotalMilliseconds:F0} ms.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            composition.Log.Warning("Start", "Die Startzeit des Prozesses ließ sich nicht lesen.", ex);
        }
    }

    /// <returns>Grund für das Verweigern von Updates, sonst <c>null</c>.</returns>
    private static string? Start(ServiceComposition composition)
    {
        try
        {
            ProcessHardening.EnableRedirectionGuard();
        }
        catch (InvalidOperationException ex)
        {
            composition.Log.Error("Start", "RedirectionGuard fehlt, Updates werden verweigert.", ex);
            return "RedirectionGuard";
        }

        return composition.PrepareAndCheck();
    }

    private static async Task AcceptLoopAsync(UpdateServiceHandler handler, ServiceComposition composition, CancellationToken stop)
    {
        using var slots = new SemaphoreSlim(MaxInstances);
        var first = true;
        while (!stop.IsCancellationRequested)
        {
            NamedPipeServerStream server;
            try
            {
                server = CreateServer(first);
                first = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ist der Name schon belegt, bevor der Dienst läuft, könnte ein Fremder ihn besetzt halten. Der Dienst arbeitet nie mit einem
                // fremden Server, bleibt aber am Leben und versucht es weiter, damit ein Update oder Rückweg nicht am Start scheitert.
                composition.Log.Error("Pipe", first ? "Der Pipe-Name ist belegt. Der Dienst wartet." : "Die Pipe ließ sich nicht erstellen.", ex);
                await Task.Delay(TimeSpan.FromSeconds(1), stop);
                continue;
            }

            try
            {
                await server.WaitForConnectionAsync(stop);
            }
            catch (OperationCanceledException)
            {
                await server.DisposeAsync();
                return;
            }
            catch (IOException ex)
            {
                composition.Log.Warning("Pipe", "Fehler beim Warten auf eine Verbindung.", ex);
                await server.DisposeAsync();
                continue;
            }

            if (!slots.Wait(0, CancellationToken.None))
            {
                await server.DisposeAsync();
                continue;
            }

            _ = Task.Run(() => ServeAsync(server, handler, composition, slots, stop), CancellationToken.None);
        }
    }

    private static async Task ServeAsync(
        NamedPipeServerStream server, UpdateServiceHandler handler, ServiceComposition composition, SemaphoreSlim slots, CancellationToken stop)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(ConnectionTimeout);
            await handler.HandleAsync(server, new ClientInfo(PipePeer.ClientProcessId(server)), timeout.Token);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            composition.Log.Error("Pipe", "Fehler bei einer Verbindung.", ex);
        }
        finally
        {
            await server.DisposeAsync();
            slots.Release();
        }
    }

    // Nur die erste Instanz trägt FirstPipeInstance: Belegt schon jemand den Namen, scheitert sie, statt dass der Dienst neben einem fremden Server läuft.
    private static NamedPipeServerStream CreateServer(bool first) =>
        NamedPipeServerStreamAcl.Create(
            AppConstants.UpdateServiceIpcPipeName,
            PipeDirection.InOut,
            MaxInstances,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | (first ? PipeOptions.FirstPipeInstance : PipeOptions.None),
            inBufferSize: 0,
            outBufferSize: 0,
            PipePeer.CreateSecurity());
}
