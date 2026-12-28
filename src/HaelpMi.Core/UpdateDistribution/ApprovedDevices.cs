using HaelpMi.Core.Konfiguration;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>
/// Die bestätigten PCs laut signierter Konfiguration: dieser PC und jeder PC im Geräteverzeichnis, der nicht gesperrt, als
/// deinstalliert markiert oder gelöscht ist. Ohne gültige signierte Konfiguration, oder wenn deren Unterzeichner inzwischen
/// gesperrt ist, gilt nur dieser PC; so zählt keine Welle PCs, die kein Admin zugelassen hat.
/// </summary>
public sealed class ApprovedDevices(Guid self, Func<AngenommeneKonfiguration?> configuration) : IConfirmedDevices
{
    public bool IsConfirmed(Guid deviceId) => deviceId == self || Approved().Contains(deviceId);

    public int Count => Approved().Count(id => id != self) + 1;

    private HashSet<Guid> Approved()
    {
        if (configuration() is not { UnterzeichnerGesperrt: false } accepted)
        {
            return [];
        }

        var config = accepted.Konfiguration;
        return [.. config.DeviceDirectory.Keys.Where(id =>
            !config.DeviceStatus.TryGetValue(id, out var status) || (!status.Blocked && !status.Removed && status.DeletedAtUtc is null))];
    }
}
