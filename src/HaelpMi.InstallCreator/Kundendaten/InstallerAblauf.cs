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
    private const string Vorsilbe = "in-arbeit-";

    /// <param name="kompilieren">Baut den Installer in den übergebenen Ordner; false, wenn das fehlschlug.</param>
    /// <returns>Pfad des fertigen Installers oder null, wenn das Kompilieren fehlschlug.</returns>
    public static async Task<string?> ErstellenAsync(
        KundenSpeicher speicher, InstallerAuftrag auftrag, string ausgabeOrdner, Func<Kundenkreis, string, Task<bool>> kompilieren)
    {
        var kreis = await speicher.AendernAsync(d => d.KundenkreisSichern(
            auftrag.IstTest, auftrag.Kundennummer, auftrag.Kundenname, auftrag.BekannterKreis, DateTime.Now));

        var zwischenordner = Path.Combine(ausgabeOrdner, $"{Vorsilbe}{Guid.NewGuid():N}");
        Directory.CreateDirectory(zwischenordner);
        foreach (var rest in Directory.GetDirectories(ausgabeOrdner, Vorsilbe + "*").Where(o => o != zwischenordner))
        {
            // Nach einem Absturz liegt dort womöglich ein Installer, der nie eingetragen wurde.
            await KurzlebigerOrdner.LoeschenAsync(rest);
        }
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
            if (!await KurzlebigerOrdner.LoeschenAsync(zwischenordner) && Directory.EnumerateFiles(zwischenordner, "*.exe").Any())
            {
                throw new IOException(
                    $"Ein nicht gesicherter Installer ließ sich nicht löschen. Bitte nicht verwenden und den Ordner von Hand löschen: {zwischenordner}");
            }
        }
    }
}
