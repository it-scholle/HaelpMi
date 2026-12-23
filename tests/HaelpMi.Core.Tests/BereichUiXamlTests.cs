using System.Text.RegularExpressions;
using System.Xml.Linq;
using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Prüft am Quelltext, dass die Oberfläche des Bereichs „Updates“ keine eigenen Bildschirmtexte trägt und ihre Texte vorhanden sind.</summary>
public class BereichUiXamlTests
{
    private static readonly string Root = FindRoot();
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static readonly string[] Dateien =
    [
        "src/HaelpMi.UI/Controls/UpdatesTab.xaml",
        "src/HaelpMi.UI/Windows/UpdateDialogWindow.xaml",
        "src/HaelpMi.UI/Windows/UpdateImportWindow.xaml",
        "src/HaelpMi.UI/Windows/UpdateResultToastWindow.xaml",
    ];

    private static readonly string[] TextAttribute = ["Text", "Content", "Header", "ToolTip", "Title"];

    public static TheoryData<string> XamlDateien() => new(Dateien);

    [Theory]
    [MemberData(nameof(XamlDateien))]
    public void Xaml_HatKeineFestenBildschirmtexte(string datei)
    {
        var doc = XDocument.Load(Path.Combine(Root, datei));
        var feste = doc.Descendants()
            .SelectMany(e => e.Attributes().Where(a => TextAttribute.Contains(a.Name.LocalName) && !a.Value.StartsWith('{') && a.Value.Any(char.IsLetter)))
            .Select(a => $"{a.Name.LocalName}=\"{a.Value}\"")
            .ToList();
        Assert.True(feste.Count == 0, $"{datei}: feste Texte statt UpdateTexts: {string.Join(", ", feste)}");
    }

    [Theory]
    [MemberData(nameof(XamlDateien))]
    public void Xaml_HatKeineHexFarben(string datei) =>
        Assert.DoesNotMatch(new Regex("#[0-9A-Fa-f]{6,8}\\b"), File.ReadAllText(Path.Combine(Root, datei)));

    [Theory]
    [MemberData(nameof(XamlDateien))]
    public void Xaml_FensterWurzelNutztKeineStaticResource(string datei)
    {
        // Die eigenen Ressourcen des Fensters gelten noch nicht, wenn die Attribute der Wurzel gelesen werden; Hintergrund kommt aus dem Window-Stil.
        var root = XDocument.Load(Path.Combine(Root, datei)).Root!;
        var offen = root.Attributes().Where(a => a.Value.StartsWith("{StaticResource", StringComparison.Ordinal)).Select(a => a.Name.LocalName).ToList();
        Assert.True(offen.Count == 0, $"{datei}: Wurzel mit StaticResource ({string.Join(", ", offen)}) lässt das Fenster nicht öffnen.");
    }

    [Fact]
    public void Zustandssymbol_HatNamenKurzhilfeUndDrehtNurAufBindung()
    {
        var xaml = File.ReadAllText(Path.Combine(Root, "src/HaelpMi.UI/Windows/AdminDashboardWindow.xaml"));
        var code = File.ReadAllText(Path.Combine(Root, "src/HaelpMi.UI/Windows/AdminDashboardWindow.xaml.cs"));
        Assert.Contains("ToolTip=\"{Binding Update.Grund}\"", xaml);
        Assert.Contains("AutomationProperties.Name=\"{Binding Update.Name}\"", xaml);
        Assert.Contains("<DataTrigger Binding=\"{Binding Update.Dreht}\" Value=\"True\">", xaml);
        // Ohne Windows-Animationen steht das Symbol still.
        Assert.Contains("SystemParameters.ClientAreaAnimation", code);
    }

    [Fact]
    public void Dashboard_HatEinenReiterFuerGeraeteUndUpdates()
    {
        var xaml = File.ReadAllText(Path.Combine(Root, "src/HaelpMi.UI/Windows/AdminDashboardWindow.xaml"));
        var code = File.ReadAllText(Path.Combine(Root, "src/HaelpMi.UI/Windows/AdminDashboardWindow.xaml.cs"));
        Assert.Contains("<ctl:UpdatesTab x:Name=\"UpdatesTabContent\"", xaml);
        Assert.DoesNotContain("UpdatesTabItem", xaml);
        Assert.DoesNotContain("UpdateAllButton", xaml);
        Assert.DoesNotContain("ReleaseVersionButton", xaml);
        Assert.DoesNotContain("_heldUpdateRolloutLock", code);
    }

