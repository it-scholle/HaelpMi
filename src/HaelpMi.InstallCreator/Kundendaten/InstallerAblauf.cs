using System.IO;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <param name="BekannterKreis">Der ausgewählte vorhandene Kundenkreis; null bei einem neuen Kunden.</param>
internal sealed record InstallerAuftrag(bool IstTest, int Kundennummer, string Kundenname, Guid? BekannterKreis, string ProgrammVersion);

/// <summary>
/// Reihenfolge beim Bauen: erst Kunde und Schlüssel sichern, dann kompilieren, dann den Build eintragen
/// und erst danach den Installer herausgeben. So gibt es keinen Installer, dessen Daten nicht gesichert sind.
/// </summary>
internal static class InstallerAblauf
{
    private const int LoeschVersuche = 10;
    private static readonly TimeSpan LoeschPause = TimeSpan.FromMilliseconds(200);

    /// <param name="kompilieren">Baut den Installer in den übergebenen Ordner; false, wenn das fehlschlug.</param>
    /// <returns>Pfad des fertigen Installers oder null, wenn das Kompilieren fehlschlug.</returns>
    public static async Task<string?> ErstellenAsync(
        KundenSpeicher speicher, InstallerAuftrag auftrag, string ausgabeOrdner, Func<Kundenkreis, string, Task<bool>> kompilieren)
    {
        var kreis = await speicher.AendernAsync(d => d.KundenkreisSichern(
            auftrag.IstTest, auftrag.Kundennummer, auftrag.Kundenname, auftrag.BekannterKreis, DateTime.Now));

        var zwischenordner = Path.Combine(ausgabeOrdner, $"in-arbeit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(zwischenordner);
        try
        {
            if (!await kompilieren(kreis, zwischenordner))
            {
                return null;
            }
            var gebaut = Directory.GetFiles(zwischenordner, "*.exe").SingleOrDefault()
                ?? throw new InvalidOperationException("Der Compiler meldete Erfolg, hat aber keinen Installer erzeugt.");

            var datum = DateTime.Now;
            await speicher.AendernAsync(d =>
            {
                d.BuildEintragen(auftrag.IstTest, kreis.CustomerGroupId, auftrag.ProgrammVersion, datum);
                return true;
            });

            var ziel = Path.Combine(ausgabeOrdner, Path.GetFileName(gebaut));
            File.Move(gebaut, ziel, overwrite: true);
            return ziel;
        }
        finally
        {
            await OrdnerLoeschenAsync(zwischenordner);
        }
    }

    private static async Task OrdnerLoeschenAsync(string ordner)
    {
        for (var versuch = 1; versuch <= LoeschVersuche; versuch++)
        {
            try
            {
                Directory.Delete(ordner, recursive: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Virenscanner halten frisch gebaute .exe-Dateien kurz offen.
                await Task.Delay(LoeschPause);
            }
        }
        if (Directory.EnumerateFiles(ordner, "*.exe").Any())
        {
            throw new IOException($"Ein nicht gesicherter Installer ließ sich nicht löschen. Bitte nicht verwenden und den Ordner von Hand löschen: {ordner}");
        }
    }
}
