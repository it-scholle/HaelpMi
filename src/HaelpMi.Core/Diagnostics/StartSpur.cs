using System.Diagnostics;
using System.Text;

namespace HaelpMi.Core.Diagnostics;

/// <summary>
/// Einfache Textdatei, in die ein Prozess als allerersten Schritt schreibt, dass er läuft, noch vor Einzelinstanz-Sperre und
/// Betriebs-Log. Damit ist auch ein Prozess sichtbar, der vor dem Betriebs-Log endet. Fehler beim Schreiben bleiben stumm
/// (nur Debug-Ausgabe), weil die Spur nie einen Start verhindern darf.
/// </summary>
public static class StartSpur
{
    public const string DateiName = "agent-start.log";

    /// <summary>Ab dieser Größe wird nichts mehr angehängt (Notbremse, die Spur ist reine Diagnose).</summary>
    public const long MaxBytes = 1_000_000;

    public static string Zeile(string ereignis, string? zusatz = null)
    {
        using var prozess = Process.GetCurrentProcess();
        return $"{DateTimeOffset.Now:yyyy-MM-dd'T'HH:mm:ss.fffzzz}\tpid={Environment.ProcessId}\tsitzung={prozess.SessionId}\t{ereignis}{(zusatz is null ? "" : "\t" + zusatz)}";
    }

    public static void Schreibe(string ordner, string zeile)
    {
        try
        {
            Directory.CreateDirectory(ordner);
            var pfad = Path.Combine(ordner, DateiName);
            var info = new FileInfo(pfad);
            if (info.Exists && (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.Length > MaxBytes))
            {
                return;
            }

            if (new DirectoryInfo(ordner).Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return;
            }

            using var datei = new FileStream(pfad, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            var bytes = Encoding.UTF8.GetBytes(zeile + Environment.NewLine);
            datei.Write(bytes, 0, bytes.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"StartSpur: {ex.GetType().Name}");
        }
    }
}
