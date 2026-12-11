using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>Zugriffsrechte der Pipe und Prüfung der Gegenstelle, auf beiden Seiten.</summary>
public static class PipePeer
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenQuery = 0x8;

    /// <summary>
    /// SYSTEM und Administratoren voll, angemeldete Nutzer lesen und schreiben, Zugriff über das Netz ausdrücklich verweigert.
    /// Niemand außer SYSTEM und Administratoren darf weitere Instanzen anlegen (<see cref="PipeAccessRights.CreateNewInstance"/>).
    /// </summary>
    public static PipeSecurity CreateSecurity()
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return security;
    }

    /// <summary>Prozess-ID des Clients, vom Betriebssystem ermittelt.</summary>
    public static int ClientProcessId(NamedPipeServerStream server)
    {
        if (!GetNamedPipeClientProcessId(server.SafePipeHandle, out var id))
        {
            throw new Win32Exception();
        }

        return (int)id;
    }

    /// <summary>
    /// Ob am anderen Ende der Pipe der installierte Update-Dienst läuft. Der Agent prüft das vor jeder Nachricht: Sonst könnte ein
    /// Prozess eines normalen Nutzers den Pipe-Namen belegen, bevor der Dienst läuft, und Pakete und Meldungen abfangen.
    /// Geprüft wird das Programm des Prozesses (Pfad aus der Dienstverwaltung, im Programme-Ordner, nur von Administratoren
    /// beschreibbar), nie das Token: Ein normaler Nutzer darf das Token eines SYSTEM-Prozesses nicht öffnen.
    /// </summary>
    public static bool ServerIsInstalledService(NamedPipeClientStream client, out string reason)
    {
        reason = "";
        if (!GetNamedPipeServerProcessId(client.SafePipeHandle, out var id))
        {
            reason = "Der Prozess der Gegenstelle ist nicht ermittelbar.";
            return false;
        }

        var image = TryImagePathOf(id, out var accessDenied);
        if (image is null && !accessDenied)
        {
            reason = "Das Programm der Gegenstelle ist nicht abfragbar (Prozess beendet oder Fehler).";
            return false;
        }

        var policy = new ServiceImagePolicy(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), CanonicalPath, ServiceImagePolicy.OnlyAdministratorsCanWrite);
        var (trusted, why) = policy.Check(image, ServiceBinaryPath(UpdateServicePaths.ServiceName), id, ServiceProcessId(UpdateServicePaths.ServiceName));
        if (!trusted)
        {
            reason = why;
            return false;
        }

        // Kurzes Zeitfenster zwischen den Abfragen: Pipe-Server und laufender Dienst müssen auch danach noch derselbe Prozess sein.
        if (!GetNamedPipeServerProcessId(client.SafePipeHandle, out var idAfter) || idAfter != id || ServiceProcessId(UpdateServicePaths.ServiceName) != id)
        {
            reason = "Der Prozess der Gegenstelle hat sich während der Prüfung geändert.";
            return false;
        }

        // Zusätzlich, nie als Ersatz: Ist das Token lesbar (Administrator), muss es SYSTEM sein.
        if (TryReadIsSystem(id) == false)
        {
            reason = "Der Prozess der Gegenstelle läuft nicht als SYSTEM.";
            return false;
        }

        return true;
    }

    private static bool? TryReadIsSystem(uint processId)
    {
        using var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process.IsInvalid || !OpenProcessToken(process, TokenQuery, out var token))
        {
            return null;
        }

        using (token)
        {
            try
            {
                using var identity = new WindowsIdentity(token.DangerousGetHandle());
                return identity.User?.IsWellKnown(WellKnownSidType.LocalSystemSid) == true;
            }
            catch (Exception ex) when (ex is ArgumentException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return null;
            }
        }
    }

    /// <summary>Programmdatei eines Prozesses; <c>null</c>, wenn er nicht (mehr) lesbar ist.</summary>
    public static string? ImagePathOf(uint processId) => TryImagePathOf(processId, out _);

    /// <summary>
    /// Wie <see cref="ImagePathOf"/>; <paramref name="accessDenied"/> unterscheidet „Zugriff verweigert“ (der Regelfall bei einem
    /// SYSTEM-Prozess und normalem Nutzer) von allen anderen Fehlern.
    /// </summary>
    public static string? TryImagePathOf(uint processId, out bool accessDenied)
    {
        accessDenied = false;
        using var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process.IsInvalid)
        {
            accessDenied = Marshal.GetLastWin32Error() == ErrorAccessDenied;
            return null;
        }

        var buffer = new StringBuilder(1024);
        var size = buffer.Capacity;
        return QueryFullProcessImageName(process, 0, buffer, ref size) ? buffer.ToString(0, size) : null;
    }

    /// <summary>
    /// Endgültiger Pfad der Datei ohne Verknüpfungen, in langer Schreibweise; <c>null</c>, wenn sie sich nicht öffnen lässt.
    /// Ein Pfad mit Verknüpfung oder Kurzname weicht davon ab und wird vom Aufrufer abgelehnt.
    /// </summary>
    public static string? CanonicalPath(string path)
    {
        try
        {
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new StringBuilder(1024);
            var length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
            if (length == 0 || length >= buffer.Capacity)
            {
                return null;
            }

            var result = buffer.ToString();
            return result.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? null
                : result.StartsWith(@"\\?\", StringComparison.Ordinal) ? result[4..] : result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Prozess-ID des laufenden Dienstes laut Dienstverwaltung; <c>null</c>, wenn er nicht läuft oder nicht lesbar ist.</summary>
    public static uint? ServiceProcessId(string serviceName)
    {
        using var manager = OpenSCManager(null, null, ScManagerConnect);
        if (manager.IsInvalid)
        {
            return null;
        }

        using var service = OpenService(manager, serviceName, ServiceQueryStatus);
        if (service.IsInvalid)
        {
            return null;
        }

        var size = Marshal.SizeOf<ServiceStatusProcess>();
        var memory = Marshal.AllocHGlobal(size);
        try
        {
            if (!QueryServiceStatusEx(service, 0, memory, (uint)size, out _))
            {
                return null;
            }

            var status = Marshal.PtrToStructure<ServiceStatusProcess>(memory);
            return RunningProcessId(status.CurrentState, status.ProcessId);
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    /// <summary>Prozess-ID aus dem Dienststatus, nur wenn der Dienst läuft; sonst könnte eine wiederverwendete ID passen.</summary>
    public static uint? RunningProcessId(uint currentState, uint processId) =>
        currentState == ServiceRunning && processId != 0 ? processId : null;

    /// <summary>Programmdatei des Dienstes laut Dienstverwaltung, ohne Anführungszeichen und Parameter; <c>null</c>, wenn nicht lesbar.</summary>
    public static string? ServiceBinaryPath(string serviceName)
    {
        using var manager = OpenSCManager(null, null, ScManagerConnect);
        if (manager.IsInvalid)
        {
            return null;
        }

        using var service = OpenService(manager, serviceName, ServiceQueryConfig);
        if (service.IsInvalid)
        {
            return null;
        }

        QueryServiceConfig(service, IntPtr.Zero, 0, out var needed);
        if (needed == 0 || needed > 8192)
        {
            return null;
        }

        var memory = Marshal.AllocHGlobal((int)needed);
        try
        {
            if (!QueryServiceConfig(service, memory, needed, out _))
            {
                return null;
            }

            var config = Marshal.PtrToStructure<QueryServiceConfigData>(memory);
            return ExecutableOf(Marshal.PtrToStringUni(config.BinaryPathName));
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }

    /// <summary>Der Dateipfad aus einer Kommandozeile wie <c>"C:\Pfad\x.exe" /parameter</c>.</summary>
    public static string? ExecutableOf(string? commandLine)
    {
        var text = commandLine?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text[0] == '"')
        {
            var end = text.IndexOf('"', 1);
            return end > 1 ? text[1..end] : null;
        }

        var exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe < 0 ? null : text[..(exe + 4)];
    }

    private const uint ServiceRunning = 4;
    private const int ErrorAccessDenied = 5;
    private const uint ScManagerConnect = 0x1;
    private const uint ServiceQueryConfig = 0x1;
    private const uint ServiceQueryStatus = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatusProcess
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
        public uint ProcessId;
        public uint ServiceFlags;
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatusEx(SafeServiceHandle service, int infoLevel, IntPtr buffer, uint size, out uint needed);

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryServiceConfigData
    {
        public uint ServiceType;
        public uint StartType;
        public uint ErrorControl;
        public IntPtr BinaryPathName;
        public IntPtr LoadOrderGroup;
        public uint TagId;
        public IntPtr Dependencies;
        public IntPtr ServiceStartName;
        public IntPtr DisplayName;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeServiceHandle OpenSCManager(string? machine, string? database, uint access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeServiceHandle OpenService(SafeServiceHandle manager, string name, uint access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryServiceConfig(SafeServiceHandle service, IntPtr config, uint size, out uint needed);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);

    private sealed class SafeServiceHandle() : SafeHandleZeroOrMinusOneIsInvalid(true)
    {
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder path, uint size, uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
}
