using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>
/// <c>RedirectionGuard</c> für den eigenen Prozess: Windows folgt dann keiner Umleitung (Junction), die ein normaler Nutzer
/// angelegt hat. Der Schalter im Installer schützt den Dienst und den Helfer nicht; sie schalten ihn beim Start selbst ein und
/// prüfen, dass er wirkt (AP 0: Ohne den Aufruf folgt auch ein .NET-Programm der Umleitung).
/// </summary>
public static class ProcessHardening
{
    private const int ProcessRedirectionTrustPolicy = 16;
    private const uint EnforceRedirectionTrust = 1;

    /// <exception cref="InvalidOperationException">Der Schutz ließ sich nicht einschalten oder wirkt nicht. Dann darf nichts installiert werden.</exception>
    public static void EnableRedirectionGuard()
    {
        var value = EnforceRedirectionTrust;
        if (!SetProcessMitigationPolicy(ProcessRedirectionTrustPolicy, ref value, sizeof(uint)))
        {
            throw new InvalidOperationException("RedirectionGuard ließ sich nicht einschalten.", new Win32Exception());
        }

        if (!IsRedirectionGuardActive())
        {
            throw new InvalidOperationException("RedirectionGuard wirkt nach dem Einschalten nicht.");
        }
    }

    public static bool IsRedirectionGuardActive() =>
        GetProcessMitigationPolicy(GetCurrentProcess(), ProcessRedirectionTrustPolicy, out var value, sizeof(uint))
        && (value & EnforceRedirectionTrust) != 0;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessMitigationPolicy(int policy, ref uint value, nint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessMitigationPolicy(IntPtr process, int policy, out uint value, nint size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
}
