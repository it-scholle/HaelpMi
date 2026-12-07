using System.IO;

namespace HaelpMi.InstallCreator.Kundendaten;

internal static class KurzlebigerOrdner
{
    private const int Versuche = 10;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    public static string NeuerPfad(string wurzel, string vorsilbe) => Path.Combine(wurzel, vorsilbe + Guid.NewGuid().ToString("N"));

    /// <summary>Nur Ordner mit einem Namen aus <see cref="NeuerPfad"/>; die Vorsilbe allein könnte auch ein fremder Ordner haben.</summary>
    public static List<string> Eigene(string wurzel, string vorsilbe) => Directory.GetDirectories(wurzel, vorsilbe + "*")
        .Where(o => Guid.TryParseExact(Path.GetFileName(o)[vorsilbe.Length..], "N", out _)).ToList();

    /// <returns>false, wenn der Ordner auch nach mehreren Versuchen noch da ist.</returns>
    public static async Task<bool> LoeschenAsync(string ordner)
    {
        for (var versuch = 1; Directory.Exists(ordner); versuch++)
        {
            try
            {
                Directory.Delete(ordner, recursive: true);
            }
            catch (DirectoryNotFoundException)
            {
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (versuch == Versuche)
                {
                    return false;
                }
                // Virenscanner halten frisch geschriebene Dateien kurz offen.
                await Task.Delay(Pause);
            }
        }
        return true;
    }
}
