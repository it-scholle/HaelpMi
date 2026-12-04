using System.Xml.Linq;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Prüft am XAML-Quelltext, dass Listen und Auswahlfelder zugängliche Namen haben (AGENTS.md,
/// „UI“, Barrierefreiheit). Ohne <c>AutomationProperties.Name</c> am Eintrag nennt UI Automation
/// (und damit ein Screenreader) den Eintrag nach <c>ToString()</c> des Datenobjekts, also nach
/// dem Typnamen oder allen Feldern eines Records; <c>DisplayMemberPath</c> und Vorlagen ändern
/// daran nichts.
/// </summary>
public class BarrierefreiheitXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string[] Projekte = ["HaelpMi.UI", "HaelpMi.Config", "HaelpMi.Agent"];

    private static readonly HashSet<string> ListenSteuerelemente =
        ["ListBox", "ListView", "ComboBox", "TreeView", "ItemsControl", "DataGrid"];

    // Diese Elemente direkt im Steuerelement heißen, die Einträge stehen fest im XAML und haben
    // dort ihren Text; ihre Einträge prüft nur Eintraege_HabenZugaenglichenNamen nicht.
    private static readonly HashSet<string> FesteEintraege =
        ["ListBoxItem", "ListViewItem", "ComboBoxItem", "TreeViewItem"];

    private static readonly string RepoRoot = FindRepoRoot();

    public static TheoryData<string> Listen() => Daten(AlleListen());

    public static TheoryData<string> ListenMitGebundenenEintraegen() =>
        Daten(AlleListen().Where(x => !x.Element.Elements().Any(k => FesteEintraege.Contains(k.Name.LocalName))));

    private static TheoryData<string> Daten(IEnumerable<(string Datei, XElement Element)> listen)
    {
        var daten = new TheoryData<string>();
        foreach (var (datei, element) in listen)
        {
            daten.Add(Bezeichnung(datei, element));
        }

        return daten;
    }

    [Fact]
    public void ProjekteEnthaltenListen()
    {
        // Schutz gegen einen stillen Leerlauf, falls sich Pfade oder Namespaces ändern.
        Assert.True(AlleListen().Count() >= 10, "Keine oder zu wenige Listen im XAML gefunden; Pfade prüfen.");
    }

    [Theory]
    [MemberData(nameof(ListenMitGebundenenEintraegen))]
    public void Eintraege_HabenZugaenglichenNamen(string liste)
    {
        var (datei, element) = Finde(liste);
        var stil = Eintragsstil(datei, element);

        Assert.True(stil is not null && SetztAutomationName(datei, stil),
            $"{liste}: Einträge ohne zugänglichen Namen. ItemContainerStyle mit "
            + "<Setter Property=\"AutomationProperties.Name\" Value=\"{Binding …}\" /> setzen.");
    }

    [Theory]
    [MemberData(nameof(Listen))]
    public void Liste_HatZugaenglichenNamen(string liste)
    {
        var (_, element) = Finde(liste);
        var name = (string?)element.Attribute("AutomationProperties.Name");
        var bezug = element.Attribute("AutomationProperties.LabeledBy");

        Assert.True(!string.IsNullOrWhiteSpace(name) || bezug is not null,
            $"{liste}: Liste ohne zugänglichen Namen. AutomationProperties.Name oder LabeledBy setzen.");
    }

    private static IEnumerable<(string Datei, XElement Element)> AlleListen() =>
        Projekte
            .Select(p => Path.Combine(RepoRoot, "src", p))
            .SelectMany(d => Directory.EnumerateFiles(d, "*.xaml", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .OrderBy(f => f, StringComparer.Ordinal)
            .SelectMany(f => XDocument.Load(f, LoadOptions.SetLineInfo).Descendants()
                .Where(e => e.Name.Namespace == Presentation
                    && ListenSteuerelemente.Contains(e.Name.LocalName))
                .Select(e => (f, e)));

    private static string Bezeichnung(string datei, XElement element)
    {
        var name = (string?)element.Attribute(Xaml + "Name") ?? $"Zeile {((System.Xml.IXmlLineInfo)element).LineNumber}";
        return $"{Path.GetFileName(datei)}: {element.Name.LocalName} {name}";
    }

    private static (string Datei, XElement Element) Finde(string bezeichnung) =>
        AlleListen().Single(x => Bezeichnung(x.Datei, x.Element) == bezeichnung);

    private static XElement? Eintragsstil(string datei, XElement element)
    {
        var verweis = (string?)element.Attribute("ItemContainerStyle");
        if (verweis is not null)
        {
            return StilPerSchluessel(datei, Schluessel(verweis));
        }

        return element.Element(Presentation + $"{element.Name.LocalName}.ItemContainerStyle")?.Element(Presentation + "Style");
    }

    private static bool SetztAutomationName(string datei, XElement stil)
    {
        for (var aktuell = stil; aktuell is not null;)
        {
            if (aktuell.Elements(Presentation + "Setter").Any(s => (string?)s.Attribute("Property") == "AutomationProperties.Name"))
            {
                return true;
            }

            var basis = (string?)aktuell.Attribute("BasedOn");
            aktuell = basis is null ? null : StilPerSchluessel(datei, Schluessel(basis));
        }

        return false;
    }

    // Sucht den Stil zuerst in derselben Datei, dann in den gemeinsamen Styles des UI-Projekts.
    private static XElement? StilPerSchluessel(string datei, string? schluessel)
    {
        if (schluessel is null)
        {
            return null;
        }

        var gemeinsam = Path.Combine(RepoRoot, "src", "HaelpMi.UI", "Styles", "ModernStyles.xaml");
        return new[] { datei, gemeinsam }
            .SelectMany(f => XDocument.Load(f).Descendants(Presentation + "Style"))
            .FirstOrDefault(s => (string?)s.Attribute(Xaml + "Key") == schluessel);
    }

    private static string? Schluessel(string verweis)
    {
        const string Praefix = "{StaticResource ";
        return verweis.StartsWith(Praefix, StringComparison.Ordinal) && verweis.EndsWith('}')
            ? verweis[Praefix.Length..^1].Trim()
            : null;
    }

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
