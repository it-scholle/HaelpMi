using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Prüft am Quelltext, dass Admin- und User-Installer den Update-Dienst und den Ordner HaelpMi-Update anlegen und die Deinstallation
/// beides entfernt (#346). Das Verhalten beweist der Lauf „Installer-Lebenszyklus“ in der CI.
/// </summary>
public class UpdateDienstInstallerSkriptTests
{
    private static readonly string Wurzel = FindRepoRoot();

    private static string Inc(string name) => File.ReadAllText(Path.Combine(Wurzel, "installer", name)).ReplaceLineEndings("\n");

    private static string Prozedur(string text, string kopf)
    {
        var start = text.IndexOf(kopf, StringComparison.Ordinal);
        Assert.True(start >= 0, $"{kopf} fehlt");
        var ende = text.IndexOf("\nend;", start, StringComparison.Ordinal);
        Assert.True(ende > start, $"Ende von {kopf} nicht gefunden");
        return text[start..ende];
    }

    [Fact]
    public void KonstantenDesInstallersStimmenMitDemDienstUeberein()
    {
        var konstanten = Inc("HaelpMiKonstanten.iss.inc");
        Assert.Contains($"#define UpdateServiceName \"{UpdateServicePaths.ServiceName}\"", konstanten);
        Assert.Contains($"#define UpdateServiceExeName \"{UpdateServicePaths.ServiceExeName}\"", konstanten);
        Assert.Contains($"#define UpdateDataFolderName \"{UpdateServicePaths.DataFolderName}\"", konstanten);
        Assert.Contains($"#define UpdateResumeTaskName \"{UpdateServicePaths.ResumeTaskName}\"", konstanten);
    }

    [Fact]
    public void AdminUndUserInstallerBindenDenGemeinsamenCodeEin()
    {
        Assert.Contains("#include \"HaelpMiCommon.iss.inc\"", File.ReadAllText(Path.Combine(Wurzel, "installer", "HaelpMi.iss")));
        Assert.Contains("#include \"HaelpMiCommon.iss.inc\"", File.ReadAllText(Path.Combine(Wurzel, "installer", "HaelpMi-Admin.iss")));
        Assert.Contains("#include \"HaelpMiGemeinsam.iss.inc\"", Inc("HaelpMiCommon.iss.inc"));
    }

    [Fact]
    public void InstallerStopptDenDienstVorDemKopierenUndRichtetIhnNachDenOrdnerrechtenEin()
    {
        var schritt = Prozedur(Inc("HaelpMiCommon.iss.inc"), "procedure CurStepChanged(CurStep: TSetupStep);");
        var stoppen = schritt.IndexOf("StoppeUpdateDienst();", StringComparison.Ordinal);
        var installieren = schritt.IndexOf("CurStep = ssInstall", StringComparison.Ordinal);
        var rechte = schritt.LastIndexOf("SetzeOrdnerrechte();", StringComparison.Ordinal);
        var einrichten = schritt.IndexOf("RichteUpdateDienstEin()", StringComparison.Ordinal);

        Assert.True(installieren >= 0 && stoppen > installieren, "Der Dienst muss in ssInstall gestoppt werden, bevor [Files] kopiert.");
        Assert.True(rechte >= 0 && einrichten > rechte, "Der Dienst prüft beim Start die Rechte des Programmordners: erst nach SetzeOrdnerrechte einrichten.");
    }

