using System.Text;

namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Dienst-Log im geschützten Ordner des Dienstes (nie unter <c>%ProgramData%\HaelpMi</c>). Schreibt nur Meldungen ohne
/// Schlüsselmaterial, Pakete und Nutzerinhalte. Bei Überschreiten der Größe wird die Datei einmal zur Seite gelegt.
/// </summary>
public sealed class ServiceLog(string path, long maxBytes = 5 * 1024 * 1024, TimeProvider? clock = null)
{
    private readonly object _lock = new();
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public void Info(string module, string message) => Write("INFO", module, message, null);

    public void Warning(string module, string message, Exception? exception = null) => Write("WARNUNG", module, message, exception);

    public void Error(string module, string message, Exception? exception = null) => Write("FEHLER", module, message, exception);

    private void Write(string level, string module, string message, Exception? exception)
    {
        try
        {
            lock (_lock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length > maxBytes)
                {
                    File.Move(path, path + ".1", overwrite: true);
                }

                var line = $"{_clock.GetLocalNow():O}\t{level}\t{module}\t{message}";
                if (exception is not null)
                {
                    line += $"\t{exception.GetType().Name} 0x{exception.HResult:X8}";
                }

                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ein Dienst, der wegen eines vollen Datenträgers keine Updates mehr prüft, wäre schlimmer als ein fehlender Logeintrag.
        }
    }
}