    [Fact]
    public void BasedOnTypeVerweise_HabenEinenImplizitenStil()
    {
        var ui = Path.Combine(Root, "src/HaelpMi.UI");
        var alle = Directory.EnumerateFiles(ui, "*.xaml", SearchOption.AllDirectories).ToList();
        var definiert = alle
            .Where(f => f.Contains($"{Path.DirectorySeparatorChar}Styles{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "<Style\\s+TargetType=\"([A-Za-z]+)\"(?![^>]*x:Key)").Select(m => m.Groups[1].Value))
            .ToHashSet();
        var fehlend = alle
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "BasedOn=\"\\{StaticResource \\{x:Type ([A-Za-z]+)\\}\\}\"").Select(m => (Datei: Path.GetFileName(f), Typ: m.Groups[1].Value)))
            .Where(x => !definiert.Contains(x.Typ))
            .ToList();
        Assert.True(fehlend.Count == 0, $"BasedOn auf Typ ohne impliziten Stil (WPF wirft beim Laden): {string.Join(", ", fehlend.Select(x => $"{x.Datei}:{x.Typ}"))}");
    }

    [Fact]
    public void ReiterUpdates_HatKeineAusklappfelder()
    {
        var doc = XDocument.Load(Path.Combine(Root, "src/HaelpMi.UI/Controls/UpdatesTab.xaml"));
        Assert.Empty(doc.Descendants(Presentation + "Expander"));
    }

    [Fact]
    public void ReiterUpdates_HatKeinenAktualisierenKnopf_UndBeobachtetDieBerichte()
    {
        var xaml = File.ReadAllText(Path.Combine(Root, "src/HaelpMi.UI/Controls/UpdatesTab.xaml"));
        var code = File.ReadAllText(Path.Combine(Root, "src/HaelpMi.UI/Controls/UpdatesTab.xaml.cs"));
        Assert.DoesNotContain("RefreshButton", xaml);
        Assert.DoesNotContain("RefreshButton", code);
        Assert.Contains("new FileChangeWatcher(ReportsFilePath)", code);
        Assert.Contains("\"reports.json\"", code);
        // Änderung während des Ladens wird vorgemerkt statt verworfen.
        Assert.Contains("_reloadRequested = true;", code);
        Assert.Contains("_reportsWatcher?.Dispose();", code);
    }

    [Fact]
    public void VersionsSpalte_HeisstVersion()
    {
        Assert.Equal("Version", UpdateTexts.Get("Overview.ColUpdate"));
        Assert.Equal("Aktualisieren", UpdateTexts.Get("Btn.Update"));
    }

    [Fact]
    public void Kopieren_LaeuftNurUeberClipboardCopier()
    {
        foreach (var datei in Directory.EnumerateFiles(Path.Combine(Root, "src/HaelpMi.UI"), "Update*.xaml.cs", SearchOption.AllDirectories)
                     .Append(Path.Combine(Root, "src/HaelpMi.UI/Controls/UpdatesTab.xaml.cs")))
        {
            Assert.DoesNotMatch(new Regex("Clipboard\\.(SetText|SetDataObject)"), File.ReadAllText(datei));
        }
    }

    [Fact]
    public void AlleVonDerOberflaecheGenutztenTexteGibtEs()
    {
        var schluessel = Directory.EnumerateFiles(Path.Combine(Root, "src/HaelpMi.UI"), "*.cs", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f).StartsWith("Update", StringComparison.Ordinal))
            .Append(Path.Combine(Root, "src/HaelpMi.UI/Controls/UpdatesTab.xaml.cs"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "\"((?:Import|Trust|Btn|Technical|Overview|Audit|Intro)\\.[A-Za-z0-9.]+)\"").Select(m => m.Groups[1].Value))
            .Distinct();
        var vorhanden = UpdateTexts.Keys().ToHashSet();
        Assert.All(schluessel, k => Assert.Contains(k, vorhanden));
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
