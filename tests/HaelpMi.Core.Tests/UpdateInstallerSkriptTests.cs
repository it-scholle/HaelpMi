using System.Text.RegularExpressions;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Prüft installer/HaelpMi-Update.iss am Quelltext. Der Update-Installer läuft später als SYSTEM (Update-Dienst): Er muss
/// kundenneutral sein, darf nichts von dem anfassen, was Rolle, Gruppe, Geräte-ID und Schlüssel festlegt, und muss den
/// Deinstallations-Code des Produkts mitbringen (docs/plan/ap0-machbarkeit.md, U9–U13). Das Verhalten beweist die CI
/// (Installer-Lebenszyklus), die Umstellung auf die echte Pipeline der E2E-Lauf in Arbeitspaket 8.
/// </summary>
public class UpdateInstallerSkriptTests
{
    private static readonly string InstallerOrdner = Path.Combine(FindRepoRoot(), "installer");

    private static string Update() => File.ReadAllText(Path.Combine(InstallerOrdner, "HaelpMi-Update.iss")).ReplaceLineEndings("\n");

    private static string Code() => string.Join('\n', Zeilen());

    private static IEnumerable<string> Zeilen() => Update().Split('\n').Select(OhneKommentar).Select(z => z.Trim()).Where(z => z.Length > 0);

    [Fact]
    public void BindetDenGemeinsamenDeinstallationsCodeEin()
    {
        Assert.Contains("#include \"HaelpMiDeinstallation.iss.inc\"", Zeilen());
        Assert.DoesNotContain("procedure CurUninstallStepChanged", Update());
        Assert.DoesNotContain("InitializeUninstall", Update());
    }

    /// <summary>Als SYSTEM laufen [Run]-Einträge in Sitzung 0, und persönliche Ordner zeigen auf das Profil von SYSTEM.</summary>
    [Fact]
    public void HatKeineRunEintraegeKeineVerknuepfungenUndKeinenDatenordner()
    {
        var abschnitte = Zeilen().Where(z => z.StartsWith('[') && z.EndsWith(']')).ToList();

        Assert.Equal(["[Setup]", "[Languages]", "[Files]", "[Registry]", "[Code]"], abschnitte);
        Assert.DoesNotContain("{userprograms}", Code());
        Assert.DoesNotContain("{userdesktop}", Code());
        Assert.DoesNotContain("{userstartup}", Code());
        Assert.DoesNotContain("{commonappdata}", Code());
        Assert.DoesNotContain("runasoriginaluser", Code());
    }

    [Theory]
    [InlineData("WriteDeploymentJson")]
    [InlineData("WriteInstalledByJson")]
    [InlineData("WriteSettingsJson")]
    [InlineData("--ausweise-einrichten")]
    [InlineData("--register-autostart")]
    [InlineData("--post-install")]
    [InlineData("KundenwurzelHex")]
    [InlineData("beitritt-")]
    [InlineData("Baudaten")]
    [InlineData("Password=")]
    [InlineData("CustomerGroupId")]
    public void LaesstRolleGruppeGeraeteIdSchluesselUndAutostartUnangetastet(string verboten)
    {
        Assert.DoesNotContain(verboten, Code());
    }

    [Fact]
    public void InstalliertImFestenOrdnerUndSchuetztVorUmleitungen()
    {
        var zeilen = Zeilen().ToList();

        Assert.Contains(@"DefaultDirName={autopf}\HaelpMi", zeilen);
        Assert.Contains("DisableDirPage=yes", zeilen);
        Assert.Contains("UsePreviousAppDir=no", zeilen);
        Assert.Contains("RedirectionGuard=yes", zeilen);
        Assert.Contains("PrivilegesRequired=admin", zeilen);
        Assert.Contains("SetupLogging=yes", zeilen);
        Assert.Contains("Result := PruefeInstallationsordner();", Update());
        Assert.Contains("Result := PruefeVorhandenenOrdner();", Update());
    }

    [Fact]
    public void AktualisiertNurEineVorhandeneInstallationAufEineNeuereVersion()
    {
        var init = Update()[Update().IndexOf("function InitializeSetup", StringComparison.Ordinal)..];
        init = init[..init.IndexOf("\nend;", StringComparison.Ordinal)];

        Assert.Contains("GetInstalledVersion()", init);
        Assert.Contains("CompareDottedVersion(Installiert, '{#MyAppVersion}') >= 0", init);
        Assert.Contains("deployment.json", init);
        Assert.Matches(@"Result := False;", init);
    }

    [Fact]
    public void BehaeltDenAltstandSchluesselFuerInstallerBis0461()
    {
        var common = File.ReadAllLines(Path.Combine(InstallerOrdner, "HaelpMiCommon.iss.inc")).Select(z => z.Trim());
        var vorlage = Assert.Single(common, z => z.StartsWith("Root: HKLM; Subkey:", StringComparison.Ordinal) && z.Contains("{#AltstandAppId}_is1", StringComparison.Ordinal));

        Assert.Contains(vorlage, Zeilen());
    }

    [Fact]
    public void FirewallUndRechteKommenAusDenGemeinsamenBausteinen()
    {
        var gemeinsam = File.ReadAllText(Path.Combine(InstallerOrdner, "HaelpMiGemeinsam.iss.inc"));
        var update = Update();

        Assert.Contains("#include \"HaelpMiGemeinsam.iss.inc\"", update);
        Assert.Contains("ErneuereAgentRegel();", update);
        Assert.Contains("SetzeOrdnerrechte();", update);
        foreach (var name in new[] { "ErneuereAgentRegel", "SetzeOrdnerrechte", "PruefeInstallationsordner", "PruefeVorhandenenOrdner", "CompareDottedVersion", "GetInstalledVersion" })
        {
            Assert.Matches($@"(procedure|function) {name}\(", gemeinsam);
            Assert.DoesNotMatch($@"(procedure|function) {name}\(", update);
        }
    }

    private static string OhneKommentar(string zeile)
    {
        var t = zeile.TrimStart();
        return t.StartsWith(';') || t.StartsWith("//") ? "" : Regex.Replace(zeile, @"\s//.*$", "");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HaelpMi.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden.");
    }
}
