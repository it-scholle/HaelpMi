using System.Diagnostics;
using System.IO.Pipes;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking.Protocol;

namespace HaelpMi.Core.Ipc;

/// <summary>
/// Hosted by HaelpMi.Agent: a local named-pipe request/response server so
/// HaelpMi.Config - a separate process, deliberately (FR-16) - can ask the Agent to
/// re-broadcast, search again, or run a self-test, since the Agent is the process that
/// actually owns the UDP/TCP sockets (5.2). Pipe-Name ist sitzungsgebunden (siehe
/// <see cref="IpcPipeNaming"/>), damit Config bei Fast User Switching immer den Agent der
/// eigenen Sitzung erreicht, nicht den einer anderen (Issue #9).
/// </summary>
public sealed class IpcServer : IAsyncDisposable
{
    private readonly Dictionary<IpcCommandType, Func<IpcRequest, Task<IpcResponse>>> _handlers = new();
    private readonly Dictionary<IpcCommandType, Func<IDisposable>> _holdHandlers = new();
    private readonly string _pipeName;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;

    /// <param name="pipeName">Nur für Tests; sonst die Pipe dieser Windows-Sitzung.</param>
    public IpcServer(string? pipeName = null)
    {
        _pipeName = pipeName ?? IpcPipeNaming.BuildSessionScopedPipeName(Process.GetCurrentProcess().SessionId);
        On(IpcCommandType.Ping, () => Task.FromResult(new IpcResponse(true)));
    }

    public void On(IpcCommandType command, Func<Task<IpcResponse>> handler) => _handlers[command] = _ => handler();

    /// <summary>Für Befehle mit Nutzlast (<see cref="IpcRequest.Argument"/>).</summary>
    public void On(IpcCommandType command, Func<IpcRequest, Task<IpcResponse>> handler) => _handlers[command] = handler;

    /// <summary>
    /// Befehl, dessen Wirkung an der Verbindung hängt: <paramref name="begin"/> läuft beim Eingang, das Ergebnis wird
    /// freigegeben, sobald der Client die Verbindung schließt oder sein Prozess endet (auch durch Absturz).
    /// </summary>
    public void OnHold(IpcCommandType command, Func<IDisposable> begin) => _holdHandlers[command] = begin;

    public void Start()
    {
        if (_cts is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _acceptLoop = AcceptLoopAsync(_cts.Token);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var server = new NamedPipeServerStream(
                _pipeName, PipeDirection.InOut, maxNumberOfServerInstances: 10,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

            try
            {
                await server.WaitForConnectionAsync(ct);
            }
            catch (OperationCanceledException)
            {
                server.Dispose();
                return;
            }
            catch (IOException)
            {
                server.Dispose();
                continue;
            }

            _ = HandleConnectionAsync(server, ct);
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream server, CancellationToken ct)
    {
        using var _ = server;
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(30));

            using var reader = new StreamReader(server, NetworkSerializer.Encoding, leaveOpen: true);
            var line = await reader.ReadLineAsync(timeoutCts.Token);
            if (line is null)
            {
                return;
            }

            IpcRequest? request;
            try
            {
                request = NetworkSerializer.FromJsonLine<IpcRequest>(line);
            }
            catch (Exception)
            {
                request = null;
            }

            if (request is not null && _holdHandlers.TryGetValue(request.Command, out var begin))
            {
                await HoldUntilDisconnectedAsync(request.Command, begin, server, reader, ct);
                return;
            }

            await RespondAsync(server, await DispatchAsync(request), ct);
        }
        catch (Exception)
        {
            // one misbehaving IPC client must not take down the accept loop
        }
    }

    private static async Task HoldUntilDisconnectedAsync(
        IpcCommandType command, Func<IDisposable> begin, NamedPipeServerStream server, StreamReader reader, CancellationToken ct)
    {
        try
        {
            using var hold = begin();
            try
            {
                await RespondAsync(server, new IpcResponse(true), ct);
                await reader.ReadLineAsync(ct);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException)
            {
                // Client weg oder Agent beendet sich: genau das Ende, auf das hier gewartet wird.
            }
        }
        catch (Exception ex)
        {
            CrashLogger.Log(Process.GetCurrentProcess().ProcessName, $"IpcServer {command}", ex);
        }
    }

    private static async Task RespondAsync(NamedPipeServerStream server, IpcResponse response, CancellationToken ct)
    {
        var responseBytes = NetworkSerializer.Encoding.GetBytes(NetworkSerializer.ToJsonLine(response));
        await server.WriteAsync(responseBytes, ct);
        await server.FlushAsync(ct);
    }

    private async Task<IpcResponse> DispatchAsync(IpcRequest? request)
    {
        if (request is null)
        {
            return new IpcResponse(false, "Ungültige Anfrage.");
        }

        if (!_handlers.TryGetValue(request.Command, out var handler))
        {
            return new IpcResponse(false, $"Kein Handler für {request.Command}.");
        }

        try
        {
            return await handler(request);
        }
        catch (Exception ex)
        {
            CrashLogger.Log(Process.GetCurrentProcess().ProcessName, $"IpcServer {request.Command}", ex);
            return new IpcResponse(false, $"Der HälpMi-Hintergrunddienst konnte die Anfrage nicht ausführen ({ex.Message}). {IpcClient.RestartHint}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        if (_acceptLoop is not null)
        {
            try { await _acceptLoop; } catch { /* already handled inside the loop */ }
        }
        _cts?.Dispose();
    }
}
