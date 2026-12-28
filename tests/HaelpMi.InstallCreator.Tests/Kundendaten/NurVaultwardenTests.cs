using System.IO;
using System.Text.Json;
using HaelpMi.InstallCreator.Controls;
using HaelpMi.InstallCreator.Kundendaten;
using HaelpMi.InstallCreator.Licensing;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

/// <summary>Vaultwarden ist der einzige Speicher: Übernehmen, Weiterarbeiten und Bauen hinterlassen lokal nichts.</summary>
public sealed class NurVaultwardenTests : IDisposable
{
    private const string Kundenname = "Musterwerk Einmalig";

    private readonly string _wurzel = Directory.CreateTempSubdirectory("haelpmi-nur-vw-").FullName;
    private readonly TresorServer _server = new();

    public void Dispose() => Directory.Delete(_wurzel, recursive: true);

    [Fact]
    public async Task NachImportLizenzUndBuild_LiegtKeineDateiMitKundendatenAufDerPlatte()
    {
        var altOrdner = Directory.CreateDirectory(Path.Combine(_wurzel, "alt")).FullName;
        var ausgabe = Directory.CreateDirectory(Path.Combine(_wurzel, "Output")).FullName;
        var altesPaar = AltdatenSchreiben(altOrdner);
        var appDatenVorher = AppDaten();

        // Übernehmen: aus den alten Dateien direkt in den Tresor.
        var rechner = await TestRechner.AnmeldenAsync(_server);
        var alt = Altdaten.Lesen(altOrdner);
        var dateienVorher = Dateien();
        await rechner.Speicher.AendernAsync(d => AltdatenImport.Zusammenfuehren(alt, d));
        Assert.Equal(dateienVorher, Dateien());
        await rechner.Speicher.LadenAsync();
        Assert.True(AltdatenImport.Pruefen(alt, rechner.Speicher.Daten).Ok);
        Assert.Empty(SicheresLoeschen.Loeschen(alt.Dateien));

        // Weiterarbeiten auf einem anderen Rechner, der die alten Dateien nie hatte.
        var anderer = await TestRechner.AnmeldenAsync(_server);
        Kundenkreis? gebaut = null;
        var installer = await InstallerAblauf.ErstellenAsync(anderer.Speicher,
            new InstallerAuftrag(false, 10001, Kundenname, altesPaar.CustomerGroupId, "1.0.0"), ausgabe, _wurzel, _ => Task.FromResult(true), (kreis, _, ordner) =>
            {
                gebaut = kreis;
                File.WriteAllText(Path.Combine(ordner, "HaelpMi-Setup-Admin.exe"), "Installer");
                return Task.FromResult(true);
            });
        var lizenz = new LicenseRegistryEntry(
            Guid.NewGuid(), altesPaar.CustomerGroupId, LicenseTier.S, 25, DateTime.UtcNow, DateTime.UtcNow.AddYears(1), "HAELPMI1.erfunden");
        await anderer.Speicher.AendernAsync(d =>
        {
            d.LizenzEintragen(false, lizenz);
            return true;
        });

        Assert.Equal(altesPaar.PublicKeyHex, gebaut!.PublicKeyHex);
        Assert.False(gebaut.KundeNeu || gebaut.SchluesselNeu);
        Assert.Equal([installer!.Pfad], Dateien());
        Assert.Equal(appDatenVorher, AppDaten());

        // Alles ist im Tresor, für jeden weiteren Rechner.
        var imTresor = (await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv;
        Assert.Equal(altesPaar, Assert.Single(imTresor.Schluesselpaare));
        Assert.Equal(lizenz, Assert.Single(imTresor.Lizenzen));
        Assert.Single(imTresor.Builds);
        Assert.Equal(altesPaar.CustomerGroupId, Assert.Single(imTresor.Vertrauen).CustomerGroupId);
        Assert.Equal(10002, imTresor.NaechsteNummer());
    }

    private static LicenseKeyPairEntry AltdatenSchreiben(string ordner)
    {
        var kunde = new CustomerRegistryEntry(10001, Guid.NewGuid(), Kundenname, new DateTime(2026, 1, 2), null);
        var (privat, oeffentlich) = LicenseFileSigner.GenerateKeyPair();
        var paar = new LicenseKeyPairEntry(kunde.CustomerGroupId, Convert.ToBase64String(privat), oeffentlich, kunde.ErstelltAm);
        File.WriteAllText(Path.Combine(ordner, Altdaten.KundenDatei), JsonSerializer.Serialize(new[] { kunde }));
        File.WriteAllText(Path.Combine(ordner, Altdaten.SchluesselDatei), JsonSerializer.Serialize(new[] { paar }));
        return paar;
    }

    private List<string> Dateien() => Directory.GetFiles(_wurzel, "*", SearchOption.AllDirectories).Order().ToList();

    /// <summary>Alter und neuer Ordner des InstallCreators; crash.log können parallel laufende Tests schreiben.</summary>
    private static List<string> AppDaten() => new[] { Altdaten.StandardOrdner, Einstellungen.StandardOrdner }
        .Where(Directory.Exists)
        .SelectMany(o => Directory.GetFiles(o, "*", SearchOption.AllDirectories))
        .Where(p => Path.GetFileName(p) != "crash.log")
        .Order().ToList();
}
