using System.Text.RegularExpressions;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Prüft die Installer-Skripte (installer/*.iss, *.iss.inc) am Quelltext.
/// </summary>
public class InstallerSkriptTests
{
    private static readonly string InstallerOrdner = Path.Combine(FindRepoRoot(), "installer");

    /// <summary>
    /// MsgBox und TaskDialogMsgBox erscheinen auch bei /VERYSILENT /SUPPRESSMSGBOXES; eine Softwareverteilung wartet dann
    /// ewig auf OK. Nur die Suppressible-Varianten antworten im stillen Lauf selbst mit ihrer Standardantwort.
    /// </summary>
    [Fact]
    public void Meldungen_SindImStillenLaufUnterdrueckbar()
    {
        var nackt = new Regex(@"(?<![\w.])(MsgBox|TaskDialogMsgBox)\s*\(");
        var unterdrueckbar = 0;
        var fehler = new List<string>();
        foreach (var datei in Directory.EnumerateFiles(InstallerOrdner).Where(IstInnoSkript).Order(StringComparer.Ordinal))
        {
            var zeilen = File.ReadAllLines(datei);
            for (var i = 0; i < zeilen.Length; i++)
            {
                var code = OhneKommentar(zeilen[i]);
                unterdrueckbar += Regex.Matches(code, @"\bSuppressible(TaskDialog)?MsgBox\s*\(").Count;
                if (nackt.IsMatch(code))
                {
                    fehler.Add($"{Path.GetFileName(datei)}:{i + 1}: {zeilen[i].Trim()}");
                }
            }
        }

        Assert.True(unterdrueckbar > 0, "Keine SuppressibleMsgBox gefunden - Test an das Skript anpassen.");
        Assert.True(fehler.Count == 0,
            "Meldung ohne Standardantwort für den stillen Lauf; SuppressibleMsgBox bzw. SuppressibleTaskDialogMsgBox verwenden:\n" +
            string.Join("\n", fehler));
    }

    /// <summary>Ohne Meldung (/SUPPRESSMSGBOXES) steht der Grund für den Abbruch nur noch im Setup-Log.</summary>
    [Fact]
    public void StillerAbbruchDerErstinstallation_SchreibtGrundInsLog()
    {
        var init = Prozedur(InnoCode(), "InitializeSetup", "function");
        var zweig = init.IndexOf("if Result and WizardSilent() and not FileExists(", StringComparison.Ordinal);
        Assert.True(zweig >= 0, "Abbruch der stillen Erstinstallation in InitializeSetup nicht gefunden - Test an das Skript anpassen.");
        var rumpf = init[zweig..];
        rumpf = rumpf[..(rumpf.IndexOf("end;", StringComparison.Ordinal) + "end;".Length)];

        var log = rumpf.IndexOf("Log('Abbruch: ", StringComparison.Ordinal);
        var meldung = rumpf.IndexOf("SuppressibleMsgBox(", StringComparison.Ordinal);
        Assert.True(log >= 0 && meldung > log, $"Der Grund steht nicht vor der Meldung im Log:\n{rumpf}");
        Assert.Contains("Result := False;", rumpf);
    }

    /// <summary>
    /// Ohne Meldung (/SUPPRESSMSGBOXES) bleibt nur das Setup-Log. Es muss auch ohne /LOG entstehen, sonst ist der Abbruchgrund
    /// einer Softwareverteilung nicht mehr nachvollziehbar.
    /// </summary>
    [Theory]
    [InlineData("HaelpMi.iss")]
    [InlineData("HaelpMi-Admin.iss")]
    public void SetupLog_WirdAuchOhneLogSchalterGeschrieben(string skript)
    {
        var zeilen = File.ReadAllLines(Path.Combine(InstallerOrdner, skript)).Select(z => OhneKommentar(z).Trim()).ToList();
        var start = zeilen.IndexOf("[Setup]");
        Assert.True(start >= 0, $"[Setup] fehlt in {skript}.");
        var abschnitt = zeilen.Skip(start + 1).TakeWhile(z => !z.StartsWith('[')).ToList();

        Assert.Contains(abschnitt, z => Regex.IsMatch(z, @"^SetupLogging\s*=\s*yes$", RegexOptions.IgnoreCase));
    }

    /// <summary>
    /// Reparatur-Rückfrage und Downgrade-Sperre hängen daran, dass GetInstalledVersion den Uninstall-Schlüssel findet,
    /// den Inno aus AppId anlegt. In AppId= ist „{{“ das Escape für „{“, in einem Pascal-String im [Code] nicht.
    /// </summary>
    [Theory]
    [InlineData("HaelpMi.iss")]
    [InlineData("HaelpMi-Admin.iss")]
    public void GetInstalledVersion_LiestDenUninstallSchluesselDenInnoAnlegt(string skript)
    {
        var defines = IsppDefines();
        var schluesselName = Expandiere(AppIdVon(skript), defines).Replace("{{", "{", StringComparison.Ordinal);

        var treffer = Regex.Match(Prozedur(InnoCode(), "GetInstalledVersion", "function"), @"KeyPath := '([^']*)';");
        Assert.True(treffer.Success, "KeyPath in GetInstalledVersion nicht gefunden - Test an das Skript anpassen.");

        Assert.Equal($@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{schluesselName}_is1", Expandiere(treffer.Groups[1].Value, defines));
    }

    /// <summary>Mit einer anderen AppId erkennt der Installer bestehende Installationen nicht mehr als dasselbe Produkt.</summary>
    [Theory]
    [InlineData("HaelpMi.iss")]
    [InlineData("HaelpMi-Admin.iss")]
    public void AppId_BleibtUnveraendert(string skript)
    {
        Assert.Equal("{{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}", Expandiere(AppIdVon(skript), IsppDefines()));
    }

    private static string AppIdVon(string skript)
    {
        var zeile = File.ReadAllLines(Path.Combine(InstallerOrdner, skript))
            .Select(z => OhneKommentar(z).Trim())
            .FirstOrDefault(z => z.StartsWith("AppId=", StringComparison.OrdinalIgnoreCase));
        Assert.True(zeile is not null, $"AppId= fehlt in {skript}.");
        return zeile["AppId=".Length..].Trim();
    }

    /// <summary>
    /// #define-Werte aus HaelpMiCommon.iss.inc, soweit sie aus String-Literalen und schon bekannten Namen mit „+“
    /// bestehen (das deckt MyAppId ab); alles andere bleibt unaufgelöst.
    /// </summary>
    private static Dictionary<string, string> IsppDefines()
    {
        var defines = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var zeile in File.ReadAllLines(Path.Combine(InstallerOrdner, "HaelpMiCommon.iss.inc")))
        {
            var define = Regex.Match(zeile, @"^\s*#define\s+(\w+)\s+(.+?)\s*$");
            if (!define.Success)
            {
                continue;
            }

            var wert = new System.Text.StringBuilder();
            var aufgeloest = true;
            foreach (var teil in define.Groups[2].Value.Split('+').Select(t => t.Trim()))
            {
                if (teil.Length >= 2 && teil[0] == '"' && teil[^1] == '"')
                {
                    wert.Append(teil[1..^1]);
                }
                else if (defines.TryGetValue(teil, out var bekannt))
                {
                    wert.Append(bekannt);
                }
                else
                {
                    aufgeloest = false;
                    break;
                }
            }

            if (aufgeloest)
            {
                defines[define.Groups[1].Value] = wert.ToString();
            }
        }

        return defines;
    }

    private static string Expandiere(string text, Dictionary<string, string> defines) =>
        Regex.Replace(text, @"\{#(\w+)\}", m =>
        {
            Assert.True(defines.TryGetValue(m.Groups[1].Value, out var wert), $"#define {m.Groups[1].Value} nicht auflösbar - Test an das Skript anpassen.");
            return wert!;
        });

    private static string OhneKommentar(string zeile)
    {
        if (zeile.TrimStart().StartsWith(';'))
        {
            return string.Empty;
        }

        var kommentar = zeile.IndexOf("//", StringComparison.Ordinal);
        return kommentar < 0 ? zeile : zeile[..kommentar];
    }

    private static string InnoCode() => File.ReadAllText(Path.Combine(InstallerOrdner, "HaelpMiCommon.iss.inc"));

    private static string Prozedur(string code, string name, string art = "procedure")
    {
        var start = code.IndexOf($"{art} {name}(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{name} fehlt in HaelpMiCommon.iss.inc.");
        var ende = code.IndexOf("\nend;", start, StringComparison.Ordinal);
        Assert.True(ende > start, $"Ende von {name} (Zeile \"end;\") nicht gefunden.");
        return code[start..ende];
    }

    private static bool IstInnoSkript(string pfad) =>
        pfad.EndsWith(".iss", StringComparison.OrdinalIgnoreCase) || pfad.EndsWith(".iss.inc", StringComparison.OrdinalIgnoreCase);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HaelpMi.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden - Test muss im Repo-Checkout laufen.");
    }
}
