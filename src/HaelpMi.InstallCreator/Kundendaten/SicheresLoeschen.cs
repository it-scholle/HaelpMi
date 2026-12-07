using System.IO;
using System.Security.Cryptography;

namespace HaelpMi.InstallCreator.Kundendaten;

internal static class SicheresLoeschen
{
    private const int BlockLaenge = 64 * 1024;

    /// <summary>
    /// Überschreibt und löscht die eingelesenen Dateien. Auf SSDs kann der Datenträger trotzdem alte
    /// Blöcke behalten; dagegen hilft nur eine Laufwerksverschlüsselung (steht im Handbuch).
    /// </summary>
    /// <returns>Ein Text je Datei, die nicht gelöscht wurde.</returns>
    public static List<string> Loeschen(IEnumerable<AltdatenDatei> dateien)
    {
        List<string> fehler = [];
        foreach (var datei in dateien)
        {
            var name = Path.GetFileName(datei.Pfad);
            try
            {
                if (!File.Exists(datei.Pfad))
                {
                    continue;
                }
                if (!datei.Ueberschrieben && !UeberschreibenWennUnveraendert(datei))
                {
                    fehler.Add($"{name} wurde seit dem Einlesen geändert und deshalb nicht gelöscht. Bitte den Import noch einmal starten.");
                    continue;
                }
                File.Delete(datei.Pfad);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                fehler.Add($"{name} ließ sich nicht löschen. Bitte Programme schließen, die sie verwenden, und die Datei von Hand löschen: {datei.Pfad}");
            }
        }
        return fehler;
    }

    private static bool UeberschreibenWennUnveraendert(AltdatenDatei datei)
    {
        using var strom = new FileStream(datei.Pfad, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        if (!SHA256.HashData(strom).AsSpan().SequenceEqual(datei.Pruefsumme))
        {
            return false;
        }

        strom.Position = 0;
        for (var rest = strom.Length; rest > 0; rest -= BlockLaenge)
        {
            strom.Write(RandomNumberGenerator.GetBytes((int)Math.Min(rest, BlockLaenge)));
        }
        strom.Flush(flushToDisk: true);
        datei.Ueberschrieben = true;
        return true;
    }
}
