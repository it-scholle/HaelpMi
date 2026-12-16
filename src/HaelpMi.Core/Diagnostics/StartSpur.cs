using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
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
    /// Die geöffnete Datei muss genau die erwartete sein (kein Symlink oder Junction auf ein anderes Ziel), darf nur einen
    /// Verzeichniseintrag haben (kein Hardlink auf eine fremde Datei) und gehört dem aktuellen Benutzer, den Administratoren oder SYSTEM.
    /// </summary>
    internal static bool IstEigeneEinzelDatei(FileStream datei, string erwarteterPfad)
    {
        var handle = datei.SafeFileHandle;
        if (!GetFileInformationByHandle(handle, out var info) || info.NumberOfLinks != 1)
        {
            return false;
        }

        if ((info.FileAttributes & (uint)FileAttributes.ReparsePoint) != 0)
        {
            return false;
        }

        var endpfad = new StringBuilder(1024);
        if (GetFinalPathNameByHandle(handle, endpfad, (uint)endpfad.Capacity, 0) == 0)
        {
            return false;
        }

        var tatsaechlich = endpfad.ToString();
        tatsaechlich = tatsaechlich.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + tatsaechlich[8..] :
            tatsaechlich.StartsWith(@"\\?\", StringComparison.Ordinal) ? tatsaechlich[4..] : tatsaechlich;
        if (!string.Equals(Path.GetFullPath(tatsaechlich), Path.GetFullPath(erwarteterPfad), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        using var identitaet = WindowsIdentity.GetCurrent();
        var besitzer = datei.GetAccessControl().GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        return besitzer is not null
            && (besitzer.Equals(identitaet.User)
                || besitzer.IsWellKnown(WellKnownSidType.LocalSystemSid)
                || besitzer.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid));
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
