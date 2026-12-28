using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.UpdateService;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>Was der <see cref="UpdateCoordinator"/> vom Update-Dienst braucht; trennt ihn von der Named Pipe für Tests.</summary>
public interface IUpdateServiceLink
{
    Task<ServiceStatus?> GetStatusAsync(CancellationToken ct);

    Task<ServiceReply> InstallAsync(
        ReadOnlyMemory<byte> manifest, ReadOnlyMemory<byte> approval, Stream package,
        Func<byte[], CancellationToken, Task<byte[]>> requestFreshness, Func<Task<bool>> alarmBlocked, CancellationToken ct);

    /// <returns><c>true</c>, wenn der Dienst die Liste angenommen hat (neu oder schon bekannt).</returns>
    Task<bool> SubmitTrustListAsync(ReadOnlyMemory<byte> list, CancellationToken ct);
}

public sealed class UpdateServiceLink(UpdateServiceClient client) : IUpdateServiceLink
{
    public async Task<ServiceStatus?> GetStatusAsync(CancellationToken ct)
    {
        try
        {
            return await client.GetStatusAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is IOException or TimeoutException or OperationCanceledException)
        {
            BetriebsLog.Warnung("Update", "Der Update-Dienst ist nicht erreichbar.", ex);
            return null;
        }
    }

    public Task<ServiceReply> InstallAsync(
        ReadOnlyMemory<byte> manifest, ReadOnlyMemory<byte> approval, Stream package,
        Func<byte[], CancellationToken, Task<byte[]>> requestFreshness, Func<Task<bool>> alarmBlocked, CancellationToken ct) =>
        client.InstallAsync(manifest, approval, package, requestFreshness, alarmBlocked, ct);

    public async Task<bool> SubmitTrustListAsync(ReadOnlyMemory<byte> list, CancellationToken ct)
    {
        try
        {
            return (await client.SubmitTrustListAsync(list, ct)).Ok;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is IOException or TimeoutException or OperationCanceledException)
        {
            return false;
        }
    }
}
