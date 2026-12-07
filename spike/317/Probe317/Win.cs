using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace Probe317;

/// <summary>Win32-Aufrufe für Sitzungen, Tokens und RedirectionGuard.</summary>
internal static class Win
{
    public sealed record Sitzung(int Id, string Zustand, string Nutzer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WTS_SESSION_INFO { public int SessionId; public IntPtr WinStationName; public int State; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb; public string? lpReserved; public string? lpDesktop; public string? lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

    [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "WTSEnumerateSessionsW")]
    private static extern bool WTSEnumerateSessions(IntPtr server, int reserved, int version, out IntPtr info, out int count);
    [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "WTSQuerySessionInformationW")]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);
    [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr p);
    [DllImport("wtsapi32.dll", SetLastError = true)] private static extern bool WTSQueryUserToken(int sessionId, out IntPtr token);
    [DllImport("wtsapi32.dll", SetLastError = true)] private static extern bool WTSLogoffSession(IntPtr server, int sessionId, bool wait);
    [DllImport("userenv.dll", SetLastError = true)] private static extern bool CreateEnvironmentBlock(out IntPtr env, IntPtr token, bool inherit);
    [DllImport("userenv.dll")] private static extern bool DestroyEnvironmentBlock(IntPtr env);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateProcessAsUserW")]
    private static extern bool CreateProcessAsUser(IntPtr token, string? app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string? dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetProcessMitigationPolicy(int policy, ref uint value, nint size);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessMitigationPolicy(IntPtr process, int policy, out uint value, nint size);
    [DllImport("user32.dll")] private static extern IntPtr GetProcessWindowStation();
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "GetUserObjectInformationW")]
    private static extern bool GetUserObjectInformation(IntPtr h, int index, StringBuilder buffer, int bytes, out int needed);

    private static readonly string[] Zustaende = ["Active", "Connected", "ConnectQuery", "Shadow", "Disconnected", "Idle", "Listen", "Reset", "Down", "Init"];
    private const int ProcessRedirectionTrustPolicy = 16;

    public static List<Sitzung> Sitzungen()
    {
        if (!WTSEnumerateSessions(0, 0, 1, out var p, out var n)) throw new Win32Exception();
        try
        {
            var liste = new List<Sitzung>();
            var groesse = Marshal.SizeOf<WTS_SESSION_INFO>();
            for (var i = 0; i < n; i++)
            {
                var s = Marshal.PtrToStructure<WTS_SESSION_INFO>(p + i * groesse);
                liste.Add(new(s.SessionId, Zustaende[s.State], SitzungsNutzer(s.SessionId)));
            }
            return liste;
        }
        finally { WTSFreeMemory(p); }
    }

    /// <summary>Domäne\Name des in der Sitzung angemeldeten Nutzers, leer ohne Anmeldung.</summary>
    public static string SitzungsNutzer(int id)
    {
        var name = Info(id, 5);
        return name.Length == 0 ? "" : Info(id, 7) + "\\" + name;

        static string Info(int id, int klasse)
        {
            if (!WTSQuerySessionInformation(0, id, klasse, out var p, out _)) return "";
            try { return Marshal.PtrToStringUni(p) ?? ""; } finally { WTSFreeMemory(p); }
        }
    }

    public static void Abmelden(int id) => WTSLogoffSession(0, id, true);

    /// <summary>Startet ein Programm mit den Rechten des Nutzers der Sitzung. Braucht SYSTEM.</summary>
    public static int StarteInSitzung(int sitzung, string exe, string argumente)
    {
        if (!WTSQueryUserToken(sitzung, out var token)) throw new Win32Exception();
        var env = IntPtr.Zero;
        try
        {
            if (!CreateEnvironmentBlock(out env, token, false)) throw new Win32Exception();
            var si = new STARTUPINFO { lpDesktop = @"winsta0\default" };
            si.cb = Marshal.SizeOf<STARTUPINFO>();
            const uint UnicodeEnvironment = 0x400, NewConsole = 0x10;
            if (!CreateProcessAsUser(token, exe, new StringBuilder($"\"{exe}\" {argumente}"), 0, 0, false, UnicodeEnvironment | NewConsole, env, Path.GetDirectoryName(exe), ref si, out var pi)) throw new Win32Exception();
            CloseHandle(pi.hProcess);
            CloseHandle(pi.hThread);
            return pi.dwProcessId;
        }
        finally
        {
            if (env != 0) DestroyEnvironmentBlock(env);
            CloseHandle(token);
        }
    }

    public static void RedirectionGuardEin()
    {
        uint wert = 1; // EnforceRedirectionTrust
        if (!SetProcessMitigationPolicy(ProcessRedirectionTrustPolicy, ref wert, 4)) throw new Win32Exception();
    }

    public static bool RedirectionGuardAktiv() =>
        GetProcessMitigationPolicy(GetCurrentProcess(), ProcessRedirectionTrustPolicy, out var wert, 4) && (wert & 1) != 0;

    public static string Fensterstation()
    {
        var sb = new StringBuilder(128);
        return GetUserObjectInformation(GetProcessWindowStation(), 2, sb, sb.Capacity * 2, out _) ? sb.ToString() : "?";
    }

    public static bool Erhoeht()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
