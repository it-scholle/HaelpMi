using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Storage;

namespace HaelpMi.Core.Konfiguration;

/// <summary>
/// Überträgt den signierten Gerätestatus einer Konfiguration in die lokale Geräteliste. Nur dieser Weg ändert auf Geräten
/// mit Kundenwurzel Deaktivierung und „deinstalliert“; Angaben aus unsignierten Boot-Calls zählen dort nicht.
/// </summary>
public static class GeraeteStatusUebernahme
{
    /// <summary>
    /// Die Eintragung ist idempotent und ersetzt nur Älteres: Ein später eintreffender, schon bekannter Status überschreibt
    /// keine neuere lokale Entscheidung, und die Aufhebung von „deinstalliert“ durch eine Neuinstallation bleibt bestehen.
    /// </summary>
    /// <param name="eigeneId">Geräte-ID dieses PCs; sein Status wird nicht in die Liste, sondern in die Rückgaben geschrieben.</param>
    /// <returns><c>true</c>, wenn sich Geräteliste oder Löschliste geändert haben.</returns>
    public static bool Anwenden(
        IReadOnlyDictionary<Guid, DeviceStatus> status,
        List<DeviceEntry> geraete,
        List<RemovedDeviceEntry> geloescht,
        Guid eigeneId,
        out OwnLicenseOverrideInfo? eigenerOverride,
        out OwnDeviceRemovedInfo? eigenesRemoved)
    {
        var geaendert = false;
        eigenerOverride = null;
        eigenesRemoved = null;

        foreach (var (id, eintrag) in status)
        {
            if (id == eigeneId)
            {
                eigenerOverride = eintrag.LicenseOverrideSetAtUtc is { } overrideZeit
                    ? new OwnLicenseOverrideInfo { Override = eintrag.LicenseOverride, SetAtUtc = overrideZeit }
                    : null;
                eigenesRemoved = EigenesRemoved(eintrag);
                continue;
            }

            if (eintrag.DeletedAtUtc is { } geloeschtAm)
            {
                if (!RemovedDeviceStore.Contains(geloescht, id))
                {
                    RemovedDeviceStore.Add(geloescht, id, geloeschtAm, geraete.FirstOrDefault(d => d.DeviceId == id)?.IpAddress);
                    geaendert = true;
                }

                geaendert |= geraete.RemoveAll(d => d.DeviceId == id) > 0;
                continue;
            }

            if (geraete.FirstOrDefault(d => d.DeviceId == id) is { } gerat)
            {
                geaendert |= UebernehmeOverride(gerat, eintrag);
                geaendert |= UebernehmeRemoved(gerat, eintrag);
                geaendert |= UebernehmeBlocked(gerat, eintrag);
            }
        }

        return geaendert;
    }

    private static OwnDeviceRemovedInfo? EigenesRemoved(DeviceStatus eintrag) =>
        eintrag.DeletedAtUtc is { } geloescht
            ? new OwnDeviceRemovedInfo { Removed = true, SetAtUtc = geloescht }
            : eintrag.RemovedSetAtUtc is { } zeit ? new OwnDeviceRemovedInfo { Removed = eintrag.Removed, SetAtUtc = zeit } : null;

    private static bool UebernehmeOverride(DeviceEntry gerat, DeviceStatus eintrag)
    {
        if (eintrag.LicenseOverrideSetAtUtc is not { } zeit || !(gerat.LicenseOverrideSetAtUtc is null || zeit > gerat.LicenseOverrideSetAtUtc))
        {
            return false;
        }

        gerat.LicenseOverride = eintrag.LicenseOverride;
        gerat.LicenseOverrideSetAtUtc = zeit;
        return true;
    }

    /// <summary>Die Sperre gilt nach dem Stand der signierten Konfiguration; ein älterer Stand überschreibt keinen neueren.</summary>
    private static bool UebernehmeBlocked(DeviceEntry gerat, DeviceStatus eintrag)
    {
        if (eintrag.BlockedSetAtUtc is not { } zeit || !(gerat.BlockedSetAtUtc is null || zeit > gerat.BlockedSetAtUtc))
        {
            return false;
        }

        gerat.Blocked = eintrag.Blocked;
        gerat.BlockedSetAtUtc = zeit;
        return true;
    }

    private static bool UebernehmeRemoved(DeviceEntry gerat, DeviceStatus eintrag)
    {
        if (eintrag.RemovedSetAtUtc is not { } zeit || !(gerat.RemovedSetAtUtc is null || zeit > gerat.RemovedSetAtUtc))
        {
            return false;
        }

        gerat.Removed = eintrag.Removed;
        gerat.RemovedSetAtUtc = zeit;
        return true;
    }
}
