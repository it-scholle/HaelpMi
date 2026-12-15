using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;
using FlaUI.Core.Input;
using FlaUI.UIA3;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Bedient das Tray-Symbol des Agents wie ein Kunde: im Infobereich der Taskleiste oder, wenn Windows es dorthin
/// verschoben hat, im Überlauf „Ausgeblendete Symbole anzeigen“ (Windows 10 und 11).
/// </summary>
internal static class Tray
{
    /// <summary>Tooltip des NotifyIcon (InitializeTrayIcon im Agent); UIA nennt das Symbol danach.</summary>
    public const string SymbolName = "HälpMi";

    // Fensterklassen von Taskleiste und Überlauf (Windows 10: NotifyIconOverflowWindow, Windows 11: XAML-Insel).
    private static readonly string[] TrayKlassen = ["Shell_TrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland"];

    // Beschriftung des Überlauf-Knopfs (Windows 10/11, deutsch und englisch).
    private static readonly string[] UeberlaufNamen = ["Ausgeblendete Symbole anzeigen", "Ausgeblendete Symbole einblenden", "Show hidden icons", "Weitere Symbole anzeigen"];

    public static AutomationElement FindeSymbol(UIA3Automation automation)
    {
        for (var versuch = 0; versuch < 3; versuch++)
        {
            if (Suche(automation) is { } symbol)
            {
                return symbol;
            }

            OeffneUeberlauf(automation);
            Thread.Sleep(TimeSpan.FromSeconds(1));
        }

        Assert.Fail($"Tray-Symbol „{SymbolName}“ weder im Infobereich noch im Überlauf. Gefunden: {string.Join(" | ", Eintraege(automation))}");
        throw new InvalidOperationException();
    }

    public static void Doppelklick(UIA3Automation automation) =>
        Mouse.DoubleClick(Mitte(FindeSymbol(automation)));

    /// <summary>Rechtsklick auf das Symbol, liefert die Beschriftungen des Kontextmenüs und wählt optional einen Eintrag.</summary>
    public static async Task<List<string>> KontextmenueAsync(UIA3Automation automation, string? waehle)
    {
        Mouse.RightClick(Mitte(FindeSymbol(automation)));
        AutomationElement? menue = null;
        var bis = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (menue is null && DateTime.UtcNow < bis)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            menue = Menue(automation);
        }

        Assert.True(menue is not null, "Nach dem Rechtsklick auf das Tray-Symbol erscheint kein Kontextmenü des Agents.");
        var eintraege = menue!.FindAllDescendants(cf => cf.ByControlType(ControlType.MenuItem))
            .Select(e => e.Properties.Name.ValueOrDefault ?? string.Empty).ToList();
        if (waehle is null)
        {
            Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
            return eintraege;
        }

        var eintrag = menue.FindAllDescendants(cf => cf.ByControlType(ControlType.MenuItem))
            .FirstOrDefault(e => e.Properties.Name.ValueOrDefault == waehle);
        Assert.True(eintrag is not null, $"Kontextmenü ohne „{waehle}“; vorhanden: {string.Join(", ", eintraege)}");
        if (eintrag!.Patterns.Invoke.IsSupported)
        {
            eintrag.Patterns.Invoke.Pattern.Invoke();
        }
        else
        {
            eintrag.Click();
        }

