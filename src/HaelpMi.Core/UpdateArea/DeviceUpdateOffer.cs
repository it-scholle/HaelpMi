using HaelpMi.Core.Updates;

namespace HaelpMi.Core.UpdateArea;

/// <summary>
/// Wann die Knöpfe „Aktualisieren“ (am eigenen PC) und „Alle aktualisieren“ im Reiter Geräte/Lizenz stehen: nur, wenn ein eingelesenes
/// Update vorliegt, das neuer ist als die Version des Geräts, und der Schritt der Freigabe es zulässt. Ist ein Gerät aktuell,
/// entfällt sein Knopf; sind alle aktuell, entfällt auch der obere.
/// </summary>
public static class DeviceUpdateOffer
{
    /// <summary>Das Gerät läuft auf einer älteren Version als <paramref name="newest"/>; unbekannte Version zählt nicht als veraltet.</summary>
    public static bool IsOutdated(string? deviceVersion, string? newest) =>
        !string.IsNullOrWhiteSpace(newest) && !string.IsNullOrWhiteSpace(deviceVersion)
        && Programmversion.TryParse(deviceVersion, out var device) && Programmversion.TryParse(newest, out var latest)
        && device.CompareTo(latest) < 0;

    /// <summary>
    /// Knopf am Gerät. Heute nur am eigenen PC im Schritt „dieser PC“: Eine Freigabe nur für ein fremdes Gerät kennt der
    /// Update-Weg nicht (die Prüfung der Freigabe lehnt fremde Geltungsbereiche ab).
    /// </summary>
    public static bool ShowDeviceButton(UpdateAreaSnapshot? s, Guid deviceId)
    {
        if (s is not { CanAdminister: true, Task: UpdateTask.UpdateThisPc, OwnUpdateRunning: false, OwnUpdateWaiting: false })
        {
            return false;
        }

        var row = s.Rows.FirstOrDefault(r => r.DeviceId == deviceId);
        return row is { IsThisPc: true } && IsOutdated(row.Version, s.NewestImported);
    }

    /// <summary>
    /// „Alle aktualisieren“ in den Schritten „dieser PC“ und „für alle freigeben“, solange ein verifiziertes Gerät veraltet ist
    /// oder seine Version unbekannt ist (dann ist nicht belegt, dass es aktuell ist).
    /// </summary>
    public static bool ShowAllButton(UpdateAreaSnapshot? s) =>
        s is { CanAdminister: true, Task: UpdateTask.UpdateThisPc or UpdateTask.ApproveAll }
        && s.Rows.Any(r => r.State != PcState.NotConfirmed && (string.IsNullOrWhiteSpace(r.Version) || IsOutdated(r.Version, s.NewestImported)));
}
