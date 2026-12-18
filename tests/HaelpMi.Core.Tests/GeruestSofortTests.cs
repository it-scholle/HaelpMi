using System.Text.RegularExpressions;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Prüft am Quelltext, dass Fenster ihr Gerüst zeigen, bevor Daten, Agent oder Netz geantwortet haben (Regel „Gerüst sofort, Daten nachladen“).</summary>
public class GeruestSofortTests
{
    private static readonly string Root = FindRoot();

    private static readonly string[] Verzeichnisse =
    [
        "src/HaelpMi.UI/Windows",
        "src/HaelpMi.UI/Controls",
        "src/HaelpMi.Config",
        "src/HaelpMi.InstallCreator",
    ];

    // Datei (relativ) -> Grund. Die Liste darf nur schrumpfen.
    private static readonly Dictionary<string, string> BlockierenErlaubt = new()
    {
        ["src/HaelpMi.InstallCreator/App.xaml.cs"] = "Beim Beenden wird die Tresor-Abmeldung mit Zeitlimit abgewartet; kein Fenster mehr zu zeigen",
    };

    // Ausnahmen für „kein await vor dem ersten Fenster in OnStartup“. Die Liste darf nur schrumpfen.
    private static readonly Dictionary<string, string> WartenVorFensterErlaubt = new()
    {
        ["src/HaelpMi.Config/App.xaml.cs"] = "Agent-Ping (bis 1 s) läuft vor Dashboard und Konfigurationsfenster; Umbau siehe wartezeit-konzept.md, Inventar Nr. 13",
    };

    private static readonly Regex Blockierend = new(@"\.GetAwaiter\(\)\.GetResult\(\)|\.Result\b|\.Wait\(", RegexOptions.Compiled);

    private static IEnumerable<string> CodeDateien() =>
        Verzeichnisse
            .SelectMany(v => Directory.EnumerateFiles(Path.Combine(Root, v), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(f => Path.GetRelativePath(Root, f).Replace('\\', '/'));

    // Kommentare entfernen, damit Hinweise wie „war früher .GetAwaiter().GetResult()“ nicht zählen.
    private static string OhneKommentare(string code) =>
        Regex.Replace(code, @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);

    [Fact]
    public void FensterCode_BlockiertNichtSynchronAufAsync()
    {
        var funde = CodeDateien()
            .Where(d => !BlockierenErlaubt.ContainsKey(d))
            .Where(d => Blockierend.IsMatch(OhneKommentare(File.ReadAllText(Path.Combine(Root, d)))))
            .ToList();
        Assert.True(funde.Count == 0, $"Blockierendes Warten im Fenster-Code (Gerüst käme nicht sofort): {string.Join(", ", funde)}. Per await nachladen oder mit Grund in BlockierenErlaubt eintragen.");
    }

    [Fact]
    public void BlockierenErlaubt_EnthaeltNurNochBetroffeneDateien()
    {
        var erledigt = BlockierenErlaubt.Keys
            .Where(d => !Blockierend.IsMatch(OhneKommentare(File.ReadAllText(Path.Combine(Root, d)))))
            .ToList();
        Assert.True(erledigt.Count == 0, $"Von BlockierenErlaubt streichen: {string.Join(", ", erledigt)}");
    }

    [Theory]
    [InlineData("src/HaelpMi.Config/App.xaml.cs")]
    [InlineData("src/HaelpMi.InstallCreator/App.xaml.cs")]
    public void OnStartup_WartetNichtVorDemErstenFenster(string datei)
    {
        var wartetVorFenster = WartetVorErstemFenster(datei);
        if (WartenVorFensterErlaubt.TryGetValue(datei, out var grund))
        {
            Assert.True(wartetVorFenster, $"{datei} wartet nicht mehr vor dem Fenster; aus WartenVorFensterErlaubt streichen (Grund war: {grund}).");
        }
        else
        {
            Assert.False(wartetVorFenster, $"{datei}: In OnStartup steht ein await vor dem ersten Fenster. Fenster zuerst zeigen, Daten danach laden.");
        }
    }

    private static bool WartetVorErstemFenster(string datei)
    {
        var code = OhneKommentare(File.ReadAllText(Path.Combine(Root, datei)));
        var start = code.IndexOf("OnStartup(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{datei}: OnStartup nicht gefunden.");
        var rumpf = code[start..];
        var fenster = Regex.Match(rumpf, @"\.Show(Dialog)?\(\)|OpenAdminDashboardAsync\(");
        Assert.True(fenster.Success, $"{datei}: kein Fensteraufruf in OnStartup gefunden.");
        return rumpf[..fenster.Index].Contains("await ", StringComparison.Ordinal);
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HaelpMi.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden.");
    }
}
