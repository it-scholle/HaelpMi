using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using HaelpMi.Core.Autostart;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Sending;
using HaelpMi.Core.Storage;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>T1: stille Installation und Prüfung des Ergebnisses, gemeinsam für A (Admin), B und C (User).</summary>
internal static class Installation
{
    private static readonly TimeSpan InstallerTimeout = TimeSpan.FromMinutes(20);

    /// <summary>Fehlerbild-Marke: Laufzeitfehler des Installer-Skripts in T1 (Assistent).</summary>
    public const string MarkeLaufzeitfehler = "[T1A]";

    /// <summary>
    /// T1: Installation wie beim Kunden per Doppelklick über den Assistenten (<see cref="Altstand.Kundenweg"/>), sonst still
    /// mit vorab geschriebener settings.json. Liegt settings.json schon vor (C nach T30 mit dem Kundenstand), ist es ein
    /// Update: keine Raum-Seite, Geräte-ID und Raum bleiben.
    /// </summary>
    public static async Task InstalliereUndPruefeAsync(Role rolle, string geraet)
    {
        var installer = E2EUmgebung.InstallerPfad;
        Assert.True(File.Exists(installer), $"Installer fehlt: {installer}");
        var update = geraet == "C" && E2EUmgebung.KundenstandInstaller is not null && File.Exists(AppPaths.SettingsFilePath);
        Assert.True(update || !File.Exists(AppPaths.SettingsFilePath),
            "settings.json existiert schon - VM ist nicht auf clean-base, eine Erstinstallation lässt sich so nicht prüfen.");

        var kundenweg = Altstand.Kundenweg("T1");
        if (!(update && kundenweg))
        {
            // Beim Update läuft der alte Agent wie beim Kunden weiter; der Installer muss ihn selbst beenden.
            HaelpMiApp.BeendeAlles();
        }

        Directory.CreateDirectory(Artefakte.Ordner);
        var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}.log");
        var gruppeAusLizenz = E2EUmgebung.LizenzPfad is { } lizenzDatei
            ? JsonFileStore.Load<License>(lizenzDatei)?.CustomerGroupId
            : null;

