using System.IO;

namespace HaelpMi.InstallCreator.Kundendaten;

internal static class KurzlebigerOrdner
{
    private const int Versuche = 10;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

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
