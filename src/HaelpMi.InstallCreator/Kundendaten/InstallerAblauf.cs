using System.IO;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <param name="BekannterKreis">Der ausgewählte vorhandene Kundenkreis; null bei einem neuen Kunden.</param>
internal sealed record InstallerAuftrag(bool IstTest, int Kundennummer, string Kundenname, Guid? BekannterKreis, string ProgrammVersion);

/// <param name="Passwort">Wird nirgends gespeichert; ohne es lässt sich der Installer nicht ausführen.</param>
internal sealed record FertigerInstaller(string Pfad, string Passwort)
{
    /// <summary>Ohne Passwort, damit es nicht über eine Ausgabe oder Meldung nach außen gelangt.</summary>
    public override string ToString() => Pfad;
}

/// <summary>
/// Reihenfolge beim Bauen: erst Kunde und Schlüssel sichern, dann kompilieren, dann den Build eintragen
/// und erst danach den Installer herausgeben. So gibt es keinen Installer, dessen Daten nicht gesichert sind.
/// </summary>
internal static class InstallerAblauf
{
    private const string Vorsilbe = "in-arbeit-";

    /// <param name="tempOrdner">Für die Dateien mit Schlüsseln und Passwort, die es nur während des Kompilierens gibt.</param>
    /// <param name="vorbereiten">Alles, was ohne Schlüssel und Passwort geht und lange dauert; false, wenn es fehlschlug.</param>
    /// <param name="kompilieren">Baut den Installer in den übergebenen Ordner; false, wenn das fehlschlug.</param>
    /// <returns>null, wenn Vorbereiten oder Kompilieren fehlschlug.</returns>
    public static async Task<FertigerInstaller?> ErstellenAsync(
        KundenSpeicher speicher, InstallerAuftrag auftrag, string ausgabeOrdner, string tempOrdner,
        Func<Kundenkreis, Task<bool>> vorbereiten, Func<Kundenkreis, Bauordner, string, Task<bool>> kompilieren)
    {
        var kreis = await speicher.AendernAsync(d => d.KundenkreisSichern(
            auftrag.IstTest, auftrag.Kundennummer, auftrag.Kundenname, auftrag.BekannterKreis, DateTime.Now));

        var zwischenordner = KurzlebigerOrdner.NeuerPfad(ausgabeOrdner, Vorsilbe);
        Directory.CreateDirectory(zwischenordner);
        foreach (var rest in KurzlebigerOrdner.Eigene(ausgabeOrdner, Vorsilbe).Where(o => o != zwischenordner))
        {
            // Nach einem Absturz liegt dort womöglich ein Installer, der nie eingetragen wurde.
            await KurzlebigerOrdner.LoeschenAsync(rest);
        }
        try
        {
            var passwort = Baudaten.PasswortErzeugen();
            if (!await vorbereiten(kreis)
                || !await Baudaten.BereitstellenAsync(tempOrdner, kreis.Beitritt, passwort, bau => kompilieren(kreis, bau, zwischenordner)))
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
            return new FertigerInstaller(ziel, passwort);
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
