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

    private const string Regel = "HaelpMi E2E Migration (Testvorbereitung)";

    /// <summary>false, wenn der Lauf keinen Kundenstand hat (produkt_ref).</summary>
    public static bool Moeglich => E2EUmgebung.ProduktRef is null;

    /// <summary>Entfernt die Installation samt Daten, installiert den Kundenstand und liefert die neue Geräte-ID.</summary>
    public static async Task<Guid> BeginneMitKundenstandAsync(Role rolle, string geraet)
    {
        var alt = E2EUmgebung.KundenstandInstaller
            ?? throw new InvalidOperationException("T42 braucht den Kundenstand-Installer (HAELPMI_E2E_KUNDENSTAND).");
        await Installerwege.DeinstalliereAsync(geraet, "t42", datenEntfernen: true);
        Ausweise.PruefeEntfernt("t42");

        // 0.46.1 legt keine Programmregeln an; ohne Freigabe verdeckt die Windows-Abfrage das Alarmfenster.
        var regel = Prozess.Ausfuehren("netsh.exe", $"advfirewall firewall add rule name=\"{Regel}\" dir=in action=allow profile=any " +
            $"program=\"{Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe")}\"");
        Assert.True(regel.ExitCode == 0, $"Firewall-Regel für den Kundenstand nicht angelegt: {regel.StdOut}");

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
        Prozess.Ausfuehren("netsh.exe", $"advfirewall firewall delete rule name=\"{Regel}\"");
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
