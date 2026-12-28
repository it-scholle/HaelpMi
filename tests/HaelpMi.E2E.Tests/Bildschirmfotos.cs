using System.Drawing;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Bildschirmfotos für Website und Kurzanleitung (Bereich "Screenshots"). Die Bilder landen in out\bildschirmfotos, das der
/// Workflow mit den anderen Ergebnissen als Artefakt hochlädt. Sie sind kein Testergebnis: ein misslungenes Foto bricht den Lauf nicht ab.
/// </summary>
internal static class Bildschirmfotos
{
    public const string Bereich = "Screenshots";
    public const string AlarmText = "Bitte Hilfe am Empfang";
    public const string ProfilName = "Hilfe am Empfang";

    private static readonly TimeSpan Zeichenpause = TimeSpan.FromMilliseconds(800);

    public static string Ordner => Path.Combine(Artefakte.Ordner, "bildschirmfotos");

    /// <summary>Fenster in seiner aktuellen Größe plus ganzer Bildschirm als Rückfall.</summary>
    public static void Fenster(AutomationElement fenster, string name)
    {
        Sicher(name, () =>
        {
            fenster.SetForeground();
            Thread.Sleep(Zeichenpause);
            Capture.Rectangle(fenster.BoundingRectangle).ToFile(Pfad(name));
            Capture.Screen().ToFile(Pfad(name + "-bildschirm"));
        });
    }

    /// <summary>Fenster in voller Größe (maximiert), danach wieder normal.</summary>
    public static void FensterGross(Window fenster, string name)
    {
        Sicher(name, () =>
        {
            var muster = fenster.Patterns.Window.PatternOrDefault;
            muster?.SetWindowVisualState(WindowVisualState.Maximized);
            Thread.Sleep(Zeichenpause);
            Fenster(fenster, name);
            muster?.SetWindowVisualState(WindowVisualState.Normal);
        });
    }

    public static void Bildschirm(string name) => Sicher(name, () => Capture.Screen().ToFile(Pfad(name)));

    public static void Rechteck(Rectangle bereich, string name) => Sicher(name, () => Capture.Rectangle(bereich).ToFile(Pfad(name)));

    private static string Pfad(string name)
    {
        Directory.CreateDirectory(Ordner);
        return Path.Combine(Ordner, name + ".png");
    }

    private static void Sicher(string name, Action aufnahme)
    {
        try
        {
            aufnahme();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or IOException
            or FlaUI.Core.Exceptions.FlaUIException)
        {
            Console.WriteLine($"Bildschirmfoto {name} misslungen: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
