using System.Windows.Input;
using System.Runtime.InteropServices;
using HaelpMi.Core.Interop;
using HaelpMi.Core.Ipc;
using HaelpMi.Core.Models;
using HaelpMi.UI.Helpers;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Solange das Tastenkürzel-Feld im Dashboard auf eine Eingabe wartet, darf kein Alarm-Kürzel auslösen; danach muss es wieder wirken.</summary>
public class TastenkuerzelPauseTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    // Alle drei Zusatztasten mit F23/F24: auf keinem Rechner belegt.
    private const HotkeyModifiers StrgAltUmschalt = HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift;
    private static readonly HotkeyDefinition Kuerzel = new(StrgAltUmschalt, 0x87);
    private static readonly HotkeyDefinition NeuesKuerzel = new(StrgAltUmschalt, 0x86);

    [Fact]
    public void Pause_MeldetKuerzelAb_UndDanachWiederAn()
    {
        using var hotkeys = new GlobalHotkey();
        hotkeys.ReplaceAll([(Guid.NewGuid(), Kuerzel)]);
        Assert.False(IstFrei(Kuerzel));

        var pause = hotkeys.Suspend();
        Assert.True(IstFrei(Kuerzel));

        pause.Dispose();
        Assert.False(IstFrei(Kuerzel));
    }

    [Fact]
    public void NeueKonfigurationWaehrendDerPause_WirktErstAmEnde()
    {
        using var hotkeys = new GlobalHotkey();
        hotkeys.ReplaceAll([(Guid.NewGuid(), Kuerzel)]);

        var pause = hotkeys.Suspend();
        hotkeys.ReplaceAll([(Guid.NewGuid(), NeuesKuerzel)]);
        Assert.True(IstFrei(NeuesKuerzel));

        pause.Dispose();
        Assert.True(IstFrei(Kuerzel));
        Assert.False(IstFrei(NeuesKuerzel));
    }

    [Fact]
    public void UeberlappendePausen_ErstDieLetzteFreigabeMeldetAn()
    {
        using var hotkeys = new GlobalHotkey();
        hotkeys.ReplaceAll([(Guid.NewGuid(), Kuerzel)]);

        var erste = hotkeys.Suspend();
        var zweite = hotkeys.Suspend();
        erste.Dispose();
        erste.Dispose();
        Assert.True(IstFrei(Kuerzel));

        zweite.Dispose();
        Assert.False(IstFrei(Kuerzel));
    }

    [Fact]
    public void BelegtesKuerzel_UndFehlerBeimMelden_KostenKeinWeiteresKuerzel()
    {
        using var fremd = new GlobalHotkey();
        fremd.ReplaceAll([(Guid.NewGuid(), Kuerzel)]);
        using var hotkeys = new GlobalHotkey();
        hotkeys.RegistrationFailed += (_, _) => throw new UnauthorizedAccessException();

        Assert.Throws<UnauthorizedAccessException>(() => hotkeys.ReplaceAll([(Guid.NewGuid(), Kuerzel), (Guid.NewGuid(), NeuesKuerzel)]));

        Assert.False(IstFrei(NeuesKuerzel));
    }

    [Fact]
    public async Task Pipe_HaeltDiePause_BisDerClientFreigibt()
    {
        var pipe = $"HaelpMi-Test-{Guid.NewGuid():N}";
        var beendet = new TaskCompletionSource();
        var begonnen = 0;
        await using var server = new IpcServer(pipe);
        server.OnHold(IpcCommandType.HotkeyCapture, () =>
        {
            begonnen++;
            return new Freigabe(beendet.SetResult);
        });
        server.Start();

        var pause = await new IpcClient(pipe).HoldAsync(IpcCommandType.HotkeyCapture, Timeout);

        Assert.NotNull(pause);
        Assert.Equal(1, begonnen);
        Assert.True((await new IpcClient(pipe).SendAsync(IpcCommandType.Ping, Timeout)).Success);
        Assert.False(beendet.Task.IsCompleted);

        pause.Dispose();
        await beendet.Task.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Pipe_AgentNichtErreichbar_LiefertNull()
    {
        Assert.Null(await new IpcClient($"HaelpMi-Test-{Guid.NewGuid():N}").HoldAsync(IpcCommandType.HotkeyCapture, TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public async Task Feld_SofortWiederVerlassen_GibtDieUnterwegsBefindlichePauseFrei()
    {
        var unterwegs = new TaskCompletionSource<IDisposable?>();
        var freigegeben = new TaskCompletionSource();
        var guard = new HotkeyCaptureGuard(() => unterwegs.Task);

        guard.Start();
        guard.Stop();
        Assert.False(freigegeben.Task.IsCompleted);

        unterwegs.SetResult(new Freigabe(freigegeben.SetResult));
        await freigegeben.Task.WaitAsync(Timeout);
    }

    [Fact]
    public void Feld_ErneuterFokus_StartetEineNeuePause()
    {
        var begonnen = 0;
        var guard = new HotkeyCaptureGuard(() =>
        {
            begonnen++;
            return Task.FromResult<IDisposable?>(null);
        });

        guard.Start();
        guard.Start();
        Assert.Equal(1, begonnen);

        guard.Stop();
        guard.Stop();
        guard.Start();
        Assert.Equal(2, begonnen);
    }

    [Fact]
    public void Feld_NachUebernommenemKuerzel_WirdErstNachDemLoslassenUndNurEinmalVerlassen()
    {
        var guard = new HotkeyCaptureGuard(() => Task.FromResult<IDisposable?>(null));

        guard.Start();
        Assert.False(guard.ShouldLeave(keysStillDown: false));

        guard.Accept();
        Assert.False(guard.ShouldLeave(keysStillDown: true));
        Assert.True(guard.ShouldLeave(keysStillDown: false));
        Assert.False(guard.ShouldLeave(keysStillDown: false));
    }

    [Fact]
    public void Feld_VorDemLoslassenVerlassen_WartetBeimNaechstenFokusWiederAufEineEingabe()
    {
        var guard = new HotkeyCaptureGuard(() => Task.FromResult<IDisposable?>(null));
        guard.Start();
        guard.Accept();
        guard.Stop();

        guard.Start();

        Assert.False(guard.ShouldLeave(keysStillDown: false));
    }

    [Theory]
    [InlineData(Key.Tab, ModifierKeys.None, true)]
    [InlineData(Key.Tab, ModifierKeys.Shift, true)]
    [InlineData(Key.Tab, ModifierKeys.Control, false)]
    [InlineData(Key.F8, ModifierKeys.None, false)]
    public void Feld_TabWechseltDasFeld_UndWirdNichtZumKuerzel(Key key, ModifierKeys modifiers, bool navigation)
    {
        Assert.Equal(navigation, HotkeyInputHelper.IsFocusNavigation(key, modifiers));
    }

    /// <summary>Windows vergibt eine Kombination nur einmal; lässt sie sich hier anmelden, hält sie niemand sonst.</summary>
    private static bool IstFrei(HotkeyDefinition hotkey)
    {
        const int id = 0x295;
        if (!RegisterHotKey(IntPtr.Zero, id, (uint)hotkey.Modifiers, (uint)hotkey.VirtualKeyCode))
        {
            return false;
        }

        UnregisterHotKey(IntPtr.Zero, id);
        return true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private sealed class Freigabe(Action beiFreigabe) : IDisposable
    {
        public void Dispose() => beiFreigabe();
    }
}
