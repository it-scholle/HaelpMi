using System.Diagnostics;
using System.Runtime.ExceptionServices;
using HaelpMi.Core.Autostart;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Microsoft.Win32;
using Xunit;
using Xunit.Sdk;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Installer-Wege des Kunden über die Oberfläche (Inventar I5 bis I13, I17 und I18, docs/wissen/kundenaktionen-e2e.md): stille
/// Erstinstallation, Reparatur, Update vom Kundenstand, Downgrade, Deinstallation über das Startmenü, Rollenwechsel.
/// </summary>
internal static class Installerwege
{
    // Textausschnitte der Meldungen aus HaelpMiCommon.iss.inc und German.isl (ConfirmUninstall, UninstalledAll).
    private const string TextSilentAbgelehnt = "nicht unbeaufsichtigt (silent) durchgeführt werden";
    private const string TextReparatur = "Erneut installieren (Reparatur)?";
    private const string TextDowngrade = "Eine neuere Version von HälpMi";
    private const string TextDatenEntfernen = "lokal gespeicherten Einstellungen";
    private const string TextDeinstallierenBestaetigen = "entfernen möchten";
    private const string TextDeinstalliert = "erfolgreich";

    private static readonly TimeSpan FensterTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// T28 (I5): Stille Erstinstallation ohne settings.json, wie ein Admin sie per Softwareverteilung versuchen könnte. Mit
    /// Meldungen erscheint der Grund (Raum ist Pflicht), mit /SUPPRESSMSGBOXES endet der Installer ohne Dialog; beide Male
    /// mit Exit-Code ungleich 0 und ohne Spuren auf dem Gerät.
    /// </summary>
    public static async Task StilleErstinstallationWirdAbgelehntAsync(string geraet)
    {
        if (!Altstand.Kundenweg("T28"))
        {
            return;
        }

        Assert.False(File.Exists(AppPaths.SettingsFilePath), "settings.json existiert schon - T28 braucht ein Gerät auf clean-base (vor T1).");
        Directory.CreateDirectory(Artefakte.Ordner);

        var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t28-silent.log");
        var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/VERYSILENT /NORESTART /LOG=\"{log}\"{E2EUmgebung.PasswortParameter}",
            new AssistentOptionen { Dialoge = [new Dialogregel(TextSilentAbgelehnt, Antwort.OK)], Log = log });
        Assert.True(ergebnis.Dialoge.Count == 1, $"Stille Erstinstallation: keine Meldung mit dem Grund „{TextSilentAbgelehnt}“ (Log: {log}).");
        Assert.True(ergebnis.ExitCode is not null and not 0, $"Stille Erstinstallation endete mit Exit-Code {ergebnis.ExitCode} statt einem Fehlercode.");
        PruefeNichtsInstalliert("mit Meldungen");

