using System.IO.Compression;
using System.Text.Json;

namespace HaelpMi.Core.Diagnostics;

/// <summary>
/// Zählt FEHLER-Einträge des Betriebs-Logs seit einem Zeitpunkt, über alle Prozesse und Archive (auch komprimierte) im Log-Ordner.
/// Liest nur; die Dateien gehören den schreibenden Prozessen und bleiben unverändert.
/// </summary>
public static class BetriebsLogFehlerZaehler
{
    /// <param name="ordner">Ablageordner des Betriebs-Logs.</param>
    /// <param name="seit">Nur Einträge ab diesem Zeitpunkt zählen.</param>
    /// <exception cref="IOException">Der Ordner ließ sich nicht lesen; der Aufrufer zeigt dann „Fehlerzahl unbekannt“. Einzelne Dateien, die
    /// gerade umbenannt, komprimiert oder gesperrt werden, werden übersprungen.</exception>
    /// <remarks>Liest bis zu die Größe des ganzen Logs; vom Aufrufer nicht auf dem UI-Thread ausführen.</remarks>
    public static int Zaehle(string ordner, DateTimeOffset seit)
    {
        if (!Directory.Exists(ordner))
        {
            return 0;
        }

        var anzahl = 0;
        foreach (var datei in Directory.EnumerateFiles(ordner, "*.log*"))
        {
            var komprimiert = datei.EndsWith(".gz", StringComparison.OrdinalIgnoreCase);
            if (!komprimiert && !datei.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Eine Datei, die vor dem Zeitpunkt zuletzt geändert wurde, kann keinen späteren Eintrag enthalten.
            if (File.GetLastWriteTimeUtc(datei) < seit.UtcDateTime.AddMinutes(-1))
            {
                continue;
            }

            try
            {
                anzahl += ZaehleDatei(datei, komprimiert, seit);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or InvalidDataException or UnauthorizedAccessException)
            {
                // Der schreibende Prozess benennt um oder komprimiert gerade (Tageswechsel); die Datei zählt beim nächsten Mal.
            }
        }

        return anzahl;
    }

    private static int ZaehleDatei(string datei, bool komprimiert, DateTimeOffset seit)
    {
        using var roh = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var strom = komprimiert ? new GZipStream(roh, CompressionMode.Decompress) : (Stream)roh;
        using var leser = new StreamReader(strom);
        var anzahl = 0;
        while (leser.ReadLine() is { } zeile)
        {
            if (IstFehlerSeit(zeile, seit))
            {
                anzahl++;
            }
        }

        return anzahl;
    }

    private static bool IstFehlerSeit(string zeile, DateTimeOffset seit)
    {
        try
        {
            if (!zeile.Contains("\"FEHLER\"", StringComparison.Ordinal))
            {
                return false;
            }

            using var dokument = JsonDocument.Parse(zeile);
            var wurzel = dokument.RootElement;
            return wurzel.ValueKind == JsonValueKind.Object
                && wurzel.TryGetProperty("stufe", out var stufe) && stufe.GetString() == "FEHLER"
                && wurzel.TryGetProperty("zeit", out var zeit) && DateTimeOffset.TryParse(zeit.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var wann) && wann >= seit;
        }
        catch (JsonException)
        {
            // Halb geschriebene Zeile (ein Prozess schreibt gerade): zählt nicht, die nächste Auswertung sieht sie vollständig.
            return false;
        }
    }
}
