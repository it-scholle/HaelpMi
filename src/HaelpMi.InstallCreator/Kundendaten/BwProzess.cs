using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Bewusst kein record: Dessen ToString() würde die Ausgabe mit Tresorinhalten enthalten.</summary>
internal sealed class BwErgebnis(int exitCode, string ausgabe, string fehler)
{
    public bool Ok => exitCode == 0;
    public string Ausgabe => ausgabe;
    public string Fehler => fehler;
}

/// <param name="Name">Dateiname ohne Pfad; unter ihm erscheint der Anhang im Tresor.</param>
/// <param name="Inhalt">Landet für die Dauer des Befehls auf der Platte, muss also schon verschlüsselt sein.</param>
internal sealed record BwAnhang(string Name, string Inhalt);

internal interface IBwProzess
{
    /// <param name="geheim">Umgebungsvariablen nur für diesen einen Kindprozess.</param>
    /// <param name="eingabe">Wird über stdin übergeben, nie als Argument.</param>
    /// <param name="anhang">Wird als Datei abgelegt, mit „--file“ übergeben und danach gelöscht.</param>
    Task<BwErgebnis> AusfuehrenAsync(
        IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim = null, string? eingabe = null, BwAnhang? anhang = null);

    /// <summary>Bricht einen gerade laufenden Befehl ab; der nächste Aufruf ist wieder möglich.</summary>
    void Abbrechen();

    /// <summary>Verwirft Anmeldung, Server-Adresse und Tresor-Kopie; nur die Gerätekennung bleibt.</summary>
    Task ZustandVerwerfenAsync();
}

/// <summary>
/// Startet die offizielle Bitwarden-CLI. bw legt seinen Zustand (Anmeldung und verschlüsselte Tresor-Kopie)
/// immer in einer Datei ab. Damit nichts davon auf der Platte bleibt, liegt er zwischen den Aufrufen nur im
/// Arbeitsspeicher; die Datei gibt es nur, solange ein bw-Befehl läuft.
/// </summary>
/// <param name="tempOrdner">Hier entsteht je Aufruf ein eigener Ordner, der danach gelöscht wird.</param>
/// <param name="geraeteId">Ohne feste Kennung hielte Vaultwarden jeden Start für ein neues Gerät.</param>
internal sealed class BwProzess(string programm, string tempOrdner, Guid geraeteId, TimeSpan zeitlimit) : IBwProzess
{
    internal const string OrdnerVorsilbe = "haelpmi-bw-";
    internal const string ZustandsDatei = "data.json";

    private const string Abgebrochen = "Der Vorgang wurde abgebrochen.";

    // Schlüssel der Gerätekennung in der Zustandsdatei von bw (APP_ID_KEY im Quelltext der Clients).
    private const string GeraeteSchluessel = "global_applicationId_appId";

    private readonly SemaphoreSlim _sperre = new(1, 1);
    private readonly List<string> _nichtGeloescht = [];
    private volatile CancellationTokenSource? _laufend;
    private byte[] _zustand = Anfangszustand(geraeteId);

