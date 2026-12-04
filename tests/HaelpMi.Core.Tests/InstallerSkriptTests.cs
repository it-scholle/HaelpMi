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
