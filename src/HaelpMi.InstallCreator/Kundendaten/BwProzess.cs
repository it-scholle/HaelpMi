using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Bewusst kein record: Dessen ToString() würde die Ausgabe mit Tresorinhalten enthalten.</summary>
internal sealed class BwErgebnis(int exitCode, string ausgabe, string fehler)
{
    public bool Ok => exitCode == 0;
    public string Ausgabe => ausgabe;
    public string Fehler => fehler;
}

internal interface IBwProzess
{
    /// <param name="geheim">Umgebungsvariablen nur für diesen einen Kindprozess.</param>
    /// <param name="eingabe">Wird über stdin übergeben, nie als Argument.</param>
    Task<BwErgebnis> AusfuehrenAsync(IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim = null, string? eingabe = null);
}

/// <summary>Startet die offizielle Bitwarden-CLI.</summary>
internal sealed class BwProzess(string programm, string datenOrdner, TimeSpan zeitlimit) : IBwProzess
{
    // Könnten Tresorinhalte in die Ausgabe schreiben, bw umleiten oder die Zertifikatsprüfung abschalten.
    private static readonly string[] EntfernteVariablen = ["NODE_OPTIONS", "NODE_DEBUG", "NODE_TLS_REJECT_UNAUTHORIZED"];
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

    public async Task<BwErgebnis> AusfuehrenAsync(IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim = null, string? eingabe = null)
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
        UmgebungSetzen(start.Environment, geheim);

        using var prozess = new Process { StartInfo = start };
        try
        {
            prozess.Start();
        }
        catch (Win32Exception)
        {
            throw new TresorException($"Die Bitwarden-CLI ({programm}) ließ sich nicht starten. Bitte neu installieren: winget install Bitwarden.CLI");
        }

        using var abbruch = new CancellationTokenSource(zeitlimit);
        try
        {
            var ausgabe = prozess.StandardOutput.ReadToEndAsync(abbruch.Token);
            var fehler = prozess.StandardError.ReadToEndAsync(abbruch.Token);
            await EingabeSendenAsync(prozess, eingabe, abbruch.Token);
            await prozess.WaitForExitAsync(abbruch.Token);
            return new BwErgebnis(prozess.ExitCode, await ausgabe, await fehler);
        }
        catch (OperationCanceledException)
        {
            Beenden(prozess);
            throw new TresorException(
                $"Vaultwarden hat nach {zeitlimit.TotalSeconds:0} Sekunden nicht geantwortet. Bitte Netzwerk bzw. VPN prüfen und noch einmal versuchen.");
        }
    }

    private void UmgebungSetzen(IDictionary<string, string?> umgebung, IReadOnlyDictionary<string, string>? geheim)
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

    private static void Beenden(Process prozess)
    {
        try
        {
            prozess.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Bereits beendet.
        }
    }
}