    private static byte[] Anfangszustand(Guid geraeteId) =>
        JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string> { [GeraeteSchluessel] = geraeteId.ToString() });

    // Könnten Tresorinhalte in die Ausgabe schreiben, bw umleiten oder die Zertifikatsprüfung abschalten.
    private static readonly string[] EntfernteVariablen = ["NODE_OPTIONS", "NODE_DEBUG", "NODE_TLS_REJECT_UNAUTHORIZED"];
    private static readonly TimeSpan BeendenZeitlimit = TimeSpan.FromSeconds(5);
    private static readonly string[] EntfernteVorsilben = ["BW_", "BITWARDENCLI_"];

    /// <summary>Nur bw.exe, nicht bw.cmd (npm): Batch-Dateien werten Sonderzeichen in Argumenten aus.</summary>
    public static string? Finden(string? pfadVariable, string lokaleAppDaten)
    {
        var name = OperatingSystem.IsWindows() ? "bw.exe" : "bw";
        // winget legt die Verknüpfung hier ab; im PATH steht der Ordner erst nach einer neuen Windows-Anmeldung.
        var wingetLinks = Path.Combine(lokaleAppDaten, "Microsoft", "WinGet", "Links");
        return (pfadVariable ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(Path.IsPathFullyQualified)
            .Append(wingetLinks)
            .Select(ordner => Path.Combine(ordner, name))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>Entfernt, was nach einem Absturz oder Stromausfall mitten in einem bw-Befehl liegen blieb.</summary>
    /// <param name="mindestalter">Länger als das Zeitlimit eines Befehls, sonst träfe es einen zweiten laufenden InstallCreator.</param>
    /// <returns>Ordner, die sich nicht löschen ließen.</returns>
    public static async Task<List<string>> ResteLoeschenAsync(string tempOrdner, TimeSpan mindestalter)
    {
        List<string> geblieben = [];
        foreach (var ordner in KurzlebigerOrdner.Eigene(tempOrdner, OrdnerVorsilbe))
        {
            if (DateTime.UtcNow - Directory.GetCreationTimeUtc(ordner) >= mindestalter && !await KurzlebigerOrdner.LoeschenAsync(ordner))
            {
                geblieben.Add(ordner);
            }
        }
        return geblieben;
    }

    public void Abbrechen()
    {
        try
        {
            _laufend?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Der Befehl war gerade fertig.
        }
    }

    public async Task ZustandVerwerfenAsync()
    {
        await _sperre.WaitAsync().ConfigureAwait(false);
        _zustand = Anfangszustand(geraeteId);
        _sperre.Release();
    }

    // Task.Run: Beim Beenden wartet der UI-Thread. Liefe das Aufräumen dort weiter, blieben Sperre und Datenordner zurück.
    public Task<BwErgebnis> AusfuehrenAsync(
        IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim = null, string? eingabe = null, BwAnhang? anhang = null) =>
        Task.Run(() => MitZustandAsync(argumente, geheim, eingabe, anhang));

    private async Task<BwErgebnis> MitZustandAsync(
        IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim, string? eingabe, BwAnhang? anhang)
    {
        await _sperre.WaitAsync();
        // Schon vor dem Prozessstart, sonst ginge ein Abbruch in dieser Phase verloren.
        using var abbruch = new CancellationTokenSource();
        _laufend = abbruch;
        var ordner = KurzlebigerOrdner.NeuerPfad(tempOrdner, OrdnerVorsilbe);
        try
        {
            PortableInstallationAblehnen();
            Directory.CreateDirectory(ordner);
            var datei = Path.Combine(ordner, ZustandsDatei);
            await File.WriteAllBytesAsync(datei, _zustand);
            if (anhang is not null)
            {
                var anhangDatei = Path.Combine(ordner, anhang.Name);
                await File.WriteAllTextAsync(anhangDatei, anhang.Inhalt);
                argumente = [.. argumente, "--file", anhangDatei];
            }
            var ergebnis = await StartenAsync(ordner, argumente, geheim, eingabe, abbruch.Token);
            // Nach einem Abbruch (Ausnahme) gilt der alte Zustand weiter: Die Datei kann halb geschrieben sein.
            _zustand = await File.ReadAllBytesAsync(datei);
            return ergebnis;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new TresorException($"Die Bitwarden-CLI kann im Ordner für temporäre Dateien nicht arbeiten. Bitte freien Speicherplatz und Schreibrechte prüfen: {tempOrdner}");
        }
        finally
        {
            _laufend = null;
            // Ein gesperrter Ordner kommt beim nächsten Aufruf wieder dran, spätestens beim nächsten Start.
            _nichtGeloescht.Add(ordner);
            foreach (var rest in _nichtGeloescht.ToList())
            {
                if (await KurzlebigerOrdner.LoeschenAsync(rest))
                {
                    _nichtGeloescht.Remove(rest);
                }
            }
            _sperre.Release();
        }
    }

    /// <summary>Ein Ordner „bw-data“ neben der CLI hat Vorrang vor BITWARDENCLI_APPDATA_DIR; der Tresor läge dauerhaft dort.</summary>
    private void PortableInstallationAblehnen()
    {
        // Ein fehlendes Programm meldet StartenAsync.
        var ziel = File.Exists(programm) ? File.ResolveLinkTarget(programm, returnFinalTarget: true)?.FullName ?? programm : programm;
        var portabel = new[] { programm, ziel }.Select(p => Path.Combine(Path.GetDirectoryName(p)!, "bw-data")).FirstOrDefault(Directory.Exists);
        if (portabel is not null)
        {
            throw new TresorException(
                $"Diese Bitwarden-CLI speichert ihre Daten dauerhaft neben dem Programm. Bitte den Ordner umbenennen oder die CLI mit „winget install Bitwarden.CLI“ installieren: {portabel}");
        }
    }

    private async Task<BwErgebnis> StartenAsync(
        string datenOrdner, IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim, string? eingabe, CancellationToken abbrechen)
    {
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        var start = new ProcessStartInfo(programm)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = utf8,
            StandardOutputEncoding = utf8,
            StandardErrorEncoding = utf8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in argumente)
        {
            start.ArgumentList.Add(argument);
        }
        UmgebungSetzen(start.Environment, datenOrdner, geheim);

        if (abbrechen.IsCancellationRequested)
        {
            throw new TresorException(Abgebrochen);
        }
        using var prozess = new Process { StartInfo = start };
        try
        {
            prozess.Start();
        }
        catch (Win32Exception)
        {
            throw new TresorException($"Die Bitwarden-CLI ({programm}) ließ sich nicht starten. Bitte neu installieren: winget install Bitwarden.CLI");
        }

        using var ende = CancellationTokenSource.CreateLinkedTokenSource(abbrechen);
        ende.CancelAfter(zeitlimit);
        try
        {
            var ausgabe = prozess.StandardOutput.ReadToEndAsync(ende.Token);
            var fehler = prozess.StandardError.ReadToEndAsync(ende.Token);
            await EingabeSendenAsync(prozess, eingabe, ende.Token);
            await prozess.WaitForExitAsync(ende.Token);
            return new BwErgebnis(prozess.ExitCode, await ausgabe, await fehler);
        }
        catch (OperationCanceledException)
        {
            await BeendenAsync(prozess);
            throw new TresorException(abbrechen.IsCancellationRequested
                ? Abgebrochen
                : $"Vaultwarden hat nach {zeitlimit.TotalSeconds:0} Sekunden nicht geantwortet. Bitte Netzwerk bzw. VPN prüfen und noch einmal versuchen.");
        }
    }

    private static void UmgebungSetzen(IDictionary<string, string?> umgebung, string datenOrdner, IReadOnlyDictionary<string, string>? geheim)
    {
        var entfernen = umgebung.Keys.Where(k =>
            EntfernteVariablen.Contains(k, StringComparer.OrdinalIgnoreCase) ||
            EntfernteVorsilben.Any(v => k.StartsWith(v, StringComparison.OrdinalIgnoreCase))).ToList();
        foreach (var name in entfernen)
        {
            umgebung.Remove(name);
        }

        // Eigener Datenordner: Eine Anmeldung der Person in ihrer normalen bw-CLI bleibt unberührt.
        umgebung["BITWARDENCLI_APPDATA_DIR"] = datenOrdner;
        umgebung["BW_NOINTERACTION"] = "true";
        foreach (var (name, wert) in geheim ?? new Dictionary<string, string>())
        {
            umgebung[name] = wert;
        }
    }

    private static async Task EingabeSendenAsync(Process prozess, string? eingabe, CancellationToken abbruch)
    {
        try
        {
            if (eingabe is not null)
            {
                await prozess.StandardInput.WriteAsync(eingabe.AsMemory(), abbruch);
            }
            prozess.StandardInput.Close();
        }
        catch (IOException)
        {
            // bw hat sich vor dem Lesen beendet; Exit-Code und Fehlerausgabe nennen den Grund.
        }
    }

    private static async Task BeendenAsync(Process prozess)
    {
        try
        {
            prozess.Kill(entireProcessTree: true);
            // Vorher ließe sich der Datenordner nicht löschen, oder bw legte ihn noch einmal an.
            using var warten = new CancellationTokenSource(BeendenZeitlimit);
            await prozess.WaitForExitAsync(warten.Token);
        }
        catch (OperationCanceledException)
        {
            // Das Löschen des Datenordners versucht es trotzdem; den Rest übernimmt der nächste Start.
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Bereits beendet.
        }
    }
}
