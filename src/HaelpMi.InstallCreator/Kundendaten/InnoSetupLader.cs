using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>
/// Lädt die getestete Inno-Setup-Version von der offiziellen Quelle, prüft die fest hinterlegte SHA-256
/// und installiert sie ohne Adminrechte in ein Creator-eigenes Verzeichnis. Eine vorhandene Installation
/// wird nie angefasst.
/// </summary>
internal sealed class InnoSetupLader
{
    /// <summary>Feste Zuordnung Version → Datei, Quelle und Prüfsumme (SHA-256, Kleinbuchstaben).</summary>
    internal sealed record Quelle(string Version, string Dateiname, string Url, string Sha256);

    // Prüfsumme: selbst berechnet und mit dem Digest des GitHub-Releases is-7_1_1 (jrsoftware/issrc) verglichen;
    // jrsoftware.org/isdl.php verlinkt genau diese Datei.
    public static readonly IReadOnlyList<Quelle> Quellen =
    [
        new("7.1.1", "innosetup-7.1.1-x64.exe",
            "https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe",
            "8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0"),
    ];

    // ANNAHME: Platzhaltertexte, bis Hannes sie freigibt.
    public const string MeldungLaedt = "Inno Setup {0} wird von jrsoftware.org geladen ({1}) ...";
    public const string MeldungFertig = "Inno Setup {0} ist installiert: {1}";
    public const string MeldungPruefsummeFalsch = "Die geladene Datei hat eine falsche Prüfsumme und wurde verworfen.";
    public const string MeldungLadenFehlgeschlagen = "Inno Setup konnte nicht geladen werden ({0}).";
    public const string MeldungInstallationFehlgeschlagen = "Die Installation von Inno Setup ist fehlgeschlagen ({0}).";

    private const string Marker = ".haelpmi-geladen";

    private readonly IReadOnlyList<Quelle> _quellen;
    private readonly string _wurzel;
    private readonly Func<string, string, CancellationToken, Task> _herunterladen;
    private readonly Func<string, IReadOnlyList<string>, CancellationToken, Task<int>> _ausfuehren;

    public InnoSetupLader(
        string wurzel,
        Func<string, string, CancellationToken, Task>? herunterladen = null,
        Func<string, IReadOnlyList<string>, CancellationToken, Task<int>>? ausfuehren = null,
        IReadOnlyList<Quelle>? quellen = null)
    {
        _quellen = quellen ?? Quellen;
        _wurzel = wurzel;
        _herunterladen = herunterladen ?? HttpHerunterladenAsync;
        _ausfuehren = ausfuehren ?? ProzessAusfuehrenAsync;
    }

    public static string StandardWurzel() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaelpMi-InstallCreator", "inno");

    public string ZielOrdner(string version) => Path.Combine(_wurzel, version);

    public string IsccPfad(string version) => Path.Combine(ZielOrdner(version), "ISCC.exe");

    public sealed record Ergebnis(string? IsccPfad, string? Fehler);

    /// <summary>Liefert den Pfad zu ISCC.exe der Version, ggf. nach dem Laden; sonst eine Fehlermeldung (Rückfall: Abbruch im Aufrufer).</summary>
    public async Task<Ergebnis> BereitstellenAsync(string version, Action<string> log, CancellationToken abbruch = default)
    {
        var quelle = _quellen.FirstOrDefault(q => q.Version == version);
        if (quelle is null)
        {
            return new Ergebnis(null, $"Für Inno Setup {version} ist keine Quelle hinterlegt.");
        }

        var iscc = IsccPfad(version);
        // Nur ein vom Lader vollständig angelegter Stand zählt; ein Rest eines abgebrochenen Installers nicht.
        if (File.Exists(iscc) && File.Exists(Path.Combine(ZielOrdner(version), Marker)))
        {
            return new Ergebnis(iscc, null);
        }

        // Ein vorhandener, aber unvollständiger Zielordner wird nicht überschrieben: lieber abbrechen als fremde Dateien mischen.
        var ziel = ZielOrdner(version);
        if (Directory.Exists(ziel) && Directory.EnumerateFileSystemEntries(ziel).Any())
        {
            return new Ergebnis(null, $"Der Ordner {ziel} existiert schon, enthält aber kein ISCC.exe. Bitte den Ordner löschen und neu versuchen.");
        }

        Directory.CreateDirectory(_wurzel);
        var datei = Path.Combine(_wurzel, quelle.Dateiname + ".tmp-" + Guid.NewGuid().ToString("N"));
        try
        {
            log(string.Format(MeldungLaedt, version, quelle.Url));
            try
            {
                await _herunterladen(quelle.Url, datei, abbruch);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException or UnauthorizedAccessException)
            {
                return new Ergebnis(null, string.Format(MeldungLadenFehlgeschlagen, ex.Message));
            }

            bool summeOk;
            try
            {
                summeOk = PruefsummeStimmt(datei, quelle.Sha256);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new Ergebnis(null, string.Format(MeldungLadenFehlgeschlagen, ex.Message));
            }
            if (!summeOk)
            {
                return new Ergebnis(null, MeldungPruefsummeFalsch);
            }

            // Pro Nutzer, ohne Adminrechte; Zielordner gehört dem Creator.
            string[] argumente =
            [
                "/CURRENTUSER", "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", $"/DIR={ziel}",
            ];
            int exitCode;
            try
            {
                exitCode = await _ausfuehren(datei, argumente, abbruch);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                ZielAufraeumen(ziel);
                return new Ergebnis(null, string.Format(MeldungInstallationFehlgeschlagen, ex.Message));
            }
            if (exitCode != 0 || !File.Exists(iscc))
            {
                ZielAufraeumen(ziel);
                return new Ergebnis(null, string.Format(MeldungInstallationFehlgeschlagen, $"Exitcode {exitCode}"));
            }

            await File.WriteAllTextAsync(Path.Combine(ziel, Marker), quelle.Sha256, abbruch);
            log(string.Format(MeldungFertig, version, iscc));
            return new Ergebnis(iscc, null);
        }
        finally
        {
            try
            {
                File.Delete(datei);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Die Datei ist nur ein Zwischenstand im Creator-eigenen Ordner; ein Rest stört nicht.
            }
        }
    }

    // Der Zielordner war vor dem Lauf nicht vorhanden oder leer, gehört also dem Lader.
    private static void ZielAufraeumen(string ziel)
    {
        try
        {
            if (Directory.Exists(ziel))
            {
                Directory.Delete(ziel, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Bleibt ein Rest, meldet der nächste Lauf den Ordner mit Lösch-Hinweis.
        }
    }

    internal static bool PruefsummeStimmt(string datei, string erwartetHex)
    {
        using var stream = File.OpenRead(datei);
        var ist = Convert.ToHexString(SHA256.HashData(stream));
        return string.Equals(ist, erwartetHex, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task HttpHerunterladenAsync(string url, string ziel, CancellationToken abbruch)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        using var antwort = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, abbruch);
        antwort.EnsureSuccessStatusCode();
        await using var quelle = await antwort.Content.ReadAsStreamAsync(abbruch);
        await using var datei = File.Create(ziel);
        await quelle.CopyToAsync(datei, abbruch);
    }

    private static async Task<int> ProzessAusfuehrenAsync(string exe, IReadOnlyList<string> argumente, CancellationToken abbruch)
    {
        var info = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in argumente)
        {
            info.ArgumentList.Add(argument);
        }
        using var prozess = Process.Start(info) ?? throw new InvalidOperationException("Prozess ließ sich nicht starten.");
        await prozess.WaitForExitAsync(abbruch);
        return prozess.ExitCode;
    }
}
