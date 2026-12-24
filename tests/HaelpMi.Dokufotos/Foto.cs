using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Point = System.Windows.Point;
using Button = System.Windows.Controls.Button;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Path = System.IO.Path;

namespace HaelpMi.Dokufotos;

/// <summary>Echte Bildschirmaufnahme (mit Titelleiste) vor einem einfarbigen Hintergrund, immer 1440 px breit.</summary>
internal static class Foto
{
    public const int Breite = 1440;
    public static string Ordner = "";

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out Rect rect, int size);

    [DllImport("user32.dll")]
    internal static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    public static Rectangle Rahmen(Window fenster)
    {
        var hr = DwmGetWindowAttribute(new WindowInteropHelper(fenster).Handle, 9, out var r, Marshal.SizeOf<Rect>());
        if (hr != 0) throw new InvalidOperationException($"DwmGetWindowAttribute: 0x{hr:X8}");
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    public static async Task Warte(int ms = 900) => await Task.Delay(ms);

    public static void Parken() => SetCursorPos(5, 5);

    /// <summary>Bildschirmausschnitt von 1440 px Breite um <paramref name="inhalt"/>; <paramref name="rand"/> Hintergrund ringsum.</summary>
    public static void Aufnehmen(Rectangle inhalt, string name, int rand)
    {
        var schirm = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        var links = Math.Clamp(inhalt.Left + inhalt.Width / 2 - Breite / 2, 0, schirm.Width - Breite);
        var oben = Math.Max(0, inhalt.Top - rand);
        var hoehe = Math.Min(schirm.Height, inhalt.Bottom + rand) - oben;
        if (inhalt.Width > Breite || inhalt.Bottom > schirm.Height || inhalt.Top < 0)
            throw new InvalidOperationException($"{name}: Fenster {inhalt} passt nicht auf {schirm} bzw. in {Breite} px.");
        using var bild = new Bitmap(Breite, hoehe, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(bild))
            g.CopyFromScreen(links, oben, 0, 0, bild.Size, CopyPixelOperation.SourceCopy);
        bild.Save(Path.Combine(Ordner, name + ".png"), ImageFormat.Png);
        Console.WriteLine($"Foto {name}: {Breite}x{hoehe}, Fenster {inhalt.Width}x{inhalt.Height}");
    }

    public static void Fenster(Window fenster, string name)
    {
        var r = Rahmen(fenster);
        Aufnehmen(r, name, r.Width >= Breite ? 0 : 60);
    }

    /// <summary>Inhalt vergrößert darstellen (schärfer als nachträgliches Skalieren), damit kleine Fenster im Dokument lesbar sind.</summary>
    public static void Vergroessern(Window fenster, double faktor)
    {
        ((FrameworkElement)fenster.Content).LayoutTransform = new ScaleTransform(faktor, faktor);
        if (!double.IsNaN(fenster.Width)) fenster.Width *= faktor;
        if (fenster.SizeToContent == SizeToContent.Manual && !double.IsNaN(fenster.Height)) fenster.Height *= faktor;
        if (!double.IsInfinity(fenster.MaxHeight)) fenster.MaxHeight *= faktor;
        if (fenster.MinWidth > 0) fenster.MinWidth *= faktor;
    }

    public static void Klick(FrameworkElement element, bool rechts = false)
    {
        var p = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
        KlickBei((int)p.X, (int)p.Y, rechts);
    }

    public static void KlickBei(int x, int y, bool rechts = false)
    {
        SetCursorPos(x, y);
        mouse_event(rechts ? 0x0008u : 0x0002u, 0, 0, 0, IntPtr.Zero);
        mouse_event(rechts ? 0x0010u : 0x0004u, 0, 0, 0, IntPtr.Zero);
    }

    public static T Finde<T>(FrameworkElement wurzel, string name) where T : class =>
        wurzel.FindName(name) as T ?? throw new InvalidOperationException($"Element {name} fehlt.");

    public static IEnumerable<T> Kinder<T>(DependencyObject wurzel) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
        {
            var kind = VisualTreeHelper.GetChild(wurzel, i);
            if (kind is T treffer) yield return treffer;
            foreach (var tiefer in Kinder<T>(kind)) yield return tiefer;
        }
    }

    public static Button Knopf(DependencyObject wurzel, string automationId) =>
        Kinder<Button>(wurzel).First(b => System.Windows.Automation.AutomationProperties.GetAutomationId(b) == automationId);
}
