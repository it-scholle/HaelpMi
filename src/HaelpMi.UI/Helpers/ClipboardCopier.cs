using System.Windows;

namespace HaelpMi.UI.Helpers;

/// <summary>
/// Jede Zwischenablage-Kopie dieses Projekts läuft über <see cref="TryCopyAsync"/>, nie über einen direkten Clipboard-Aufruf
/// (AGENTS.md Teil B). Windows meldet beim Schreiben gelegentlich fälschlich CLIPBRD_E_CANT_OPEN, obwohl der Text angekommen ist,
/// oder eine andere Anwendung hält die Ablage kurz fest; deshalb mehrere Versuche und eine Prüfung durch Zurücklesen. Der Aufrufer
/// wartet nie blockierend. Bewusstes Duplikat zu <c>HaelpMi.InstallCreator.ClipboardCopier</c> (keine gemeinsame Projektreferenz).
/// </summary>
internal static class ClipboardCopier
{
    private const int Versuche = 10;
    private const int PauseMs = 100;

    /// <returns><c>true</c>, wenn der Text nach dem Schreiben wieder aus der Zwischenablage gelesen werden konnte.</returns>
    public static async Task<bool> TryCopyAsync(string text)
    {
        for (var i = 0; i < Versuche; i++)
        {
            try
            {
                Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text), copy: true);
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                // Die Ablage ist gerade belegt oder meldet fälschlich einen Fehler: unten prüfen, ob der Text trotzdem da ist.
            }

            if (Gelesen(text))
            {
                return true;
            }

            await Task.Delay(PauseMs);
        }

        return false;
    }

    private static bool Gelesen(string erwartet)
    {
        try
        {
            return Clipboard.ContainsText() && string.Equals(Clipboard.GetText(TextDataFormat.UnicodeText), erwartet, StringComparison.Ordinal);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return false;
        }
    }
}
