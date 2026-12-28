using System.Diagnostics;
using System.IO.Pipes;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Networking.Protocol;

namespace HaelpMi.Core.Ipc;

/// <summary>
/// Used by HaelpMi.Config to ask the running HaelpMi.Agent to do something (see
/// <see cref="IpcServer"/>). Verbindet sich sitzungsgebunden (siehe
/// <see cref="IpcPipeNaming"/>) - Config läuft immer in derselben Sitzung wie der Agent,
/// den es erreichen soll, die eigene <see cref="Process.SessionId"/> reicht daher aus.
/// </summary>
public sealed class IpcClient
{
    internal const string RestartHint =
        "Bitte die HälpMi-Einstellungen schließen und neu öffnen; läuft der Hintergrunddienst nicht, wird er dabei gestartet. " +
        "Hilft das nicht, Windows neu anmelden.";

    private readonly string? _pipeName;

    /// <param name="pipeName">Nur für Tests; sonst die Pipe des Agents in dieser Windows-Sitzung.</param>
    public IpcClient(string? pipeName = null) => _pipeName = pipeName;

    public Task<IpcResponse> SendAsync(IpcCommandType command, TimeSpan? timeout = null, CancellationToken ct = default) =>
        SendAsync(new IpcRequest(command), timeout, ct);

    public async Task<IpcResponse> SendAsync(IpcRequest request, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(5);
        try
        {
            var pipeName = _pipeName ?? IpcPipeNaming.BuildSessionScopedPipeName(Process.GetCurrentProcess().SessionId);
            using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(effectiveTimeout);

            // ConfigureAwait(false) ist hier PFLICHT, nicht Stil: HaelpMi.Config ruft dies
            // aus OnStartup heraus per .GetAwaiter().GetResult() synchron blockierend auf
            // (EnsureAgentIsRunningAsync). Ohne ConfigureAwait(false) versucht jede
            // Fortsetzung hier, auf den WPF-UI-Thread zurückzukehren - der aber gerade genau
            // auf diese Fortsetzung wartet. Kompletter, stiller Deadlock (kein Absturz, kein
            // Log-Eintrag, kein Fenster) - entdeckt 04.08.2026 beim "Dashboard startet nicht"-
            // Vorfall, siehe HaelpMi.Config/App.xaml.cs.
            await client.ConnectAsync((int)effectiveTimeout.TotalMilliseconds, timeoutCts.Token).ConfigureAwait(false);

            var requestBytes = NetworkSerializer.Encoding.GetBytes(NetworkSerializer.ToJsonLine(request));
            await client.WriteAsync(requestBytes, timeoutCts.Token).ConfigureAwait(false);
            await client.FlushAsync(timeoutCts.Token).ConfigureAwait(false);

            using var reader = new StreamReader(client, NetworkSerializer.Encoding, leaveOpen: true);
            var line = await reader.ReadLineAsync(timeoutCts.Token).ConfigureAwait(false);
            if (line is null)
            {
                return new IpcResponse(false, $"Der HälpMi-Hintergrunddienst antwortet nicht. {RestartHint}");
            }

            return NetworkSerializer.FromJsonLine<IpcResponse>(line) ?? new IpcResponse(false, $"Ungültige Antwort vom HälpMi-Hintergrunddienst. {RestartHint}");
        }
        catch (Exception ex)
        {
            return new IpcResponse(false, $"Der HälpMi-Hintergrunddienst ist nicht erreichbar ({ex.Message}). {RestartHint}");
        }
    }

    /// <summary>
    /// Für Befehle, die der Agent per <see cref="IpcServer.OnHold"/> bedient: Die Wirkung hält an, bis das Ergebnis
    /// freigegeben wird oder dieser Prozess endet.
    /// </summary>
    /// <returns>null, wenn der Agent nicht erreichbar ist oder den Befehl ablehnt; der Grund steht dann im Betriebs-Log.</returns>
    public async Task<IDisposable?> HoldAsync(IpcCommandType command, TimeSpan timeout)
    {
        NamedPipeClientStream? client = null;
        try
        {
            var pipeName = _pipeName ?? IpcPipeNaming.BuildSessionScopedPipeName(Process.GetCurrentProcess().SessionId);
            client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            using var timeoutCts = new CancellationTokenSource(timeout);
            await client.ConnectAsync(timeoutCts.Token).ConfigureAwait(false);
            await client.WriteAsync(NetworkSerializer.Encoding.GetBytes(NetworkSerializer.ToJsonLine(new IpcRequest(command))), timeoutCts.Token).ConfigureAwait(false);

            using var reader = new StreamReader(client, NetworkSerializer.Encoding, leaveOpen: true);
            var line = await reader.ReadLineAsync(timeoutCts.Token).ConfigureAwait(false);
            if (line is not null && NetworkSerializer.FromJsonLine<IpcResponse>(line) is { Success: true })
            {
                return client;
            }

            client.Dispose();
            BetriebsLog.Warnung("Ipc", $"Agent hat {command} nicht angenommen.");
            return null;
        }
        catch (Exception ex)
        {
            client?.Dispose();
            BetriebsLog.Warnung("Ipc", $"{command}: Agent nicht erreichbar.", ex);
            return null;
        }
    }
}