        var logOhne = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t28-suppress.log");
        // Eine Meldung trotz /SUPPRESSMSGBOXES wird beantwortet, damit kein Installer hängen bleibt und T1 stört.
        var ohne = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad,
            $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{logOhne}\"{E2EUmgebung.PasswortParameter}",
            new AssistentOptionen { Dialoge = [new Dialogregel(TextSilentAbgelehnt, Antwort.OK)], Log = logOhne });
        PruefeNichtsInstalliert("mit /SUPPRESSMSGBOXES");
        Assert.True(ohne.ExitCode is not null and not 0, $"Stille Erstinstallation mit /SUPPRESSMSGBOXES endete mit Exit-Code {ohne.ExitCode} (Log: {logOhne}).");
        Assert.True(ohne.Dialoge.Count == 0,
            $"[T28S] Stille Erstinstallation mit /SUPPRESSMSGBOXES zeigt trotzdem die Meldung „{TextSilentAbgelehnt}“ und wartet auf „OK“; " +
            $"eine Softwareverteilung bliebe dort ohne Ende stehen (Log: {logOhne}).");
    }

    private static void PruefeNichtsInstalliert(string fall)
    {
        var agent = Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe");
        Assert.False(File.Exists(agent), $"Abgelehnte stille Erstinstallation ({fall}) hat trotzdem {agent} installiert.");
        Assert.False(File.Exists(AppPaths.SettingsFilePath), $"Abgelehnte stille Erstinstallation ({fall}) hat settings.json geschrieben.");
        Assert.False(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), $"Nach der abgelehnten stillen Erstinstallation ({fall}) läuft ein Agent.");
    }

    /// <summary>
    /// T29 (I8, I9): Gleiche Version per Doppelklick bei laufendem Agent. „Nein“ auf die Reparatur-Rückfrage ändert nichts,
    /// „Ja“ repariert ohne Raum-Seite, Geräte-ID und Raum bleiben, der Haken öffnet das Dashboard bzw. die Konfiguration.
    /// </summary>
    public static async Task ReparaturUeberAssistentAsync(Role rolle, string geraet)
    {
        if (!Altstand.Kundenweg("T29"))
        {
            return;
        }

        var vorher = LadeEinstellungen("T29");
        Assert.True(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), "T29 braucht einen laufenden Agent wie beim Kunden.");
        Directory.CreateDirectory(Artefakte.Ordner);

        var logNein = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t29-nein.log");
        var nein = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/LOG=\"{logNein}\"",
            new AssistentOptionen { Dialoge = [new Dialogregel(TextReparatur, Antwort.Nein)], Log = logNein });
        Assert.True(nein.Dialoge.Count == 1, $"Keine Rückfrage „{TextReparatur}“ beim erneuten Start derselben Version (Log: {logNein}).");
        Assert.True(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), "Nach „Nein“ auf die Reparatur-Rückfrage läuft der Agent nicht mehr.");
        PruefeUnveraendert(vorher, "nach „Nein“");

        var logJa = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t29-ja.log");
        var ja = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/LOG=\"{logJa}\"", new AssistentOptionen
        {
            Dialoge = [new Dialogregel(TextReparatur, Antwort.Ja)],
            FertigHaken = FertigHaken(rolle),
            MarkeLaufzeitfehler = "[T29A]",
            Log = logJa,
        });
        Assert.True(ja.ExitCode == 0, $"Reparatur endete mit Exit-Code {ja.ExitCode}, Log: {logJa}");
        Assert.True(ja.FertigHakenGesehen, $"Reparatur: Fertig-Seite mit Haken kam nicht (Log: {logJa}).");
        Erstinstallation.PruefeSetupLog(logJa, "[T29A]", settingsNeu: false);
        PruefeUnveraendert(vorher, "nach der Reparatur");
        await PruefeFensterNachFertigstellenAsync(rolle);
        await StarteAgentRechtelosAsync();
    }

    /// <summary>
    /// T30 (Vorbereitung für I7): installiert den Kundenstand (0.46.1, gleiche Kundengruppe) per Assistent auf einem
    /// frischen Gerät, wie es beim Kunden steht. Das Update selbst ist T1 auf diesem Gerät, das Ergebnis prüft T31.
    /// </summary>
    public static async Task InstalliereKundenstandAsync(string geraet)
    {
        if (!Altstand.Kundenweg("T30"))
        {
            return;
        }

        if (E2EUmgebung.KundenstandInstaller is not { } alt)
        {
            Protokolliere("T30", "übersprungen: kein Kundenstand-Installer in diesem Lauf (nur auf C, ohne produkt_ref)");
            return;
        }

        Assert.False(File.Exists(AppPaths.SettingsFilePath), "settings.json existiert schon - T30 braucht ein Gerät auf clean-base.");
        Directory.CreateDirectory(Artefakte.Ordner);
        var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t30-kundenstand.log");
        var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(alt, $"/LOG=\"{log}\"", new AssistentOptionen
        {
            Raum = E2EUmgebung.Raum,
            Raumnummer = E2EUmgebung.Raumnummer,
            FertigHaken = FertigHaken(Role.User),
            MarkeLaufzeitfehler = "[T30A]",
            Log = log,
        });
        Assert.True(ergebnis.ExitCode == 0, $"Kundenstand-Installer endete mit Exit-Code {ergebnis.ExitCode}, Log: {log}");
        Assert.True(ergebnis.RaumSeiteGesehen, $"Kundenstand: Raum-Seite fehlte bei der Erstinstallation (Log: {log}).");

        var version = Altstand.AgentVersion();
        Assert.True(version is not null && version == KundenstandVersion(alt),
            $"Nach dem Kundenstand-Installer ist Agent v{version} installiert, erwartet v{KundenstandVersion(alt)}.");
        await PruefeFensterNachFertigstellenAsync(Role.User);

        HaelpMiApp.BeendeAlles();
        if (E2EUmgebung.LizenzPfad is { } lizenz)
        {
            File.Copy(lizenz, AppPaths.LicenseFilePath, overwrite: true);
        }

        // Wie beim Kunden läuft der alte Agent, wenn das Update startet.
        await HaelpMiApp.StarteAgentAsync();
    }

    /// <summary>DisplayVersion aller Inno-Uninstall-Schlüssel (…_is1) in beiden Registry-Ansichten, nur für Fehlermeldungen.</summary>
    private static string InstallierteVersionImRegister()
    {
        const string uninstall = @"HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall";
        return string.Join("; ", new[] { "64", "32" }.Select(ansicht =>
        {
            var abfrage = Prozess.Ausfuehren("reg.exe", $"query \"{uninstall}\" /s /v DisplayVersion /reg:{ansicht}");
            var treffer = new List<string>();
            var schluessel = string.Empty;
            foreach (var zeile in abfrage.StdOut.Split('\n').Select(z => z.Trim()))
            {
                if (zeile.StartsWith("HKEY_", StringComparison.Ordinal))
                {
                    schluessel = zeile;
                }
                else if (schluessel.EndsWith("_is1", StringComparison.Ordinal) && zeile.StartsWith("DisplayVersion", StringComparison.Ordinal))
                {
                    treffer.Add($"{schluessel[(schluessel.LastIndexOf('\\') + 1)..]} = {zeile.Split(' ', StringSplitOptions.RemoveEmptyEntries).Last()}");
                }
            }

            return $"Registry {ansicht} Bit: {(treffer.Count == 0 ? "kein Inno-Eintrag" : string.Join(", ", treffer))}";
        }));
    }

    /// <summary>
    /// T31 (I7, I10): Ergebnis des Updates aus T1 und Downgrade-Versuch. Nach dem Update genau ein Agent in der neuen
    /// Version, Lizenz unverändert; der Kundenstand-Installer danach meldet „neuere Version“ und ändert nichts.
    /// </summary>
    public static async Task PruefeUpdateUndDowngradeAsync(string geraet)
    {
        if (!Altstand.Kundenweg("T31"))
        {
            return;
        }

        if (E2EUmgebung.KundenstandInstaller is not { } alt)
        {
            Protokolliere("T31", "übersprungen: kein Kundenstand-Installer in diesem Lauf (nur auf C, ohne produkt_ref)");
            return;
        }

        var version = Altstand.AgentVersion();
        Assert.True(version is not null && version > KundenstandVersion(alt),
            $"Nach dem Update (T1) ist Agent v{version} installiert, erwartet neuer als v{KundenstandVersion(alt)}.");
        var agents = AgentProzesse();
        Assert.True(agents == 1, $"Nach dem Update laufen {agents} Agent-Prozesse statt genau einem.");
        if (E2EUmgebung.LizenzPfad is { } lizenz)
        {
            Assert.True(File.Exists(AppPaths.LicenseFilePath) && File.ReadAllText(AppPaths.LicenseFilePath) == File.ReadAllText(lizenz),
                "lizenz.json ist nach dem Update nicht mehr die eingespielte Lizenz.");
        }

        var vorher = LadeEinstellungen("T31");
        // Der Installer erkennt die installierte Version an DisplayVersion im Uninstall-Schlüssel; für die Fehlermeldung.
        var registerVorher = InstallierteVersionImRegister();
        var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t31-downgrade.log");
        ExceptionDispatchInfo? fehler = null;
        try
        {
            var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(alt, $"/LOG=\"{log}\"",
                new AssistentOptionen { Dialoge = [new Dialogregel(TextDowngrade, Antwort.OK)], Log = log });
            Assert.True(ergebnis.Dialoge.Count == 1,
                $"Downgrade auf v{KundenstandVersion(alt)}: keine Meldung „{TextDowngrade} …“ (Log: {log}). Vor dem Versuch: {registerVorher}");
            Assert.True(ergebnis.ExitCode is not null and not 0, $"Downgrade-Versuch endete mit Exit-Code {ergebnis.ExitCode} statt einem Fehlercode.");
            Assert.Equal(version, Altstand.AgentVersion());
            PruefeUnveraendert(vorher, "nach dem abgelehnten Downgrade");
            Assert.True(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), "Nach dem abgelehnten Downgrade läuft der Agent nicht mehr.");
        }
        catch (Exception ex)
        {
            fehler = ExceptionDispatchInfo.Capture(ex);
        }

        // Die Folgefälle auf C brauchen den aktuellen Stand, auch wenn der Downgrade durchging.
        var wiederherstellung = await StelleAktuellenStandWiederHerAsync(geraet, version!);
        if (fehler is not null)
        {
            if (wiederherstellung is not null)
            {
                throw new XunitException($"{fehler.SourceException.Message}{Environment.NewLine}Zusätzlich: {wiederherstellung}");
            }

            fehler.Throw();
        }

        Assert.True(wiederherstellung is null, wiederherstellung);
    }

    /// <summary>
    /// Isolation nach T31: Ist nach dem Downgrade-Versuch nicht mehr <paramref name="soll"/> installiert, installiert der
    /// aktuelle Installer still darüber (Testvorbereitung, kein Kundenweg; settings.json liegt vor). Danach läuft der Agent
    /// rechtelos wie nach T1.
    /// </summary>
    /// <returns>null bei Erfolg, sonst der Grund („[T31W] …“).</returns>
    private static async Task<string?> StelleAktuellenStandWiederHerAsync(string geraet, Version soll)
    {
        try
        {
            var ist = Altstand.AgentVersion();
            if (ist != soll)
            {
                Protokolliere("T31", $"Wiederherstellung: Agent v{ist} nach dem Downgrade-Versuch, installiere v{soll} still");
                HaelpMiApp.BeendeAlles();
                var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t31-wiederherstellung.log");
                var exitCode = await Prozess.UeberShellStartenUndWartenAsync(
                    E2EUmgebung.InstallerPfad, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{log}\"{E2EUmgebung.PasswortParameter}", TimeSpan.FromMinutes(10));
                if (exitCode != 0 || Altstand.AgentVersion() != soll)
                {
                    return $"[T31W] Wiederherstellung von v{soll} fehlgeschlagen: Exit-Code {exitCode}, Agent v{Altstand.AgentVersion()} (Log: {log}). " +
                           "Die Folgefälle auf C laufen auf dem falschen Stand.";
                }

                if (E2EUmgebung.LizenzPfad is { } lizenz)
                {
                    File.Copy(lizenz, AppPaths.LicenseFilePath, overwrite: true);
                }
            }

            if (ist != soll || !Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess))
            {
                await StarteAgentRechtelosAsync();
            }

            return null;
        }
        catch (Exception ex)
        {
            return $"[T31W] Wiederherstellung von v{soll} fehlgeschlagen: {ex.GetType().Name}: {ex.Message}";
        }
    }

    // AppId aus HaelpMiCommon.iss.inc; Inno hängt „_is1“ an. Der Installer läuft im 64-Bit-Modus.
    private const string UninstallSchluessel =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1";

    /// <summary>
    /// T40 (I10): Der Installer dieses Stands lehnt ein Downgrade ab. Statt eines noch neueren Installers meldet die
    /// Registry für die Dauer des Tests eine höhere installierte Version; genau dort liest der Installer sie. Anders als in
    /// T31 prüft das den aktuellen Installer, nicht den des Kundenstands.
    /// </summary>
    public static async Task DowngradeAbgelehntAsync(string geraet)
    {
        if (!Altstand.Kundenweg("T40"))
        {
            return;
        }

        const string neuer = "99.0.0";
        var vorher = LadeEinstellungen("T40");
        var agentVersion = Altstand.AgentVersion();
        Assert.True(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), "T40 braucht einen laufenden Agent wie beim Kunden.");
        Directory.CreateDirectory(Artefakte.Ordner);

        var installiert = LiesDisplayVersion();
        Assert.True(!string.IsNullOrEmpty(installiert), $"DisplayVersion fehlt unter HKLM\\{UninstallSchluessel}. {InstallierteVersionImRegister()}");

        SetzeDisplayVersion(neuer);
        try
        {
            var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t40-downgrade.log");
            var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/LOG=\"{log}\"",
                new AssistentOptionen { Dialoge = [new Dialogregel(TextDowngrade, Antwort.OK)], Log = log });
            Assert.True(ergebnis.Dialoge.Count == 1, $"[T40D] Downgrade von v{neuer}: keine Meldung „{TextDowngrade} …“ (Log: {log}).");
            Assert.True(ergebnis.ExitCode is not null and not 0, $"Downgrade-Versuch endete mit Exit-Code {ergebnis.ExitCode} statt einem Fehlercode.");
            PruefeNichtInstalliert("nach dem abgelehnten Downgrade");

            var logStill = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t40-downgrade-still.log");
            var still = await InstallerAssistent.StarteUndFuehreDurchAsync(
                E2EUmgebung.InstallerPfad, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{logStill}\"{E2EUmgebung.PasswortParameter}",
                new AssistentOptionen { Dialoge = [new Dialogregel(TextDowngrade, Antwort.OK)], Log = logStill });
            Assert.True(still.Dialoge.Count == 0, $"Stiller Downgrade-Versuch zeigt trotz /SUPPRESSMSGBOXES eine Meldung (Log: {logStill}).");
            Assert.True(still.ExitCode is not null and not 0, $"[T40D] Stiller Downgrade-Versuch endete mit Exit-Code {still.ExitCode} (Log: {logStill}).");
            Assert.Contains($"Abbruch: Version {neuer} ist installiert", File.ReadAllText(logStill));
            PruefeNichtInstalliert("nach dem stillen Downgrade-Versuch");
        }
        finally
        {
            // Lief die Installation trotzdem durch, steht dort schon wieder die echte Version.
            if (LiesDisplayVersion() == neuer)
            {
                SetzeDisplayVersion(installiert!);
            }
        }

        void PruefeNichtInstalliert(string wann)
        {
            // Eine Installation schriebe DisplayVersion neu.
            Assert.Equal(neuer, LiesDisplayVersion());
            Assert.Equal(agentVersion, Altstand.AgentVersion());
            PruefeUnveraendert(vorher, wann);
            Assert.True(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), $"Der Agent läuft {wann} nicht mehr.");
        }
    }

    // Jedes Mal neu öffnen: Eine Installation löscht den Schlüssel und legt ihn neu an, ein altes Handle wäre ungültig.
    internal static string? LiesDisplayVersion()
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var schluessel = hklm.OpenSubKey(UninstallSchluessel);
        return schluessel?.GetValue("DisplayVersion") as string;
    }

    private static void SetzeDisplayVersion(string version)
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var schluessel = hklm.OpenSubKey(UninstallSchluessel, writable: true)
            ?? throw new InvalidOperationException($"Uninstall-Schlüssel fehlt: HKLM\\{UninstallSchluessel}");
        schluessel.SetValue("DisplayVersion", version);
    }

    /// <summary>
    /// T32 (I11 bis I13): Deinstallation über das Startmenü. „Nein“ auf „Einstellungen entfernen?“ behält settings.json, eine
    /// Neuinstallation per Assistent überspringt die Raum-Seite und behält die Geräte-ID. „Ja“ entfernt alles, danach fragt
    /// die Neuinstallation wieder nach dem Raum. Das Gerät ist danach wie nach T1 installiert, mit neuer Geräte-ID.
    /// </summary>
    public static async Task DeinstallationUeberStartmenueAsync(Role rolle, string geraet)
    {
        if (!Altstand.Kundenweg("T32"))
        {
            return;
        }

        var vorher = LadeEinstellungen("T32");
        Directory.CreateDirectory(Artefakte.Ordner);

        var schluessel = Ausweise.Geraeteschluessel();
        await DeinstalliereAsync(geraet, "nein", datenEntfernen: false);
        Assert.Equal(schluessel, Ausweise.Geraeteschluessel());
        Assert.True(File.Exists(AppPaths.SettingsFilePath), "Nach „Nein“ auf „Einstellungen entfernen?“ fehlt settings.json.");
        PruefeUnveraendert(vorher, "nach der Deinstallation mit „Nein“");

        var logNeu = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t32-behalten.log");
        var neu = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/LOG=\"{logNeu}\"", new AssistentOptionen
        {
            FertigHaken = FertigHaken(rolle),
            MarkeLaufzeitfehler = "[T32A]",
            Log = logNeu,
        });
        Assert.True(neu.ExitCode == 0, $"Neuinstallation über behaltener Konfiguration endete mit Exit-Code {neu.ExitCode}, Log: {logNeu}");
        PruefeUnveraendert(vorher, "nach der Neuinstallation über behaltener Konfiguration");
        await PruefeFensterNachFertigstellenAsync(rolle);
        HaelpMiApp.BeendeAlles();

        await DeinstalliereAsync(geraet, "ja", datenEntfernen: true);
        Ausweise.PruefeEntfernt("t32");
        Assert.False(Directory.Exists(E2EUmgebung.DatenOrdner), $"Nach „Ja“ auf „Einstellungen entfernen?“ existiert {E2EUmgebung.DatenOrdner} noch.");
        var regeln = Prozess.PowerShell("@(Get-NetFirewallRule -DisplayName 'HälpMi Agent','HälpMi Konfiguration' -ErrorAction SilentlyContinue).Count").Trim();
        Assert.True(regeln == "0", $"Nach der Deinstallation sind noch {regeln} HälpMi-Firewall-Regeln vorhanden.");

        var logFrisch = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t32-frisch.log");
        var frisch = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/LOG=\"{logFrisch}\"", new AssistentOptionen
        {
            Raum = E2EUmgebung.Raum,
            Raumnummer = E2EUmgebung.Raumnummer,
            FertigHaken = FertigHaken(rolle),
            MarkeLaufzeitfehler = "[T32A]",
            Log = logFrisch,
        });
        Assert.True(frisch.ExitCode == 0, $"Neuinstallation nach vollständiger Deinstallation endete mit Exit-Code {frisch.ExitCode}, Log: {logFrisch}");
        Assert.True(frisch.RaumSeiteGesehen, $"Nach vollständiger Deinstallation fragte der Installer nicht nach dem Raum (Log: {logFrisch}).");
        Erstinstallation.PruefeSetupLog(logFrisch, "[T32A]");
        await PruefeFensterNachFertigstellenAsync(rolle);

        HaelpMiApp.BeendeAlles();
        if (E2EUmgebung.LizenzPfad is { } lizenz)
        {
            File.Copy(lizenz, AppPaths.LicenseFilePath, overwrite: true);
        }

        await HaelpMiApp.StarteAgentAsync();
    }

    /// <summary>
    /// T38 (I17, I18): Rollenwechsel eines Geräts. User-Setup frisch, Admin-Setup darüber: der Haken „Dashboard öffnen“,
    /// Tray, Startmenü und der Knopf im Einstellungsfenster öffnen das Dashboard, auch bei schon offenem Einstellungsfenster.
    /// Danach User-Setup darüber: kein Dashboard mehr. Geräte-ID und Raum bleiben bei jedem Wechsel gleich.
    /// </summary>
    public static async Task RollenwechselAsync(string geraet)
    {
        if (!Altstand.Kundenweg("T38"))
        {
            return;
        }

        // Nur das Admin-Gerät hat beide Installer; der User-Installer liegt im Programmordner und fällt mit der Deinstallation weg.
        var eingebettet = Path.Combine(E2EUmgebung.ProgrammOrdner, "HaelpMi-User-Setup.exe");
        Assert.True(File.Exists(eingebettet), $"{eingebettet} fehlt - T38 braucht eine Admin-Installation.");
        var userSetup = Path.Combine(Path.GetTempPath(), "HaelpMi-User-Setup-T38.exe");
        File.Copy(eingebettet, userSetup, overwrite: true);
        Directory.CreateDirectory(Artefakte.Ordner);
        try
        {
            await DeinstalliereAsync(geraet, "t38", datenEntfernen: true);
            Ausweise.PruefeEntfernt("t38");

            await InstalliereRolleAsync(userSetup, Role.User, geraet, "1-user", erstinstallation: true);
            if (E2EUmgebung.LizenzPfad is { } lizenz)
            {
                File.Copy(lizenz, AppPaths.LicenseFilePath, overwrite: true);
            }

            var vorher = LadeEinstellungen("T38");
            await StarteAgentRechtelosAsync();

            await InstalliereRolleAsync(E2EUmgebung.InstallerPfad, Role.Admin, geraet, "2-admin", erstinstallation: false);
            PruefeUnveraendert(vorher, "nach dem Admin-Setup über dem User-Setup");
            Ausweise.Pruefe(Role.Admin, vorher.DeviceId, "t38-2-admin");
            await StarteAgentRechtelosAsync();
            await Bedienwege.TrayUndStartmenueAsync(Role.Admin);
            await Bedienwege.RolleInEinstellungenAsync(Role.Admin);

            await InstalliereRolleAsync(userSetup, Role.User, geraet, "3-user", erstinstallation: false);
            PruefeUnveraendert(vorher, "nach dem User-Setup über dem Admin-Setup");
            Ausweise.Pruefe(Role.User, vorher.DeviceId, "t38-3-user");
            await StarteAgentRechtelosAsync();
            await Bedienwege.TrayUndStartmenueAsync(Role.User);
            await Bedienwege.RolleInEinstellungenAsync(Role.User);
        }
        finally
        {
            File.Delete(userSetup);
        }
    }

    private static async Task InstalliereRolleAsync(string installer, Role rolle, string geraet, string schritt, bool erstinstallation)
    {
        var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t38-{schritt}.log");
        var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(installer, $"/LOG=\"{log}\"", new AssistentOptionen
        {
            Raum = erstinstallation ? E2EUmgebung.Raum : null,
            Raumnummer = erstinstallation ? E2EUmgebung.Raumnummer : null,
            Dialoge = erstinstallation ? [] : [new Dialogregel(TextReparatur, Antwort.Ja)],
            FertigHaken = FertigHaken(rolle),
            MarkeLaufzeitfehler = "[T38A]",
            Log = log,
        });
        Assert.True(ergebnis.ExitCode == 0, $"T38 {schritt}: Installer endete mit Exit-Code {ergebnis.ExitCode}, Log: {log}");
        Assert.True(erstinstallation || ergebnis.Dialoge.Count == 1, $"T38 {schritt}: keine Rückfrage „{TextReparatur}“ (Log: {log}).");
        Erstinstallation.PruefeSetupLog(log, "[T38A]", settingsNeu: erstinstallation);
        await PruefeFensterNachFertigstellenAsync(rolle);
    }

    public static Task DeinstalliereAsync(string geraet, string fall, bool datenEntfernen)
    {
        var verknuepfung = DeinstallVerknuepfung();
        return PruefeDeinstallationAsync(fall, datenEntfernen, verknuepfung,
            optionen => InstallerAssistent.StarteVerknuepfungUndFuehreDurchAsync(verknuepfung, "unins000", optionen));
    }

    /// <summary>Deinstaller, den die App gestartet hat (Hinweis „Jetzt deinstallieren“), bedienen und das Ergebnis prüfen.</summary>
    public static Task DeinstallierenLaeuftAsync(string geraet, string fall, bool datenEntfernen) =>
        PruefeDeinstallationAsync(fall, datenEntfernen, DeinstallVerknuepfung(),
            optionen => InstallerAssistent.BedieneGestartetenAsync("unins000", optionen));

    private static async Task PruefeDeinstallationAsync(string fall, bool datenEntfernen, string verknuepfung,
        Func<AssistentOptionen, Task<AssistentErgebnis>> bedienen)
    {
        var ergebnis = await bedienen(new AssistentOptionen
        {
            Dialoge =
            [
                new Dialogregel(TextDatenEntfernen, datenEntfernen ? Antwort.Ja : Antwort.Nein),
                new Dialogregel(TextDeinstallierenBestaetigen, Antwort.Ja),
                new Dialogregel(TextDeinstalliert, Antwort.OK),
            ],
            Log = "(Deinstaller ohne /LOG; Diagnose in HaelpMi-uninstall-diagnostics.log)",
        });
        Assert.True(ergebnis.Dialoge.Any(d => d.Contains(TextDatenEntfernen, StringComparison.Ordinal)),
            $"Deinstallation ({fall}): keine Rückfrage „{TextDatenEntfernen} …“. Meldungen: {string.Join(" / ", ergebnis.Dialoge)}");
        Assert.True(ergebnis.Dialoge.Any(d => d.Contains(TextDeinstalliert, StringComparison.Ordinal)),
            $"Deinstallation ({fall}): keine Abschlussmeldung „{TextDeinstalliert}“. Meldungen: {string.Join(" / ", ergebnis.Dialoge)}");

        var agent = Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe");
        Assert.False(File.Exists(agent), $"Deinstallation ({fall}): {agent} existiert noch.");
        Assert.False(Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess), $"Deinstallation ({fall}): der Agent läuft noch.");
        var aufgabe = Prozess.Ausfuehren("schtasks.exe", $"/Query /TN \"{AutostartRegistrar.TaskName}\"");
        Assert.True(aufgabe.ExitCode != 0, $"Deinstallation ({fall}): geplante Aufgabe '{AutostartRegistrar.TaskName}' existiert noch.");
        Assert.False(File.Exists(HaelpMiApp.VerknuepfungFuer(Role.User)) || File.Exists(verknuepfung),
            $"Deinstallation ({fall}): Startmenü-Einträge sind noch vorhanden.");
    }

    /// <summary>„{cm:UninstallProgram,HälpMi}“ im gemeinsamen Startmenü; der Name kommt aus German.isl („HälpMi entfernen“).</summary>
    private static string DeinstallVerknuepfung()
    {
        var ordner = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "HälpMi");
        Assert.True(Directory.Exists(ordner), $"Startmenü-Ordner fehlt: {ordner}");
        var treffer = Directory.GetFiles(ordner, "*.lnk")
            .Where(f => Path.GetFileName(f).Contains("entfernen", StringComparison.OrdinalIgnoreCase)
                        || Path.GetFileName(f).Contains("deinstall", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.True(treffer.Count == 1, $"Im Startmenü {ordner} kein eindeutiger Eintrag zum Deinstallieren: {string.Join(", ", Directory.GetFiles(ordner))}");
        return treffer[0];
    }

    private static string FertigHaken(Role rolle) => rolle == Role.Admin ? "Dashboard öffnen" : "HälpMi Konfiguration öffnen";

    /// <summary>Haken auf der Fertig-Seite: Admin landet im Dashboard, User in der Konfiguration; danach wieder schließen.</summary>
    private static async Task PruefeFensterNachFertigstellenAsync(Role rolle)
    {
        using var app = new HaelpMiApp();
        var titel = HaelpMiApp.FenstertitelFuerVerknuepfung(rolle);
        try
        {
            app.WarteAufFenster(HaelpMiApp.KonfigProzess, titel, null, FensterTimeout);
        }
        catch (TimeoutException)
        {
            Assert.Fail($"Nach „Fertigstellen“ mit Haken öffnete sich „{titel}“ nicht binnen {FensterTimeout.TotalSeconds:0} s.");
        }

        await Task.Delay(TimeSpan.FromSeconds(1));
        HaelpMiApp.BeendeKonfiguration();
    }

    /// <summary>Wie nach T1/T24: der vom Installer gestartete Agent läuft mit dessen Token, die Tests brauchen ihn rechtelos.</summary>
    public static async Task StarteAgentRechtelosAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(3));
        HaelpMiApp.BeendeAlles();
        await HaelpMiApp.StarteAgentAsync();
    }

    public static OwnSettings LadeEinstellungen(string test)
    {
        Assert.True(File.Exists(AppPaths.SettingsFilePath), $"settings.json fehlt - {test} braucht die Installation aus T1.");
        return JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath)
            ?? throw new InvalidOperationException("settings.json ist nicht lesbar.");
    }

    public static void PruefeUnveraendert(OwnSettings vorher, string wann)
    {
        var jetzt = JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath);
        Assert.True(jetzt is not null, $"settings.json fehlt {wann}.");
        Assert.True(jetzt!.DeviceId == vorher.DeviceId, $"Geräte-ID hat sich {wann} geändert: {vorher.DeviceId} → {jetzt.DeviceId}.");
        Assert.True(jetzt.RoomName == vorher.RoomName && jetzt.RoomNumber == vorher.RoomNumber,
            $"Raum hat sich {wann} geändert: {vorher.RoomName} ({vorher.RoomNumber}) → {jetzt.RoomName} ({jetzt.RoomNumber}).");
    }

    private static int AgentProzesse()
    {
        var prozesse = Process.GetProcessesByName(HaelpMiApp.AgentProzess);
        var anzahl = prozesse.Length;
        foreach (var p in prozesse)
        {
            p.Dispose();
        }

        return anzahl;
    }

    /// <summary>Version des Kundenstands aus dem Dateinamen, den der Workflow vergibt (HaelpMi-User-Setup-0.46.1.exe).</summary>
    public static Version KundenstandVersion(string installer)
    {
        var treffer = System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(installer), @"(\d+)\.(\d+)\.(\d+)$");
        Assert.True(treffer.Success, $"Version des Kundenstands nicht aus dem Dateinamen lesbar: {installer}");
        return new Version(int.Parse(treffer.Groups[1].Value), int.Parse(treffer.Groups[2].Value), int.Parse(treffer.Groups[3].Value));
    }

    private static void Protokolliere(string test, string text)
    {
        Directory.CreateDirectory(Artefakte.Ordner);
        File.AppendAllText(Altstand.ProtokollDatei, $"{test}: {text}{Environment.NewLine}");
    }
}
