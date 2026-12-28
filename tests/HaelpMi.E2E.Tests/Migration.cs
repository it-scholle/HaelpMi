using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// T42: Umstieg vom Kundenstand 0.46.1, Admin-PC zuerst. A und B beginnen neu mit dem Kundenstand und lösen in jedem
/// Zwischenstand (beide alt, nur A neu, beide neu) einen Alarm aus.
/// </summary>
internal static class Migration
{
    public const string Praefix = "t42";

    /// <summary>Über den Versionen der übrigen Testfälle, damit kein alter Stand der Gegenseite gewinnt.</summary>
    public const int ConfigVersion = 9000;

    /// <summary>A und B erreichen T42 zu verschiedenen Zeiten.</summary>
    public static readonly TimeSpan Wartezeit = TimeSpan.FromMinutes(45);

    /// <summary>Für Marken nach einer Installation auf der Gegenseite.</summary>
    public static readonly TimeSpan InstallationsTimeout = TimeSpan.FromMinutes(12);

    private const string AgentRegel = "HaelpMi E2E Migration (Testvorbereitung)";
    private const string KonfigRegel = "HaelpMi E2E Migration Konfiguration (Testvorbereitung)";

    private static string AgentExe => Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe");

    /// <summary>
    /// 0.46.1 legt keine Programmregeln an; ohne Freigabe zeigt Windows beim ersten Lauschen eine Abfrage, die das Alarmfenster und
    /// das Dashboard verdeckt (Agent) bzw. den Installer-Abschluss blockiert (Dashboard, nur Admin). Beide Programme bekommen eine
    /// Regel, übrig gebliebene Block-Regeln einer früheren abgebrochenen Abfrage werden entfernt (sie gingen jeder Freigabe vor),
    /// und das Ergebnis wird geprüft statt vorausgesetzt.
    /// </summary>
    private static void LegeKundenstandRegelnAn(string geraet)
    {
        EntferneKundenstandRegeln();
        EntferneBlockRegeln();
        foreach (var (name, exe) in new[] { (AgentRegel, AgentExe), (KonfigRegel, HaelpMiApp.KonfigExe) })
        {
            var regel = Prozess.Ausfuehren("netsh.exe", $"advfirewall firewall add rule name=\"{name}\" dir=in action=allow profile=any program=\"{exe}\"");
            Assert.True(regel.ExitCode == 0, $"Firewall-Regel „{name}“ für den Kundenstand nicht angelegt: {regel.Ausgabe}");
        }

        PruefeKundenstandRegeln(geraet, "vor der Installation des Kundenstands");
    }

    private static void EntferneKundenstandRegeln()
    {
        Prozess.Ausfuehren("netsh.exe", $"advfirewall firewall delete rule name=\"{AgentRegel}\"");
        Prozess.Ausfuehren("netsh.exe", $"advfirewall firewall delete rule name=\"{KonfigRegel}\"");
    }

    /// <summary>Entfernt Block-Regeln für die HälpMi-Programme, die Windows nach einer abgebrochenen Abfrage hinterlässt.</summary>
    private static void EntferneBlockRegeln() =>
        Prozess.PowerShell(
            $"$p = @('{AgentExe}', '{HaelpMiApp.KonfigExe}'); " +
            "Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue | Where-Object { $p -contains [Environment]::ExpandEnvironmentVariables([string]$_.Program) } | " +
            "Get-NetFirewallRule | Where-Object { $_.Direction -eq 'Inbound' -and $_.Action -eq 'Block' } | Remove-NetFirewallRule; 'ok'");

    private static void PruefeKundenstandRegeln(string geraet, string zeitpunkt)
    {
        foreach (var (name, exe) in new[] { (AgentRegel, AgentExe), (KonfigRegel, HaelpMiApp.KonfigExe) })
        {
            Installation.PruefeProgrammregel(name, exe);
        }

        var block = Installation.BlockRegelnFuer(AgentExe, HaelpMiApp.KonfigExe);
        Assert.True(string.IsNullOrWhiteSpace(block), $"T42 ({geraet}): {zeitpunkt} gibt es Block-Regeln für HälpMi, die die Freigabe aufheben:\n{block}");
    }

