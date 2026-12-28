using HaelpMi.Core.Diagnostics;

namespace HaelpMi.UI.Helpers;

/// <summary>
/// Frischt die Versionen der Geräte auf: Es gibt keinen Heartbeat, neue Versionen kommen nur, wenn die Geräte aktiv gefragt werden.
/// Darum zuerst die Suche anstoßen, kurz auf Antworten warten und erst dann den Stand neu holen.
/// </summary>
public sealed class UpdatesAnsichtAktualisierung(Func<Task<bool>> sucheErneut, Func<Task<bool>> standLaden, Func<TimeSpan, Task> warten, TimeSpan wartezeit)
{
    /// <returns>Ergebnis von <paramref name="standLaden"/>; eine fehlgeschlagene Suche verhindert das Laden nicht.</returns>
    public async Task<bool> AktualisierenAsync()
    {
        try
        {
            await sucheErneut();
            await warten(wartezeit);
        }
        catch (Exception ex)
        {
            BetriebsLog.Warnung("Update", "Die Suche nach den Geräten für die Versionsliste ist fehlgeschlagen; es wird der bekannte Stand gezeigt.", ex);
        }

        return await standLaden();
    }
}
