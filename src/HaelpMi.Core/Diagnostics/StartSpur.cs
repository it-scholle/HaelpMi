using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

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
            if (new DirectoryInfo(ordner).Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return;
            }

            // Erst öffnen, dann am geöffneten Handle prüfen: Eine Prüfung vor dem Öffnen ließe sich dazwischen austauschen.
            using var datei = new FileStream(pfad, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            if (!IstEigeneEinzelDatei(datei, pfad) || datei.Length > MaxBytes)
            {
                return;
            }

            var bytes = Encoding.UTF8.GetBytes(zeile + Environment.NewLine);
            datei.Write(bytes, 0, bytes.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Debug.WriteLine($"StartSpur: {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// Die geöffnete Datei darf nur einen Verzeichniseintrag haben (kein Hardlink auf eine fremde Datei) und muss unter dem erwarteten
    /// Namen liegen (kein Symlink auf ein anderes Ziel). Ein Besitzer-Vergleich entfällt bewusst: Der Ordner ist für alle Benutzer des
    /// PCs gemeinsam, ein zweiter Benutzer würde sonst nie mehr schreiben; Hardlink und Symlink sind damit schon ausgeschlossen.
    /// Der Ordner wird nicht verglichen, weil Kurznamen (8.3), Junctions und subst ihn legitim anders schreiben.
    /// </summary>
    internal static bool IstEigeneEinzelDatei(FileStream datei, string erwarteterPfad)
    {
        var handle = datei.SafeFileHandle;
        if (!GetFileInformationByHandle(handle, out var info) || info.NumberOfLinks != 1
            || (info.FileAttributes & (uint)FileAttributes.ReparsePoint) != 0)
        {
            return false;
        }

        var endpfad = new StringBuilder(2048);
        var laenge = GetFinalPathNameByHandle(handle, endpfad, (uint)endpfad.Capacity, 0);
        if (laenge == 0 || laenge >= endpfad.Capacity)
        {
            return false;
        }

        return string.Equals(Path.GetFileName(endpfad.ToString()), Path.GetFileName(erwarteterPfad), StringComparison.OrdinalIgnoreCase);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out ByHandleFileInformation info);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder pfad, uint laenge, uint flags);
}
