using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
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
    /// Ob am anderen Ende der Pipe der Dienst als SYSTEM läuft. Der Agent prüft das vor jeder Nachricht: Sonst könnte ein Prozess
    /// eines normalen Nutzers den Pipe-Namen belegen, bevor der Dienst läuft, und Pakete und Meldungen abfangen.
    /// </summary>
    public static bool ServerRunsAsSystem(NamedPipeClientStream client)
    {
        if (!GetNamedPipeServerProcessId(client.SafePipeHandle, out var id))
        {
            return false;
        }

        using var process = OpenProcess(ProcessQueryLimitedInformation, false, id);
        if (process.IsInvalid || !OpenProcessToken(process, TokenQuery, out var token))
        {
            return false;
        }

        using (token)
        {
            using var identity = new WindowsIdentity(token.DangerousGetHandle());
            return identity.User?.IsWellKnown(WellKnownSidType.LocalSystemSid) == true;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
}
