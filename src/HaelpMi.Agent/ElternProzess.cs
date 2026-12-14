using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HaelpMi.Agent;

/// <summary>Ermittelt für die Start-Spur, welcher Prozess den Agent gestartet hat (reine Diagnose, ändert kein Verhalten).</summary>
internal static class ElternProzess
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public nint ExitStatus;
        public nint PebBaseAddress;
        public nint AffinityMask;
        public nint BasePriority;
        public nint UniqueProcessId;
        public nint InheritedFromUniqueProcessId;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(nint handle, int klasse, ref ProcessBasicInformation info, int laenge, out int rueckgabe);

    /// <summary>Format "pid/name" bzw. "pid/beendet" (Eltern-PIDs werden von Windows wiederverwendet; der Name ist nur ein Hinweis).</summary>
    public static string Beschreibe()
    {
        try
        {
            using var ich = Process.GetCurrentProcess();
            var info = new ProcessBasicInformation();
            if (NtQueryInformationProcess(ich.Handle, 0, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _) != 0)
            {
                return "unbekannt";
            }

            var pid = (int)info.InheritedFromUniqueProcessId;
            try
            {
                using var eltern = Process.GetProcessById(pid);
                var start = eltern.StartTime;
                return start > ich.StartTime ? $"{pid}/beendet" : $"{pid}/{eltern.ProcessName}";
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                return $"{pid}/beendet";
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or DllNotFoundException or EntryPointNotFoundException)
        {
            return "unbekannt";
        }
    }
}