    [Fact]
    public void DienstLaeuftAlsSystemMitAutostartUndWiederanlaufUndHatKeineFirewallRegel()
    {
        var einrichten = Prozedur(Inc("HaelpMiGemeinsam.iss.inc"), "function RichteUpdateDienstEin(): Boolean;");
        Assert.Contains("obj= LocalSystem", einrichten);
        Assert.Contains("start= auto", einrichten);
        Assert.Contains("failure {#UpdateServiceName}", einrichten);
        Assert.DoesNotContain("netsh", einrichten, StringComparison.OrdinalIgnoreCase);
        // Der Dienst spricht nie ins Netz; eine Programmregel für „alle Programme“ oder für ihn wäre falsch.
        Assert.DoesNotContain("firewall", Inc("HaelpMiGemeinsam.iss.inc").Split("// --- Update-Dienst")[1], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DerInstallerWartetDenDienststartNichtAb()
    {
        var einrichten = Prozedur(Inc("HaelpMiGemeinsam.iss.inc"), "function RichteUpdateDienstEin(): Boolean;");
        Assert.Contains("ewNoWait", einrichten);
        Assert.Contains("start {#UpdateServiceName}", einrichten);
        Assert.DoesNotContain("Sleep(", einrichten);
        Assert.DoesNotContain("UpdateDienstZustandEnthaelt", einrichten);
        Assert.DoesNotContain("FEHLER: Der Update-Dienst läuft", einrichten);
        // Ein nicht anlaufender Dienst ist nur eine Warnung im Log, nie ein Dialog.
        Assert.Contains("Result := True;", einrichten.Split("start {#UpdateServiceName}")[1]);
    }

    [Fact]
    public void OrdnerDesDienstesGehoertNurSystemUndAdministratoren()
    {
        var schuetzen = Prozedur(Inc("HaelpMiGemeinsam.iss.inc"), "function SchuetzeUpdateDatenordner(): Boolean;");
        Assert.Contains("/inheritance:r", schuetzen);
        Assert.Contains("*S-1-5-18:(OI)(CI)F", schuetzen);
        Assert.Contains("*S-1-5-32-544:(OI)(CI)F", schuetzen);
        Assert.Contains("/setowner *S-1-5-32-544", schuetzen);
        Assert.Contains("/L", schuetzen);
        Assert.DoesNotContain("*S-1-5-32-545", schuetzen);
        Assert.DoesNotContain("*S-1-1-0", schuetzen);
    }

    [Fact]
    public void DerUpdateCodeNenntNieDenDatenordnerDerGeraeteeinstellungen()
    {
        var gemeinsam = Inc("HaelpMiGemeinsam.iss.inc").Split("// --- Update-Dienst")[1];
        Assert.DoesNotContain("commonappdata", gemeinsam, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ProgramData", gemeinsam, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StoppenWartetDenStartAbUndBeendetBeiHaengendemDienstDenProzess()
    {
        var stoppen = Prozedur(Inc("HaelpMiGemeinsam.iss.inc"), "procedure StoppeUpdateDienst();");
        var warten = stoppen.IndexOf("WarteBisDienstGestartet(40)", StringComparison.Ordinal);
        var stopp = stoppen.IndexOf("sc.exe', 'stop", StringComparison.Ordinal);
        var beenden = stoppen.IndexOf("BeendeUpdateDienstProzess();", StringComparison.Ordinal);
        Assert.True(warten >= 0 && stopp > warten, "Erst START_PENDING abwarten, dann stoppen.");
        Assert.True(beenden > stopp, "Bleibt der Dienst hängen, muss der Prozess beendet werden.");

        var kill = Prozedur(Inc("HaelpMiGemeinsam.iss.inc"), "procedure BeendeUpdateDienstProzess();");
        Assert.Contains("SERVICES eq {#UpdateServiceName}", kill);
        Assert.Contains("/IM {#UpdateServiceExeName}", kill);
        // Ohne das startet Windows den beendeten Prozess nach 1 min wieder und sperrt die Datei erneut.
        Assert.True(kill.IndexOf("failure {#UpdateServiceName} reset= 0", StringComparison.Ordinal) < kill.IndexOf("taskkill.exe", StringComparison.Ordinal));
    }

    [Fact]
    public void DeinstallationEntferntDienstAufgabeUndOrdner()
    {
        Assert.Contains("EntferneUpdateDienst();", Inc("HaelpMiDeinstallation.iss.inc"));
        var entfernen = Prozedur(Inc("HaelpMiGemeinsam.iss.inc"), "procedure EntferneUpdateDienst();");
        Assert.Contains("delete {#UpdateServiceName}", entfernen);
        Assert.Contains("{#UpdateResumeTaskName}", entfernen);
        Assert.Contains("DelTree(UpdateDatenordner()", entfernen);
    }

    [Fact]
    public void UpdateInstallerRichtetDenDienstNichtEinUndStopptIhnNicht()
    {
        var update = File.ReadAllText(Path.Combine(Wurzel, "installer", "HaelpMi-Update.iss"));
        Assert.DoesNotContain("RichteUpdateDienstEin", update);
        Assert.DoesNotContain("StoppeUpdateDienst", update);
    }

    [Fact]
    public void NutzlastDesInstallCreatorsEnthaeltDenDienst()
    {
        var quelle = File.ReadAllText(Path.Combine(Wurzel, "src", "HaelpMi.InstallCreator", "MainWindow.xaml.cs"));
        Assert.Contains("HaelpMi.UpdateService.csproj", quelle);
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
