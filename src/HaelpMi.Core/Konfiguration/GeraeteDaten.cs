using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>Änderungen an Gerätestatus und Geräteverzeichnis einer <see cref="SharedConfig"/>, jeweils an der übergebenen Kopie.</summary>
public static class GeraeteDaten
{
    public static SharedConfig SetzeOverride(SharedConfig konfiguration, Guid geraeteId, LicenseOverride wert, DateTimeOffset zeitpunkt)
    {
        var status = Status(konfiguration, geraeteId);
        status.LicenseOverride = wert;
        status.LicenseOverrideSetAtUtc = zeitpunkt;
        return konfiguration;
    }

    public static SharedConfig SetzeDeinstalliert(SharedConfig konfiguration, Guid geraeteId, bool deinstalliert, DateTimeOffset zeitpunkt)
    {
        var status = Status(konfiguration, geraeteId);
        status.Removed = deinstalliert;
        status.RemovedSetAtUtc = zeitpunkt;
        return konfiguration;
    }

    /// <summary>„Endgültig löschen“: Das Gerät verschwindet auf allen PCs und kommt nicht wieder.</summary>
    public static SharedConfig Loesche(SharedConfig konfiguration, Guid geraeteId, DateTimeOffset zeitpunkt)
    {
        Status(konfiguration, geraeteId).DeletedAtUtc = zeitpunkt;
        konfiguration.DeviceDirectory.Remove(geraeteId);
        return konfiguration;
    }

    /// <summary>Ein Admin bestätigt den Schlüssel eines Geräts. Ein anderer Schlüssel für dieselbe Geräte-ID ersetzt den bisherigen.</summary>
    internal static SharedConfig Bestaetige(SharedConfig konfiguration, Guid geraeteId, Fingerabdruck fingerabdruck)
    {
        konfiguration.DeviceDirectory[geraeteId] = fingerabdruck.ToString();
        return konfiguration;
    }

    /// <summary>Ob ein Admin den Schlüssel dieses Geräts bestätigt hat.</summary>
    public static bool IstBestaetigt(SharedConfig konfiguration, Guid geraeteId) => konfiguration.DeviceDirectory.ContainsKey(geraeteId);

    private static DeviceStatus Status(SharedConfig konfiguration, Guid geraeteId)
    {
        if (!konfiguration.DeviceStatus.TryGetValue(geraeteId, out var status))
        {
            status = new DeviceStatus();
            konfiguration.DeviceStatus[geraeteId] = status;
        }

        return status;
    }
}