        return eintraege;
    }

    /// <summary>Öffnet das Kontextmenü, fotografiert Menü und Taskleisten-Ecke (Bereich "Screenshots") und schließt es wieder.</summary>
    public static async Task KontextmenueFotografierenAsync(UIA3Automation automation, string name)
    {
        var symbol = FindeSymbol(automation);
        Mouse.RightClick(Mitte(symbol));
        AutomationElement? menue = null;
        var bis = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (menue is null && DateTime.UtcNow < bis)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            menue = Menue(automation);
        }

        Assert.True(menue is not null, "Nach dem Rechtsklick auf das Tray-Symbol erscheint kein Kontextmenü des Agents.");
        await Task.Delay(TimeSpan.FromSeconds(1));
        var menueRahmen = menue!.BoundingRectangle;
        var symbolRahmen = symbol.BoundingRectangle;
        var bildschirm = FlaUI.Core.Capturing.Capture.Screen();
        var links = Math.Max(0, Math.Min(menueRahmen.Left, symbolRahmen.Left) - 40);
        var oben = Math.Max(0, menueRahmen.Top - 40);
        Bildschirmfotos.Rechteck(System.Drawing.Rectangle.FromLTRB(links, oben, bildschirm.Bitmap.Width, bildschirm.Bitmap.Height), name);
        Bildschirmfotos.Bildschirm(name + "-bildschirm");
        Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        // Der Überlauf-Flyout bleibt nach dem Menü offen und stünde auf allen folgenden Fotos; ein Klick auf den leeren Desktop schließt ihn.
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Mouse.Click(new System.Drawing.Point(20, bildschirm.Bitmap.Height / 3));
        await Task.Delay(TimeSpan.FromSeconds(1));
    }

    private static AutomationElement? Menue(UIA3Automation automation)
    {
        var pids = Process.GetProcessesByName(HaelpMiApp.AgentProzess).Select(p => { using (p) return p.Id; }).ToHashSet();
        foreach (var fenster in automation.GetDesktop().FindAllChildren())
        {
            if (Gilt(() => pids.Contains(fenster.Properties.ProcessId.ValueOrDefault)
                           && fenster.Properties.ControlType.ValueOrDefault == ControlType.Menu && !fenster.IsOffscreen))
            {
                return fenster;
            }
        }

        return null;
    }

    private static AutomationElement? Suche(UIA3Automation automation) =>
        TrayElemente(automation).FirstOrDefault(e => Gilt(() =>
            (e.Properties.Name.ValueOrDefault ?? string.Empty).StartsWith(SymbolName, StringComparison.Ordinal) && !e.IsOffscreen));

    private static void OeffneUeberlauf(UIA3Automation automation)
    {
        var knopf = TrayElemente(automation).FirstOrDefault(e => Gilt(() =>
            UeberlaufNamen.Any(n => (e.Properties.Name.ValueOrDefault ?? string.Empty).StartsWith(n, StringComparison.OrdinalIgnoreCase))));
        if (knopf is null)
        {
            return;
        }

        if (knopf.Patterns.Invoke.IsSupported)
        {
            knopf.Patterns.Invoke.Pattern.Invoke();
        }
        else if (knopf.Patterns.Toggle.IsSupported)
        {
            knopf.Patterns.Toggle.Pattern.Toggle();
        }
        else
        {
            knopf.Click();
        }
    }

    private static List<AutomationElement> TrayElemente(UIA3Automation automation)
    {
        var elemente = new List<AutomationElement>();
        foreach (var fenster in automation.GetDesktop().FindAllChildren())
        {
            if (!Gilt(() => TrayKlassen.Contains(fenster.Properties.ClassName.ValueOrDefault ?? string.Empty, StringComparer.Ordinal)))
            {
                continue;
            }

            try
            {
                elemente.AddRange(fenster.FindAllDescendants(cf => cf.ByControlType(ControlType.Button)));
            }
            catch (Exception ex) when (IstUiaFehler(ex))
            {
                // Überlauf schloss sich gerade; die nächste Runde sucht neu.
            }
        }

        return elemente;
    }

    private static IEnumerable<string> Eintraege(UIA3Automation automation) =>
        TrayElemente(automation).Select(Name).Where(n => n.Length > 0);

    private static string Name(AutomationElement element)
    {
        try
        {
            return element.Properties.Name.ValueOrDefault ?? string.Empty;
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return string.Empty;
        }
    }

    // Mitte des Rahmens statt GetClickablePoint: Taskleisten-Symbole melden oft keinen klickbaren Punkt.
    private static System.Drawing.Point Mitte(AutomationElement element)
    {
        var r = element.BoundingRectangle;
        return new System.Drawing.Point(r.Left + (r.Width / 2), r.Top + (r.Height / 2));
    }

    private static bool Gilt(Func<bool> bedingung)
    {
        try
        {
            return bedingung();
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return false;
        }
    }

    private static bool IstUiaFehler(Exception ex) =>
        ex is COMException or InvalidOperationException or ElementNotAvailableException or NoClickablePointException;
}
