using System.Runtime.InteropServices;
using System.Windows.Forms;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.Interop;

/// <summary>
/// Wraps Win32 RegisterHotKey (5.3) so a configured hotkey fires even while a different,
/// possibly fullscreen, application has focus. RegisterHotKey delivers WM_HOTKEY to a
/// window's message queue, so this creates a message-only window (HWND_MESSAGE) via
/// <see cref="NativeWindow"/> purely to receive it - no visible window is ever shown for
/// this. Must be constructed on the same thread that pumps Win32 messages (the WPF
/// UI/Dispatcher thread).
///
/// Teil 2, FR-42: der Hotkey ist nicht mehr ein einzelner, sondern einer pro
/// <see cref="AlarmProfile"/> (admin-verwaltet). RegisterHotKey braucht pro Registrierung
/// eine eigene kleine Ganzzahl-ID - diese Klasse verwaltet die Zuordnung
/// Win32-ID -&gt; Profil-ID intern, damit Aufrufer nur noch mit Profil-GUIDs arbeiten.
/// </summary>
public sealed class GlobalHotkey : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private static readonly IntPtr HwndMessage = new(-3);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private sealed class MessageOnlyWindow : NativeWindow
    {
        public event Action<int>? HotkeyMessageReceived;

        public MessageOnlyWindow()
        {
            CreateHandle(new CreateParams { Parent = HwndMessage });
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                HotkeyMessageReceived?.Invoke(m.WParam.ToInt32());
            }
            base.WndProc(ref m);
        }
    }

    private readonly MessageOnlyWindow _window = new();
    private readonly Dictionary<int, Guid> _idToProfileId = new();
    private IReadOnlyList<(Guid ProfileId, HotkeyDefinition? Hotkey)> _profiles = [];
    private int _nextId = 1;
    private int _suspensions;
    private bool _disposed;

    /// <summary>Raised on the thread that constructed this instance when a registered profile's hotkey fires.</summary>
    public event Action<Guid>? ProfilePressed;

    /// <summary>Profil-Id und Meldung, wenn Windows ein Kürzel ablehnt.</summary>
    public event Action<Guid, string>? RegistrationFailed;

    public GlobalHotkey()
    {
        _window.HotkeyMessageReceived += id =>
        {
            if (_idToProfileId.TryGetValue(id, out var profileId))
            {
                ProfilePressed?.Invoke(profileId);
            }
        };
    }

    /// <summary>
    /// Ersetzt alle Kürzel durch die der übergebenen Profile (Profile ohne Kürzel entfallen). Während einer Pause
    /// (<see cref="Suspend"/>) wirkt die neue Liste erst an deren Ende.
    /// </summary>
    public void ReplaceAll(IEnumerable<(Guid ProfileId, HotkeyDefinition? Hotkey)> profiles)
    {
        _profiles = profiles.ToList();
        UnregisterAll();
        if (_suspensions == 0)
        {
            RegisterAll();
        }
    }

    /// <summary>
    /// Meldet alle Kürzel ab, bis das Ergebnis freigegeben wird. Pausen dürfen sich überlappen; erst die letzte Freigabe
    /// meldet die Kürzel wieder an. Beides muss auf dem Thread laufen, der diese Instanz erzeugt hat.
    /// </summary>
    public IDisposable Suspend()
    {
        _suspensions++;
        UnregisterAll();
        return new Suspension(this);
    }

    private void Resume()
    {
        _suspensions--;
        if (_suspensions == 0 && !_disposed)
        {
            RegisterAll();
        }
    }

    private void RegisterAll()
    {
        // Erst alle anmelden, dann melden: Ein Fehler beim Protokollieren darf kein weiteres Alarm-Kürzel kosten.
        var errors = new List<(Guid ProfileId, string Error)>();
        foreach (var (profileId, hotkey) in _profiles)
        {
            if (hotkey is null)
            {
                continue;
            }

            var id = _nextId++;
            if (RegisterHotKey(_window.Handle, id, (uint)hotkey.Modifiers, (uint)hotkey.VirtualKeyCode))
            {
                _idToProfileId[id] = profileId;
            }
            else
            {
                var win32Error = Marshal.GetLastWin32Error();
                errors.Add((profileId, $"Tastenkürzel \"{hotkey.Format()}\" konnte nicht registriert werden (Win32-Fehler {win32Error}) - vermutlich bereits durch ein anderes Programm belegt."));
            }
        }

        foreach (var (profileId, error) in errors)
        {
            RegistrationFailed?.Invoke(profileId, error);
        }
    }

    private void UnregisterAll()
    {
        foreach (var id in _idToProfileId.Keys)
        {
            UnregisterHotKey(_window.Handle, id);
        }
        _idToProfileId.Clear();
    }

    public void Dispose()
    {
        _disposed = true;
        UnregisterAll();
        _window.DestroyHandle();
    }

    private sealed class Suspension(GlobalHotkey owner) : IDisposable
    {
        private GlobalHotkey? _owner = owner;

        public void Dispose()
        {
            _owner?.Resume();
            _owner = null;
        }
    }
}
