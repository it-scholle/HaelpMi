namespace HaelpMi.Core.Licensing;

/// <summary>Hinweis für ein Gerät, das gerade keinen Alarm senden darf.</summary>
public sealed record SendBlockNotice(string Title, string Message)
{
    /// <returns>null, wenn das Gerät senden darf; sonst der Hinweis, der statt des Alarms erscheint.</returns>
    public static SendBlockNotice? For(bool deviceRemoved, LicenseBlockReason reason, bool deviceBlocked = false)
    {
        if (deviceRemoved)
        {
            return new SendBlockNotice(
                "Gerät entfernt",
                "Dieses Gerät wurde von einem Admin im Dashboard gelöscht und kann keine Alarme mehr senden. " +
                "HälpMi kann deinstalliert werden - siehe den separaten Hinweis dazu.");
        }

        if (deviceBlocked)
        {
            return new SendBlockNotice(
                "PC gesperrt",
                "Dieser PC wurde von einem PC mit Admin-Rechten gesperrt und sendet und empfängt keine Alarme. " +
                "Bitte wenden Sie sich an die Person, die HälpMi bei Ihnen verwaltet; sie kann den PC wieder verifizieren.");
        }

        return reason == LicenseBlockReason.None
            ? null
            : new SendBlockNotice(LicenseBlockTexts.Title(reason), LicenseBlockTexts.Message(reason));
    }
}
