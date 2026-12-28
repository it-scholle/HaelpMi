using System.Diagnostics;
using System.Runtime.InteropServices;
using HaelpMi.Core.Interop;
using Xunit;

namespace HaelpMi.Core.Tests;

public class ForegroundHelperTests
{
    private const uint WsPopup = 0x80000000;
    private const uint WsVisible = 0x10000000;

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    /// <summary>
    /// ForceForeground läuft auf dem UI-Thread des Alarmfensters. Reagiert irgendein anderes Programm gerade
    /// nicht, darf das Alarmfenster nicht mit hängen („keine Rückmeldung“).
    /// </summary>
    [Fact]
    public void ForceForeground_OtherWindowHangs_ReturnsPromptly()
    {
        using var fensterSteht = new ManualResetEventSlim(false);
        using var testFertig = new ManualResetEventSlim(false);
        var haengendesFenster = IntPtr.Zero;

        // Holt nach dem Anlegen keine Nachrichten mehr ab, wie ein Programm, das nicht reagiert.
        var haengenderThread = new Thread(() =>
        {
            haengendesFenster = CreateTestWindow("HaelpMi-Test haengt");
            SetForegroundWindow(haengendesFenster);
            fensterSteht.Set();
            testFertig.Wait(TimeSpan.FromSeconds(60));
            DestroyWindow(haengendesFenster);
        }) { IsBackground = true };
        haengenderThread.Start();

        var alarmfenster = IntPtr.Zero;
        try
        {
            Assert.True(fensterSteht.Wait(TimeSpan.FromSeconds(10)), "Das hängende Fenster wurde nicht angelegt.");
            Assert.NotEqual(IntPtr.Zero, haengendesFenster);
            Assert.True(GetForegroundWindow() == haengendesFenster, "Das hängende Fenster ist nicht im Vordergrund, der Test prüft nichts.");

            TimeSpan dauer = default;
            var uiThread = new Thread(() =>
            {
                alarmfenster = CreateTestWindow("HaelpMi-Test Alarm", sichtbar: false);
                var uhr = Stopwatch.StartNew();
                ForegroundHelper.ForceForeground(alarmfenster);
                dauer = uhr.Elapsed;
                DestroyWindow(alarmfenster);
            }) { IsBackground = true };
            uiThread.Start();

            Assert.True(uiThread.Join(TimeSpan.FromSeconds(30)), "ForceForeground hängt seit 30 s.");
            Assert.NotEqual(IntPtr.Zero, alarmfenster);
            Assert.True(dauer < TimeSpan.FromSeconds(2), $"ForceForeground hielt den UI-Thread {dauer.TotalSeconds:F1} s fest.");
        }
        finally
        {
            testFertig.Set();
            haengenderThread.Join(TimeSpan.FromSeconds(5));
        }
    }

    private static IntPtr CreateTestWindow(string titel, bool sichtbar = true) =>
        CreateWindowEx(0, "STATIC", titel, WsPopup | (sichtbar ? WsVisible : 0), 0, 0, 50, 50, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
}
