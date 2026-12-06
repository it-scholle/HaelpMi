using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Stellt ein Tastaturlayout für die Dauer eines Tests bereit. Fehlt es auf der Maschine, wird es ohne Aktivierung
/// geladen und am Ende wieder entladen, damit die Sprachliste unverändert bleibt.
/// </summary>
internal sealed class TastaturLayout : IDisposable
{
    private const uint KLF_NOTELLSHELL = 0x80;

    private readonly bool _selbstGeladen;

    /// <param name="layoutId">Layout-Kennung, z. B. 0x0407 für Deutsch.</param>
    public TastaturLayout(int layoutId)
    {
        var vorhanden = Installierte();
        Handle = LoadKeyboardLayout(layoutId.ToString("X8"), KLF_NOTELLSHELL);
        if (Handle == IntPtr.Zero || ((Handle.ToInt64() >> 16) & 0xFFFF) != layoutId)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Tastaturlayout {layoutId:X8} nicht ladbar (HKL {Handle:X}).");
        }

        _selbstGeladen = !vorhanden.Contains(Handle);
    }

    public IntPtr Handle { get; }

    public void Dispose()
    {
        if (_selbstGeladen)
        {
            UnloadKeyboardLayout(Handle);
        }
    }

    private static IntPtr[] Installierte()
    {
        var layouts = new IntPtr[GetKeyboardLayoutList(0, null)];
        GetKeyboardLayoutList(layouts.Length, layouts);
        return layouts;
    }

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[]? lpList);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnloadKeyboardLayout(IntPtr hkl);
}
