using HaelpMi.Core.Updates;

namespace HaelpMi.Core.UpdateArea;

/// <summary>
/// Wann die Knöpfe „Aktualisieren“ (je Gerät) und „Alle aktualisieren“ im Reiter Geräte/Lizenz stehen: nur, wenn für das Gerät
/// ein eingelesenes Update vorliegt, das neuer ist als seine Version. Ist ein Gerät aktuell, entfällt sein Knopf; sind alle aktuell,
/// entfällt auch der obere.
/// </summary>
public static class DeviceUpdateOffer
{
    /// <summary>Das Gerät läuft auf einer älteren Version als <paramref name="newest"/>; unbekannte Version zählt nicht als veraltet.</summary>
    public static bool IsOutdated(string? deviceVersion, string? newest) =>
        !string.IsNullOrWhiteSpace(newest) && !string.IsNullOrWhiteSpace(deviceVersion)
        && Programmversion.TryParse(deviceVersion, out var device) && Programmversion.TryParse(newest, out var latest)
        && device.CompareTo(latest) < 0;

    /// <summary>Knopf am Gerät: Admin-PC mit Schlüssel, Update liegt vor, Gerät ist veraltet und verifiziert, und die Rollout-Regel (erst der eigene PC) und der Schritt der Freigabe es zulassen.</summary>
    public static bool ShowDeviceButton(UpdateAreaSnapshot? s, Guid deviceId)
    {
        // Nur in den Schritten „dieser PC“ und „für alle freigeben“: Bei laufender, angehaltener oder neu zu signierender Freigabe würde ein Einzelangebot sie ersetzen.
        if (s is not { CanAdminister: true } || s.Task is not (UpdateTask.UpdateThisPc or UpdateTask.ApproveAll))
        {
            return false;
        }

        var row = s.Rows.FirstOrDefault(r => r.DeviceId == deviceId);
        if (row is null || row.State == PcState.NotConfirmed || !IsOutdated(row.Version, s.NewestImported))
        {
            return false;
        }

        // Erst der eigene PC (Rollout-Regel); danach darf jedes veraltete Gerät.
        return s.Task == UpdateTask.ApproveAll || row.IsThisPc;
    }

    /// <summary>Knopf oben: mindestens ein Gerät bekäme einen Knopf.</summary>
    public static bool ShowAllButton(UpdateAreaSnapshot? s) =>
        s is { CanAdminister: true } && s.Rows.Any(r => ShowDeviceButton(s, r.DeviceId));
}
