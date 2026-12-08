using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>
/// Benutzersitzungen und Programmstart in einer Sitzung. SYSTEM startet Prozesse mit den Rechten des angemeldeten Nutzers auf
/// dessen Desktop (AP 0, S1–S4), auch in einer getrennten Sitzung („Benutzer wechseln“). Beim eingebauten Administratorkonto
/// läuft der Agent dabei erhöht, wie bei der Autostart-Aufgabe.
/// </summary>
public static class UserSessions
{
    private const int ErrorNoToken = 1008;
    private const uint CreateUnicodeEnvironment = 0x400;
    private const uint CreateNoWindow = 0x08000000;
    private const int WtsUserName = 5;

    /// <summary>Sitzungen, in denen ein Nutzer angemeldet ist, auch getrennte. Sitzung 0 (Dienste) nie.</summary>
    public static IReadOnlyList<int> WithUser()
    {
        if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out var info, out var count))
        {
            throw new Win32Exception();
        }

        try
        {
            var size = Marshal.SizeOf<WtsSessionInfo>();
            var result = new List<int>();
            for (var i = 0; i < count; i++)
            {
                var session = Marshal.PtrToStructure<WtsSessionInfo>(info + (i * size));
                if (session.SessionId != 0 && UserName(session.SessionId).Length > 0)
                {
                    result.Add(session.SessionId);
                }
            }

            return result;
        }
        finally
        {
            WTSFreeMemory(info);
        }
    }

    /// <summary>Sitzungen mit einem laufenden Programm aus <paramref name="programFolder"/>.</summary>
    public static IReadOnlyList<int> WithRunningProgram(string processName, string programFolder) =>
        [.. Process.GetProcessesByName(processName)
            .Where(p => p.SessionId != 0 && IsFromFolder(p, programFolder))
            .Select(p => p.SessionId)
            .Distinct()
            .Order()];

    /// <summary>Startet <paramref name="exe"/> in der Sitzung. Die Umgebungsvariablen kommen zum Block des Nutzers hinzu.</summary>
    /// <returns><c>null</c>, wenn in der Sitzung niemand mehr angemeldet ist.</returns>
    public static int? Start(int sessionId, string exe, string workingDirectory, IReadOnlyDictionary<string, string>? extraEnvironment)
    {
        if (!WTSQueryUserToken(sessionId, out var token))
        {
            var error = Marshal.GetLastWin32Error();
            return error == ErrorNoToken ? null : throw new Win32Exception(error);
        }

        var environment = IntPtr.Zero;
        var customEnvironment = IntPtr.Zero;
        try
        {
            if (!CreateEnvironmentBlock(out environment, token, false))
            {
                throw new Win32Exception();
            }

            customEnvironment = extraEnvironment is { Count: > 0 } ? BuildEnvironment(environment, extraEnvironment) : environment;
            var startup = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>(), lpDesktop = @"winsta0\default" };
            var command = new StringBuilder($"\"{exe}\"");
            if (!CreateProcessAsUser(token, exe, command, IntPtr.Zero, IntPtr.Zero, false, CreateUnicodeEnvironment | CreateNoWindow, customEnvironment, workingDirectory, ref startup, out var process))
            {
                throw new Win32Exception();
            }

            CloseHandle(process.hProcess);
            CloseHandle(process.hThread);
            return process.dwProcessId;
        }
        finally
        {
            if (customEnvironment != IntPtr.Zero && customEnvironment != environment)
            {
                Marshal.FreeHGlobal(customEnvironment);
            }

            if (environment != IntPtr.Zero)
            {
                DestroyEnvironmentBlock(environment);
            }

            CloseHandle(token);
        }
    }

    private static string UserName(int sessionId)
    {
        if (!WTSQuerySessionInformation(IntPtr.Zero, sessionId, WtsUserName, out var buffer, out _))
        {
            return "";
        }

        try
        {
            return Marshal.PtrToStringUni(buffer) ?? "";
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }

    private static bool IsFromFolder(Process process, string folder)
    {
        try
        {
            return process.MainModule?.FileName is { } file
                && file.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Baut einen neuen Umgebungsblock (UTF-16, durch Nullzeichen getrennt, doppelt abgeschlossen) mit zusätzlichen Variablen.</summary>
    private static IntPtr BuildEnvironment(IntPtr existing, IReadOnlyDictionary<string, string> extra)
    {
        var entries = new List<string>();
        for (var pointer = existing; ; )
        {
            var entry = Marshal.PtrToStringUni(pointer) ?? "";
            if (entry.Length == 0)
            {
                break;
            }

            entries.Add(entry);
            pointer += (entry.Length + 1) * sizeof(char);
        }

        entries.RemoveAll(e => extra.Keys.Any(k => e.StartsWith(k + "=", StringComparison.OrdinalIgnoreCase)));
        entries.AddRange(extra.Select(kv => $"{kv.Key}={kv.Value}"));
        entries.Sort(StringComparer.OrdinalIgnoreCase);
        var bytes = Encoding.Unicode.GetBytes(string.Join('\0', entries) + "\0\0");
        var block = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, block, bytes.Length);
        return block;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WtsSessionInfo
    {
        public int SessionId;
        public IntPtr WinStationName;
        public int State;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("wtsapi32.dll", SetLastError = true, EntryPoint = "WTSEnumerateSessionsW")]
    private static extern bool WTSEnumerateSessions(IntPtr server, int reserved, int version, out IntPtr info, out int count);

    [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "WTSQuerySessionInformationW")]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQueryUserToken(int sessionId, out IntPtr token);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, bool inherit);

    [DllImport("userenv.dll")]
    private static extern bool DestroyEnvironmentBlock(IntPtr environment);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateProcessAsUserW")]
    private static extern bool CreateProcessAsUser(
        IntPtr token, string? application, StringBuilder command, IntPtr processAttributes, IntPtr threadAttributes, bool inherit,
        uint flags, IntPtr environment, string? directory, ref StartupInfo startup, out ProcessInformation process);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