        OwnSettings? vorgabe;
        if (kundenweg)
        {
            vorgabe = update ? JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath) : null;
            var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(installer, $"/LOG=\"{log}\"", new AssistentOptionen
            {
                Raum = update ? null : E2EUmgebung.Raum,
                Raumnummer = update ? null : E2EUmgebung.Raumnummer,
                // Einmal genügt, die Seite stammt aus dem gemeinsamen Skript.
                PflichtfelderPruefen = !update && rolle == Role.Admin,
                FertigHaken = rolle == Role.Admin ? "Dashboard öffnen" : "HälpMi Konfiguration öffnen",
                MarkeLaufzeitfehler = MarkeLaufzeitfehler,
                Log = log,
            });
            Assert.True(ergebnis.ExitCode == 0, $"Installer endete mit Exit-Code {ergebnis.ExitCode}, Log: {log}");
            Assert.True(update || ergebnis.RaumSeiteGesehen, $"Die Raum-Seite fehlte bei der Erstinstallation, Log: {log}");
            Ausweise.PruefeKontoVorschlag(rolle, ergebnis, log);
            Assert.True(ergebnis.FertigHakenGesehen, $"Die Fertig-Seite mit dem Haken zum Öffnen kam nicht, Log: {log}");
            Erstinstallation.PruefeSetupLog(log, MarkeLaufzeitfehler, settingsNeu: !update);
        }
        else
        {
            vorgabe = SchreibeVorabEinstellungen(rolle, gruppeAusLizenz ?? Guid.Empty);
            if (E2EUmgebung.LizenzPfad is { } lizenz)
            {
                // Wie beim Kunden: lizenz.json liegt vor dem ersten Agent-Start bereit (LicenseReader).
                File.Copy(lizenz, AppPaths.LicenseFilePath, overwrite: true);
            }

            var exitCode = await Prozess.UeberShellStartenUndWartenAsync(
                installer, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{log}\"{E2EUmgebung.PasswortParameter}", InstallerTimeout);
            Assert.True(exitCode == 0, $"Installer endete mit Exit-Code {exitCode}, Log: {log}");
        }

        // FR-34: Machine-Scope unter Program Files und ProgramData.
        Assert.True(Directory.Exists(E2EUmgebung.ProgrammOrdner), $"{E2EUmgebung.ProgrammOrdner} fehlt.");
        foreach (var datei in new[] { HaelpMiApp.AgentProzess + ".exe", HaelpMiApp.KonfigProzess + ".exe", MaintenanceHintLauncher.ExeName, "deployment.json", "installed-by.json" })
        {
            Assert.True(File.Exists(Path.Combine(E2EUmgebung.ProgrammOrdner, datei)), $"{datei} fehlt im Programme-Ordner.");
        }

        // Windows nennt die Dateibeschreibung als Absender: der Wartungshinweis kommt neutral vom Hilfsprogramm,
        // der Agent behält seine eigene Beschreibung (Task-Manager, Autostart-Sprechblase).
        Assert.Equal("Arbeitsplatz-Dienst", FileVersionInfo.GetVersionInfo(Path.Combine(E2EUmgebung.ProgrammOrdner, MaintenanceHintLauncher.ExeName)).FileDescription);
        Assert.NotEqual("Arbeitsplatz-Dienst", FileVersionInfo.GetVersionInfo(Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe")).FileDescription);

        Assert.True(Directory.Exists(E2EUmgebung.DatenOrdner), $"{E2EUmgebung.DatenOrdner} fehlt.");

        // FR-35: Installer-Typ bestimmt die Rolle.
        var deployment = JsonFileStore.Load<DeploymentInfo>(Path.Combine(E2EUmgebung.ProgrammOrdner, "deployment.json"));
        Assert.NotNull(deployment);
        Assert.Equal(rolle, deployment!.Role);

        // MessageValidation.IsPlausible verwirft jede Nachricht mit Null-GUID, ein solcher Installer kann nie kommunizieren.
        Assert.NotEqual(Guid.Empty, deployment.CustomerGroupId);
        if (gruppeAusLizenz is { } gruppe)
        {
            Assert.Equal(gruppe, deployment.CustomerGroupId);
        }

        // FR-3/FR-37: Geräte-ID im Format 8-4-4-4-12, Raum aus der Raum-Seite; eine vorhandene settings.json bleibt unverändert.
        Assert.True(System.Text.RegularExpressions.Regex.IsMatch(Erstinstallation.JsonDeviceId(AppPaths.SettingsFilePath),
                "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$"),
            $"DeviceId in settings.json hat nicht das Format 8-4-4-4-12 (Hex), Log: {log}");
        var settings = JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath);
        Assert.NotNull(settings);
        Assert.NotEqual(Guid.Empty, settings!.DeviceId);
        Assert.Equal(rolle, settings.Role);
        if (vorgabe is not null)
        {
            Assert.Equal(vorgabe.DeviceId, settings.DeviceId);
            Assert.Equal(vorgabe.RoomName, settings.RoomName);
            Assert.Equal(vorgabe.RoomNumber, settings.RoomNumber);
        }
        else
        {
            Assert.Equal(E2EUmgebung.Raum, settings.RoomName);
            Assert.Equal(E2EUmgebung.Raumnummer, settings.RoomNumber);
        }

        // FR-4
        Assert.True(File.Exists(HaelpMiApp.VerknuepfungFuer(rolle)), $"Startmenü-Verknüpfung fehlt: {HaelpMiApp.VerknuepfungFuer(rolle)}");

        // NFR-2: Autostart über die geplante Aufgabe.
        var aufgabe = Prozess.Ausfuehren("schtasks.exe", $"/Query /TN \"{AutostartRegistrar.TaskName}\"");
        Assert.True(aufgabe.ExitCode == 0, $"Geplante Aufgabe '{AutostartRegistrar.TaskName}' fehlt: {aufgabe.Ausgabe}");

        // Ab v0.48.32 legt der Installer den Update-Dienst an (#346; geprüft unten, Marke T1D); ältere Stände nicht.
        var hatUpdateDienst = Altstand.Pruefen("T1", Altstand.UpdateDienst);
        if (!hatUpdateDienst)
        {
            var dienst = Prozess.Ausfuehren("sc.exe", "query HaelpMiUpdateService");
            Assert.True(dienst.ExitCode != 0, "HaelpMiUpdateService ist registriert, laut Installer-Skript sollte es ihn nicht geben.");
        }

        // Die postinstall-Einträge starten Agent und Konfiguration mit dem Token des Installers, je nach Aufrufer
        // erhöht oder in einer fremden Sitzung. Der Test braucht den Agent rechtelos in der eigenen Sitzung, wie nach einer Anmeldung.
        // Bis zu 5 s: ein kalter WPF-Start auf einer langsamen VM zeigt die Abbruchmeldung nicht sofort.
        _t1HatErstinstallationBeobachtet = false;
        _agentInEigenerSitzung = false;
        _abbruchNachInstallation = null;
        var bis = DateTime.UtcNow.AddSeconds(5);
        do
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250));
            _agentInEigenerSitzung |= Prozess.LaeuftInEigenerSitzung(HaelpMiApp.AgentProzess);
            _abbruchNachInstallation = AbbruchfensterDesAgents();
        }
        while (_abbruchNachInstallation is null && DateTime.UtcNow < bis);

        _t1HatErstinstallationBeobachtet = true;
        if (kundenweg)
        {
            // Haken auf der Fertig-Seite (I4): Admin landet im Dashboard, User in der Konfiguration.
            using var app = new HaelpMiApp();
            try
            {
                app.WarteAufFenster(HaelpMiApp.KonfigProzess, HaelpMiApp.FenstertitelFuerVerknuepfung(rolle), null, TimeSpan.FromSeconds(30));
            }
            catch (TimeoutException)
            {
                Assert.Fail($"Nach „Fertigstellen“ mit Haken öffnete sich „{HaelpMiApp.FenstertitelFuerVerknuepfung(rolle)}“ nicht binnen 30 s.");
            }
        }

        HaelpMiApp.BeendeAlles();
        if (kundenweg && !update && E2EUmgebung.LizenzPfad is { } lizenzNachher)
        {
            // Der Assistent legt %ProgramData%\HaelpMi mit seinen Rechten an; die Lizenz kommt danach, vor dem rechtelosen Start.
            // Wie der Kunde sie einspielt, prüft T9 (Dashboard) bzw. die Übernahme per Gossip.
            File.Copy(lizenzNachher, AppPaths.LicenseFilePath, overwrite: true);
        }

        await HaelpMiApp.StarteAgentAsync();
        Rendezvous.Signal($"{geraet.ToLowerInvariant()}-installiert", settings.DeviceId.ToString());

        // Nach dem Signal, damit eine fehlende Regel nur T1 rot macht und die Gegenseite nicht ins Zeitlimit läuft.
        // Ohne eigene Programmregel zeigt Windows beim ersten Lauschen den Firewall-Dialog, der das Alarmfenster verdeckt;
        // das Dashboard (HaelpMi.Config.exe) öffnet nur in der Admin-Rolle Sockets.
        var agentExe = Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe");
        if (Altstand.Pruefen("T1", Altstand.Programmregeln))
        {
            MitMarke(Altstand.Programmregeln, () =>
            {
                PruefeProgrammregel("HälpMi Agent", agentExe);
                if (rolle == Role.Admin)
                {
                    PruefeProgrammregel("HälpMi Konfiguration", HaelpMiApp.KonfigExe);
                }
            });
        }

        if (Altstand.Pruefen("T1", Altstand.RegelnVorErstemStart))
        {
            var regelProgramme = new List<string> { HaelpMiApp.AgentProzess + ".exe" };
            if (rolle == Role.Admin)
            {
                regelProgramme.Add(HaelpMiApp.KonfigProzess + ".exe");
            }

            MitMarke(Altstand.RegelnVorErstemStart, () =>
            {
                PruefeRegelnVorErstemStart(log, regelProgramme);
                PruefeKeineBlockregel(agentExe, HaelpMiApp.KonfigExe);
            });
        }

        if (Altstand.Pruefen("T1", Altstand.BetriebsLog))
        {
            MitMarke(Altstand.BetriebsLog, PruefeBetriebsLog);
        }

        if (hatUpdateDienst)
        {
            MitMarke(Altstand.UpdateDienst, PruefeUpdateDienst);
        }
    }

    /// <summary>
    /// Auch ein User-PC braucht den Update-Dienst (#346): als SYSTEM, automatischer Start, Ordner HaelpMi-Update nur für SYSTEM und
    /// Administratoren. Der Installer wartet den Start nicht ab; der Dienst muss danach trotzdem von selbst „läuft“ erreichen (#352,
    /// vorher Fehler 1053 nach 30 s), auch mit aktivem Echtzeitschutz der Test-VMs.
    /// </summary>
    private static void PruefeUpdateDienst()
    {
        var ausgabe = Prozess.PowerShell(
            "$d = Get-CimInstance Win32_Service | Where-Object { $_.Name -eq 'HaelpMiUpdateService' }; " +
            "if ($null -eq $d) { 'Dienst fehlt'; return }; " +
            "$ordner = Join-Path $env:ProgramFiles 'HaelpMi-Update'; " +
            "$fremde = @(if (Test-Path $ordner) { (Get-Acl $ordner).Access | Where-Object { @('NT AUTHORITY\\SYSTEM', 'BUILTIN\\Administrators') -notcontains $_.IdentityReference.Value } | ForEach-Object { $_.IdentityReference.Value } }); " +
            "'{0}|{1}|{2}|{3}' -f $d.StartName, $d.StartMode, (Test-Path $ordner), $fremde.Count");
        Assert.Equal("LocalSystem|Auto|True|0", ausgabe);

        var zustand = WarteAufDienstStart(DienstStartFrist);
        Assert.True(
            zustand == "Running",
            $"Der Update-Dienst läuft {DienstStartFrist.TotalSeconds:F0} s nach der Installation nicht (Zustand {zustand}); Fehler 1053 heißt, er meldete sich nicht innerhalb von 30 s beim Dienststeuerungs-Manager (#352). Ursachen siehe dienst-diagnose.txt und service.log in HaelpMi-Update.");
    }

    private static readonly TimeSpan DienstStartFrist = TimeSpan.FromSeconds(60);

    private static string WarteAufDienstStart(TimeSpan frist)
    {
        var ende = DateTime.UtcNow + frist;
        string zustand;
        do
        {
            zustand = Prozess.PowerShell("(Get-Service -Name 'HaelpMiUpdateService' -ErrorAction SilentlyContinue).Status").Trim();
            if (zustand == "Running")
            {
                return zustand;
            }

            Thread.Sleep(TimeSpan.FromSeconds(2));
        }
        while (DateTime.UtcNow < ende);

        return string.IsNullOrEmpty(zustand) ? "unbekannt" : zustand;
    }

    /// <summary>Setzt die Fehlerbild-Marke des Merkmals vor jede Assert-Meldung, damit ein Negativtest z. B. mit T1R nur diesen Grund zählt.</summary>
    private static void MitMarke(Altstand.Merkmal merkmal, Action pruefung)
    {
        try
        {
            pruefung();
        }
        catch (Xunit.Sdk.XunitException e)
        {
            throw new Xunit.Sdk.XunitException($"[{merkmal.Marke}] {e.Message}", e);
        }
    }

    /// <summary>Betriebs-Log des Agents (AGENTS.md Teil A): agent.log neben crash.log, eine JSON-Zeile je Eintrag, Start als INFO.</summary>
    private static void PruefeBetriebsLog()
    {
        var datei = Path.Combine(E2EUmgebung.DatenOrdner, "agent.log");
        Assert.True(File.Exists(datei), $"agent.log fehlt in {E2EUmgebung.DatenOrdner}.");

        using var strom = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var leser = new StreamReader(strom);
        var zeilen = leser.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.NotEmpty(zeilen);
        var stufen = new[] { "FEHLER", "WARNUNG", "INFO", "DEBUG" };
        foreach (var zeile in zeilen)
        {
            using var json = System.Text.Json.JsonDocument.Parse(zeile);
            var wurzel = json.RootElement;
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}[+-]\d{2}:\d{2}$", wurzel.GetProperty("zeit").GetString());
            Assert.Contains(wurzel.GetProperty("stufe").GetString(), stufen);
            Assert.Equal("agent", wurzel.GetProperty("prozess").GetString());
            Assert.False(string.IsNullOrEmpty(wurzel.GetProperty("modul").GetString()), $"Eintrag ohne Modul: {zeile}");
            Assert.False(string.IsNullOrEmpty(wurzel.GetProperty("meldung").GetString()), $"Eintrag ohne Meldung: {zeile}");
        }

        Assert.Contains(zeilen, z => z.Contains("\"stufe\":\"INFO\"", StringComparison.Ordinal) && z.Contains("gestartet", StringComparison.Ordinal));
        Assert.DoesNotContain(zeilen, z => z.Contains("\"stufe\":\"DEBUG\"", StringComparison.Ordinal));
    }

    /// <summary>
    /// T24: Legt vor einer Reparatur-Installation eine lokale Block-Regel für den Agent an, wie Windows sie nach einer
    /// abgebrochenen Firewall-Abfrage hinterlässt, und eine Kontrollregel für eine gleichnamige .exe außerhalb des
    /// Programmordners. Der Installer muss nur die erste entfernen und das im Setup-Log festhalten.
    /// </summary>
    public static async Task RepariereMitBlockregelAsync(Role rolle, string geraet)
    {
        const string Ziel = "HaelpMi E2E T24 Block Agent";
        const string Kontrolle = "HaelpMi E2E T24 Block fremd";
        var agentExe = Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe");
        var fremdeExe = Path.Combine(E2EUmgebung.Wurzel, "fremd", HaelpMiApp.AgentProzess + ".exe");

        Assert.True(File.Exists(agentExe), $"{agentExe} fehlt - T24 braucht die Installation aus T1 (Filter z. B. Bereich=Basis|Bereich=R222).");

        try
        {
            Prozess.PowerShell(
                $"New-NetFirewallRule -DisplayName '{Ziel}' -Direction Inbound -Action Block -Profile Any -Program '{agentExe}' | Out-Null; " +
                $"New-NetFirewallRule -DisplayName '{Kontrolle}' -Direction Inbound -Action Block -Profile Any -Program '{fremdeExe}' | Out-Null; 'ok'");
            Assert.Contains(Ziel, BlockRegelnFuer(agentExe));

            HaelpMiApp.BeendeAlles();
            Directory.CreateDirectory(Artefakte.Ordner);
            var log = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-reparatur.log");
            var exitCode = await Prozess.UeberShellStartenUndWartenAsync(
                E2EUmgebung.InstallerPfad, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{log}\"{E2EUmgebung.PasswortParameter}", InstallerTimeout);
            Assert.True(exitCode == 0, $"Reparatur-Installation endete mit Exit-Code {exitCode}, Log: {log}");

            PruefeKeineBlockregel(agentExe, HaelpMiApp.KonfigExe);
            PruefeProgrammregel("HälpMi Agent", agentExe);
            if (rolle == Role.Admin)
            {
                PruefeProgrammregel("HälpMi Konfiguration", HaelpMiApp.KonfigExe);
            }

            Assert.True(BlockRegelnFuer(fremdeExe).Contains(Kontrolle, StringComparison.Ordinal),
                $"Der Installer hat die Block-Regel für {fremdeExe} außerhalb des Programmordners entfernt (Filter zu breit), Log: {log}");

            // Der Installer löscht per netsh nach Programmpfad (ohne PowerShell); Rückgabecode 0 heißt: Regeln gelöscht.
            var zeilen = File.ReadAllLines(log);
            Assert.True(zeilen.Any(z => z.Contains("netsh advfirewall firewall delete rule name=all dir=in program=", StringComparison.Ordinal)
                    && z.Contains("\\" + HaelpMiApp.AgentProzess + ".exe\"", StringComparison.OrdinalIgnoreCase)
                    && z.Contains("Rückgabecode 0", StringComparison.Ordinal)),
                $"Setup-Log {log} enthält keine netsh-Zeile „delete rule … program=…{HaelpMiApp.AgentProzess}.exe“ mit Rückgabecode 0.");
            Assert.DoesNotContain(zeilen, z => z.Contains("powershell", StringComparison.OrdinalIgnoreCase) && z.Contains("Firewall", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(zeilen, z => z.Contains(Kontrolle, StringComparison.Ordinal) || z.Contains(fremdeExe, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Prozess.PowerShell(
                $"Remove-NetFirewallRule -DisplayName '{Ziel}' -ErrorAction SilentlyContinue; " +
                $"Remove-NetFirewallRule -DisplayName '{Kontrolle}' -ErrorAction SilentlyContinue; 'ok'");
            // Wie in T1: der vom Installer gestartete Agent läuft mit dessen Token, der Test braucht ihn rechtelos.
            await Task.Delay(TimeSpan.FromSeconds(3));
            HaelpMiApp.BeendeAlles();
            await HaelpMiApp.StarteAgentAsync();
        }
    }

    /// <summary>
    /// Startet ein HälpMi-Prozess vor seiner Allow-Regel und lauscht, fragt Windows nach; eine abgebrochene
    /// Abfrage legt Inbound-Block-Regeln an, die die Allow-Regel schlagen (Gerät empfängt keinen Alarm).
    /// </summary>
    /// <param name="programme">Dateinamen der Programme, deren netsh-„add rule“ vor dem ersten [Run]-Start stehen muss.</param>
    private static void PruefeRegelnVorErstemStart(string setupLog, IReadOnlyList<string> programme)
    {
        var zeilen = File.ReadAllLines(setupLog);
        var ersterStart = ErsterHaelpMiStart(setupLog, zeilen);

        foreach (var programm in programme)
        {
            var regel = Array.FindIndex(zeilen, z =>
                z.Contains("netsh advfirewall firewall add rule", StringComparison.Ordinal)
                && z.Contains("\\" + programm + "\"", StringComparison.OrdinalIgnoreCase)
                && z.Contains("Rückgabecode 0", StringComparison.Ordinal));
            Assert.True(regel >= 0, $"Setup-Log {setupLog} enthält kein erfolgreiches netsh „add rule“ für {programm}.");
            Assert.True(regel < ersterStart,
                $"Firewall-Regel für {programm} entstand erst in Zeile {regel + 1}, der erste HälpMi-Start steht schon in " +
                $"Zeile {ersterStart + 1}: {zeilen[ersterStart].Trim()}");
        }
    }

    /// <summary>
    /// T25: Ohne deployment.json bricht der Agent beim Start mit „Installation unvollständig“ ab. Prüft im Setup-Log
    /// der Erstinstallation aus T1, dass alle drei Installationsdateien vor dem ersten HälpMi-Start aus [Run] geschrieben
    /// bzw. (settings.json aus der Vorgabe) vorgefunden wurden und dass alle Dateien danach im Programm- bzw. Datenordner liegen.
    /// </summary>
    public static void PruefeDateienVorErstemStart(string geraet)
    {
        Assert.True(_t1HatErstinstallationBeobachtet,
            "T1 lief in diesem Lauf nicht oder scheiterte vor dem Agent-Start (Filter z. B. Bereich=Basis|Bereich=R229, sonst Fehler in T1 ansehen).");
        // MainWindowTitle sieht nur Fenster der eigenen Sitzung; ohne Agent dort wäre die Fensterprüfung blind.
        Assert.True(_agentInEigenerSitzung,
            "Der vom Installer gestartete Agent lief nicht in der Sitzung des Tests, die Abbruchmeldung ist so nicht prüfbar.");
        Assert.True(_abbruchNachInstallation is null,
            $"Der vom Installer gestartete Agent zeigte nach der Erstinstallation „{_abbruchNachInstallation}“ (deployment.json fehlte beim Start).");

        var setupLog = Path.Combine(Artefakte.Ordner, $"installer-{geraet}.log");
        Assert.True(File.Exists(setupLog), $"{setupLog} fehlt - T25 braucht die Erstinstallation aus T1 (Filter z. B. Bereich=Basis|Bereich=R229).");

        var zeilen = File.ReadAllLines(setupLog);
        var ersterStart = ErsterHaelpMiStart(setupLog, zeilen);
        foreach (var (datei, pfad) in new[]
                 {
                     ("settings.json", AppPaths.SettingsFilePath),
                     ("installed-by.json", Path.Combine(E2EUmgebung.ProgrammOrdner, "installed-by.json")),
                     ("deployment.json", Path.Combine(E2EUmgebung.ProgrammOrdner, "deployment.json")),
                 })
        {
            var zeile = Array.FindIndex(zeilen, z =>
                z.Contains("Installationsdatei ", StringComparison.Ordinal) && z.EndsWith(": " + datei, StringComparison.Ordinal));
            Assert.True(zeile >= 0, $"Setup-Log {setupLog} enthält keine Zeile „Installationsdatei …: {datei}“.");
            Assert.True(zeile < ersterStart,
                $"{datei} entstand erst in Zeile {zeile + 1}, der erste HälpMi-Start steht schon in Zeile {ersterStart + 1}: {zeilen[ersterStart].Trim()}");
            Assert.True(File.Exists(pfad), $"{pfad} fehlt nach der Installation.");
        }
    }

    private static string? _abbruchNachInstallation;
    private static bool _agentInEigenerSitzung;
    private static bool _t1HatErstinstallationBeobachtet;

    /// <summary>Titel der Meldung, mit der der Agent ohne settings.json/deployment.json abbricht (App.xaml.cs), sonst null.</summary>
    private static string? AbbruchfensterDesAgents()
    {
        foreach (var prozess in System.Diagnostics.Process.GetProcessesByName(HaelpMiApp.AgentProzess))
        {
            using (prozess)
            {
                if (prozess.SessionId == Prozess.EigeneSitzung && prozess.MainWindowTitle.Contains("Installation unvollständig", StringComparison.Ordinal))
                {
                    return prozess.MainWindowTitle;
                }
            }
        }

        return null;
    }

    private static int ErsterHaelpMiStart(string setupLog, string[] zeilen)
    {
        var ersterStart = Array.FindIndex(zeilen, z =>
            z.Contains("Filename:", StringComparison.Ordinal)
            && (z.Contains(HaelpMiApp.AgentProzess + ".exe", StringComparison.OrdinalIgnoreCase)
                || z.Contains(HaelpMiApp.KonfigProzess + ".exe", StringComparison.OrdinalIgnoreCase)));
        Assert.True(ersterStart >= 0, $"Setup-Log {setupLog} enthält keinen [Run]-Start von Agent oder Konfiguration.");
        return ersterStart;
    }

    public static void PruefeKeineBlockregel(params string[] programme)
    {
        var ausgabe = BlockRegelnFuer(programme);
        Assert.True(string.IsNullOrWhiteSpace(ausgabe),
            $"Inbound-Block-Regeln für HälpMi-Programme vorhanden (Windows-Abfrage abgebrochen?):\n{ausgabe}");
    }

    /// <summary>Inbound-Block-Regeln aller Speicher (auch GPO) mit genau einem der Programme, je Zeile „Name|Profil|Programm“.</summary>
    public static string BlockRegelnFuer(params string[] programme)
    {
        // Ohne -Direction/-Action: Get-NetFirewallRule meldet bei null Treffern einen Fehler, PowerShell endet dann mit 1.
        var liste = string.Join(",", programme.Select(p => $"'{p}'"));
        return Prozess.PowerShell(
            $"$p = @({liste}); " +
            "Get-NetFirewallApplicationFilter -PolicyStore ActiveStore | Where-Object { $p -contains [Environment]::ExpandEnvironmentVariables([string]$_.Program) } | ForEach-Object { " +
            "$prog = $_.Program; $_ | Get-NetFirewallRule -PolicyStore ActiveStore | Where-Object { $_.Direction -eq 'Inbound' -and $_.Action -eq 'Block' } | ForEach-Object { " +
            "'{0}|{1}|{2}' -f $_.DisplayName, $_.Profile, $prog } }",
            TimeSpan.FromMinutes(4)); // Erst die Programmfilter, dann nur deren Regeln: je Regel eine CIM-Abfrage brauchte auf VM B (Defender-Last) über 4 min.
    }

    /// <summary>
    /// Die Installer brechen eine stille Erstinstallation ohne settings.json ab (FR-37, InitializeSetup in
    /// HaelpMiCommon.iss.inc). Liegt sie schon vor, überspringen sie die Raum-Seite und schreiben sie nicht
    /// neu (ShouldSkipPage, CurStepChanged) - so wird die stille Installation möglich.
    /// </summary>
    /// <param name="gruppe">CustomerGroupId des Laufs aus lizenz.json; nur Cache wie in WriteSettingsJson, zur Laufzeit gilt deployment.json.</param>
    private static OwnSettings SchreibeVorabEinstellungen(Role rolle, Guid gruppe)
    {
        var ordner = new DirectoryInfo(E2EUmgebung.DatenOrdner);
        ordner.Create();

        // Wie [Dirs] users-modify im Installer: der rechtelose Agent muss hier schreiben können,
        // unabhängig davon, ob Inno die Rechte auf einen schon vorhandenen Ordner nochmals setzt.
        var acl = ordner.GetAccessControl();
        acl.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
            FileSystemRights.Modify,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow));
        ordner.SetAccessControl(acl);

        // Felder wie in WriteSettingsJson (HaelpMiCommon.iss.inc).
        var settings = new OwnSettings
        {
            DeviceId = Guid.NewGuid(),
            ComputerName = Environment.MachineName,
            RoomName = E2EUmgebung.Raum,
            RoomNumber = E2EUmgebung.Raumnummer,
            Role = rolle,
            CustomerGroupId = gruppe,
            AppliedConfigVersion = 0,
            FirstRunCompleted = true,
        };
        JsonFileStore.Save(AppPaths.SettingsFilePath, settings);
        return settings;
    }

    public static void PruefeProgrammregel(string name, string programm)
    {
        var ausgabe = Prozess.PowerShell(
            $"$r = @(Get-NetFirewallRule -DisplayName '{name}' -ErrorAction SilentlyContinue); " +
            "if ($r.Count -ne 1) { 'Anzahl Regeln: ' + $r.Count; return }; " +
            "$a = $r[0] | Get-NetFirewallApplicationFilter; " +
            "'{0}|{1}|{2}|{3}|{4}' -f $r[0].Enabled, $r[0].Direction, $r[0].Action, $r[0].Profile, $a.Program",
            TimeSpan.FromMinutes(4));
        Assert.Equal($"True|Inbound|Allow|Any|{programm}", ausgabe, ignoreCase: true);
    }
}
