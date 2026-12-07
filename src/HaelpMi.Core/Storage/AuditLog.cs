namespace HaelpMi.Core.Storage;

/// <summary>
/// Minimal "who triggered/received what, when" trail (NFR-7), deliberately never given
/// the alarm message text itself (NFR-5, Datenminimierung) - only device ids and
/// timestamps. There is no central log server, consistent with "keine zentrale Instanz" -
/// jedes Gerät schreibt nur seinen eigenen Ausschnitt, immer lokal: Append läuft auch auf dem
/// UI-Thread, ein nicht erreichbares Netzlaufwerk würde dort das Alarmfenster blockieren.
/// </summary>
public sealed class AuditLog
{
    private readonly object _writeLock = new();

    public void Append(string entry)
    {
        try
        {
            var dir = AppPaths.RootFolder;
            Directory.CreateDirectory(dir);
            lock (_writeLock)
            {
                File.AppendAllText(Path.Combine(dir, "audit.log"), $"{DateTimeOffset.UtcNow:O}\t{entry}{Environment.NewLine}");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Audit logging is best-effort; a locked/unavailable log file must never
            // block sending or receiving an alarm.
        }
    }
}