    /// <summary>false, wenn der Lauf keinen Kundenstand hat (produkt_ref).</summary>
    public static bool Moeglich => E2EUmgebung.ProduktRef is null;

    /// <summary>Wie <see cref="Moeglich"/>, vermerkt aber bei Nein den Fall in <c>nicht-geprueft.txt</c> und in der Konsolenausgabe.</summary>
    public static bool Pruefbar([System.Runtime.CompilerServices.CallerMemberName] string fall = "")
    {
        if (Moeglich)
        {
            return true;
        }
        Artefakte.NichtGeprueft(fall, "produkt_ref: der Lauf hat keinen Kundenstand");
        return false;
    }

    /// <summary>Entfernt die Installation samt Daten, installiert den Kundenstand und liefert die neue Geräte-ID.</summary>
    public static async Task<Guid> BeginneMitKundenstandAsync(Role rolle, string geraet)
    {
        var alt = E2EUmgebung.KundenstandInstaller
            ?? throw new InvalidOperationException("T42 braucht den Kundenstand-Installer (HAELPMI_E2E_KUNDENSTAND).");
        await Installerwege.DeinstalliereAsync(geraet, "t42", datenEntfernen: true);
        Ausweise.PruefeEntfernt("t42");

        LegeKundenstandRegelnAn(geraet);

        var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t42-kundenstand.log");
        var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(alt, $"/LOG=\"{log}\"", new AssistentOptionen
        {
            Raum = E2EUmgebung.Raum,
            Raumnummer = E2EUmgebung.Raumnummer,
            MarkeLaufzeitfehler = "[T42A]",
            Log = log,
        });
        Assert.True(ergebnis.ExitCode == 0, $"Kundenstand-Installer endete mit Exit-Code {ergebnis.ExitCode}, Log: {log}");
        Assert.Equal(Installerwege.KundenstandVersion(alt), Altstand.AgentVersion());

        // Der Installer startet Agent (und beim Admin das Dashboard) selbst; eine Abfrage dabei hätte eine Block-Regel hinterlassen.
        PruefeKundenstandRegeln(geraet, "nach der Installation des Kundenstands");
        HaelpMiApp.BeendeAlles();
        File.Copy(E2EUmgebung.LizenzPfad ?? throw new InvalidOperationException("T42 braucht die Testlizenz."), AppPaths.LicenseFilePath, overwrite: true);
        return ZweiGeraete.EigeneDeviceId();
    }

    /// <summary>Aktueller Installer über den laufenden Kundenstand: Geräte-ID, Raum, Lizenz und Konfiguration bleiben, Ausweise sind da.</summary>
    public static async Task AktualisiereAsync(Role rolle, string geraet)
    {
        var vorher = Installerwege.LadeEinstellungen("T42");
        var lizenz = File.ReadAllBytes(AppPaths.LicenseFilePath);

        // Ab hier müssen die Regeln des aktuellen Installers genügen.
        EntferneKundenstandRegeln();
        var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t42-update.log");
        var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/LOG=\"{log}\"",
            new AssistentOptionen { MarkeLaufzeitfehler = "[T42A]", Log = log });
        Assert.True(ergebnis.ExitCode == 0, $"Update vom Kundenstand endete mit Exit-Code {ergebnis.ExitCode}, Log: {log}");
        Ausweise.PruefeKontoVorschlag(rolle, ergebnis, log);
        await Installerwege.StarteAgentRechtelosAsync();
        await Task.Delay(ZweiGeraete.AgentAnlaufzeit);

        Installerwege.PruefeUnveraendert(vorher, "nach dem Update vom Kundenstand");
        Assert.Equal(lizenz, File.ReadAllBytes(AppPaths.LicenseFilePath));
        var config = ZweiGeraete.LiesConfig();
        Assert.Equal(ConfigVersion, config?.ConfigVersion);
        Assert.Equal(ZweiGeraete.ProfilId, Assert.Single(config!.AlarmProfiles).Id);
        Ausweise.Pruefe(rolle, vorher.DeviceId, log);
    }
}
