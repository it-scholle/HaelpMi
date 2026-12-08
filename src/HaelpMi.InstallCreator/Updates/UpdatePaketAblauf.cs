using System.IO;
using HaelpMi.InstallCreator.Kundendaten;

namespace HaelpMi.InstallCreator.Updates;

/// <param name="ProgrammVersion">Dreiteilig; muss zur Version im gebauten Update-Installer passen.</param>
/// <param name="KleinsteAusgangsversion">Wer älter ist, braucht zuerst eine Brückenversion. Im Normalfall die erste Version mit Update-Dienst.</param>
internal sealed record UpdatePaketAuftrag(string ProgrammVersion, string KleinsteAusgangsversion, bool IstTest);

/// <param name="InstallerPfad">Das Update-Paket (der stille Update-Installer).</param>
/// <param name="ManifestPfad">Das signierte Manifest; liegt neben dem Paket und gehört dazu.</param>
internal sealed record FertigesUpdatePaket(string InstallerPfad, string ManifestPfad, string SchluesselKennung);

/// <summary>
/// Baut pro Version ein kundenneutrales Update-Paket und signiert sein Manifest. Der geheime Schlüssel wird erst geholt,
/// wenn der Installer fertig kompiliert ist, bleibt im Arbeitsspeicher und wird danach überschrieben. Eine Gegenprobe
/// der eigenen Signatur gibt es nicht: Der öffentliche Teil im Tresor wird beim Holen gegen den geheimen geprüft.
/// </summary>
internal static class UpdatePaketAblauf
{
    private const string Vorsilbe = "in-arbeit-update-";

    /// <param name="kompilieren">Kompiliert <c>HaelpMi-Update.iss</c> in den übergebenen Ordner; false, wenn das fehlschlug.</param>
    /// <returns>null, wenn das Kompilieren fehlschlug.</returns>
    public static async Task<FertigesUpdatePaket?> ErstellenAsync(
        UpdatePaketAuftrag auftrag, string ausgabeOrdner, IUpdateSchluesselQuelle schluesselQuelle, Func<string, Task<bool>> kompilieren)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(auftrag.KleinsteAusgangsversion, @"^\d{1,5}\.\d{1,5}\.\d{1,5}$"))
        {
            throw new ArgumentException(
                $"Die kleinste Ausgangsversion „{auftrag.KleinsteAusgangsversion}“ muss HAUPT.NEBEN.FIX heißen (z. B. 1.0.0); jedes Gerät würde das Paket sonst ablehnen.");
        }
        Directory.CreateDirectory(ausgabeOrdner);
        var zwischen = KurzlebigerOrdner.NeuerPfad(ausgabeOrdner, Vorsilbe);
        Directory.CreateDirectory(zwischen);
        foreach (var rest in KurzlebigerOrdner.Eigene(ausgabeOrdner, Vorsilbe).Where(o => o != zwischen))
        {
            await KurzlebigerOrdner.LoeschenAsync(rest);
        }
        try
        {
            if (!await kompilieren(zwischen))
            {
                return null;
            }
            var gebaut = Directory.GetFiles(zwischen, "*.exe").SingleOrDefault()
                ?? throw new InvalidOperationException("Der Compiler meldete Erfolg, hat aber keinen Update-Installer erzeugt.");
            var erwartet = $"HaelpMi-Update-{auftrag.ProgrammVersion}.exe";
            if (!string.Equals(Path.GetFileName(gebaut), erwartet, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Der Update-Installer heißt {Path.GetFileName(gebaut)} statt {erwartet}: Seine Version passt nicht zu {auftrag.ProgrammVersion}. " +
                    "Bitte Directory.Build.props und den Auftrag prüfen.");
            }

            var (groesse, hash) = await UpdateManifestSchreiber.PaketBeschreibenAsync(gebaut);
            var manifest = new UpdateManifestDaten(
                UpdateManifestSchreiber.ProduktName, auftrag.ProgrammVersion, auftrag.KleinsteAusgangsversion,
                UpdateManifestSchreiber.ArchitekturX64, auftrag.IstTest ? UpdateManifestSchreiber.KanalTest : UpdateManifestSchreiber.KanalProduktiv,
                groesse, hash);

            string kennung;
            byte[] datei;
            using (var schluessel = await schluesselQuelle.HolenAsync())
            {
                var signierterTeil = UpdateManifestSchreiber.SignierterTeil(manifest);
                datei = UpdateManifestSchreiber.Schreibe(manifest, [(schluessel.Kennung, schluessel.Signiere(signierterTeil))]);
                kennung = schluessel.KennungText;
            }

            var manifestZiel = Path.Combine(ausgabeOrdner, erwartet[..^".exe".Length] + ".manifest");
            var installerZiel = Path.Combine(ausgabeOrdner, erwartet);
            await File.WriteAllBytesAsync(manifestZiel, datei);
            File.Move(gebaut, installerZiel, overwrite: true);
            return new FertigesUpdatePaket(installerZiel, manifestZiel, kennung);
        }
        finally
        {
            if (!await KurzlebigerOrdner.LoeschenAsync(zwischen))
            {
                throw new IOException($"Ein nicht signierter Update-Installer ließ sich nicht löschen. Bitte nicht verwenden und den Ordner von Hand löschen: {zwischen}");
            }
        }
    }
}
