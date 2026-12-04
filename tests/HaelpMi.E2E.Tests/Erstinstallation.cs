using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;
using FlaUI.UIA3;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// T27: Erstinstallation ohne vorab geschriebene settings.json. T1 schreibt settings.json vorab (sonst bricht die stille
/// Installation ab), deshalb erreicht nur dieser Fall WriteSettingsJson/GenerateDeviceId im Installer. Deinstalliert still
/// (entfernt auch %ProgramData%\HaelpMi) und führt dann den Assistenten des Installers per UI-Automation durch.
/// </summary>
internal static class Erstinstallation
{
    /// <summary>Fehlerbild-Marke: Laufzeitfehler des Installer-Skripts (vor dem Fix Access violation in combase.dll).</summary>
    public const string MarkeLaufzeitfehler = "[T27A]";

    private static readonly TimeSpan InstallerTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SeitenTimeout = TimeSpan.FromSeconds(60);

    // Bis zum ersten Fenster: der Stub entpackt das ganze Setup (~60 MB) nach %TEMP%, auf den VMs dauerte das bis 26 s.
    private static readonly TimeSpan ErstesFensterTimeout = TimeSpan.FromMinutes(3);

    // Beschriftungen aus compiler:Languages\German.isl ohne '&'; sie bestimmen, welcher Knopf weiterführt.
    // Verglichen wird ohne „>“ und Leerzeichen am Ende, die Inno-Versionen schreiben „Weiter >“ unterschiedlich.
    private static readonly string[] Weiterknoepfe = ["Weiter", "Installieren", "Fertigstellen"];

    // Fenstertitel aus German.isl (SetupWindowTitle "Setup - %1"); die Klasse ist der VCL-Name des Assistenten.
    private const string AssistentKlasse = "TWizardForm";
    private const string AssistentTitelAnfang = "Setup - ";

    public static async Task DeinstalliereUndInstalliereInteraktivAsync(Role rolle, string geraet)
    {
        var deinstaller = Path.Combine(E2EUmgebung.ProgrammOrdner, "unins000.exe");
        Assert.True(File.Exists(deinstaller), $"{deinstaller} fehlt - T27 braucht die Installation aus T1 (Filter z. B. Bereich=Basis|Bereich=R254).");

        HaelpMiApp.BeendeAlles();
        Directory.CreateDirectory(Artefakte.Ordner);
        var deinstallLog = Path.Combine(Artefakte.Ordner, $"deinstaller-{geraet}-t27.log");
        var exitDeinstall = await Prozess.UeberShellStartenUndWartenAsync(
            deinstaller, $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=\"{deinstallLog}\"", InstallerTimeout);
        Assert.True(exitDeinstall == 0, $"Deinstallation endete mit Exit-Code {exitDeinstall}, Log: {deinstallLog}");
        await WarteAufDeinstallationsendeAsync(deinstallLog);
        Assert.False(File.Exists(AppPaths.SettingsFilePath),
            $"{AppPaths.SettingsFilePath} existiert nach der stillen Deinstallation noch; ohne Erstinstallation lässt sich T27 nicht prüfen.");

        // %ProgramData%\HaelpMi bleibt bis zur Installation leer wie bei einem neuen Gerät; der Installer legt den Ordner mit
        // seinen Rechten an ([Dirs]). lizenz.json kommt erst danach, vor dem rechtelosen Neustart des Agents.
        var raum = E2EUmgebung.Raum + " T27";
        var raumnummer = E2EUmgebung.Raumnummer;
        var setupLog = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t27.log");
        using var installer = Process.Start(new ProcessStartInfo(E2EUmgebung.InstallerPfad, $"/LOG=\"{setupLog}\"") { UseShellExecute = true })
            ?? throw new InvalidOperationException($"{E2EUmgebung.InstallerPfad} ließ sich nicht starten.");
        try
        {
            using var automation = new UIA3Automation();
            await FuehreAssistentDurchAsync(automation, installer, raum, raumnummer, setupLog);
        }
        finally
        {
            if (!installer.HasExited)
            {
                // Hängt der Assistent (z. B. hinter einem Fehlerdialog), darf er die VM nicht blockieren.
                try
                {
                    installer.Kill(entireProcessTree: true);
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException)
                {
                    // Darf die eigentliche Fehlermeldung (z. B. mit [T27A]) nicht ersetzen.
                    Console.WriteLine($"T27: Installer ließ sich nicht beenden ({ex.Message}).");
                }
            }
        }

        Assert.True(installer.ExitCode == 0, $"Installer endete mit Exit-Code {installer.ExitCode}, Log: {setupLog}");
        PruefeSetupLog(setupLog);

        Assert.True(File.Exists(AppPaths.SettingsFilePath), $"{AppPaths.SettingsFilePath} fehlt nach der Erstinstallation, Log: {setupLog}");
        var deviceId = JsonDeviceId(AppPaths.SettingsFilePath);
        Assert.True(Regex.IsMatch(deviceId, "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$"),
            $"DeviceId in settings.json hat nicht das Format 8-4-4-4-12 (Hex): '{deviceId}'");
        var settings = JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath);
        Assert.NotNull(settings);
        Assert.NotEqual(Guid.Empty, settings!.DeviceId);
        Assert.Equal(raum, settings.RoomName);
        Assert.Equal(raumnummer, settings.RoomNumber);
        Assert.Equal(rolle, settings.Role);

        var deploymentPfad = Path.Combine(E2EUmgebung.ProgrammOrdner, "deployment.json");
        Assert.True(File.Exists(deploymentPfad), $"deployment.json fehlt im Programmordner, Log: {setupLog}");
        var deployment = JsonFileStore.Load<DeploymentInfo>(deploymentPfad);
        Assert.NotNull(deployment);
        Assert.Equal(rolle, deployment!.Role);

        // Wie in T24: die vom Installer gestarteten Prozesse laufen mit dessen Token, danach rechtelos weiter.
        await Task.Delay(TimeSpan.FromSeconds(3));
        HaelpMiApp.BeendeAlles();
        if (E2EUmgebung.LizenzPfad is { } lizenz)
        {
            File.Copy(lizenz, AppPaths.LicenseFilePath, overwrite: true);
        }

        await HaelpMiApp.StarteAgentAsync();
    }

    /// <summary>
    /// Klickt sich durch die Seiten, ohne ihre Reihenfolge festzuschreiben: Auf der Raum-Seite werden beide Felder
    /// gefüllt, sonst führt der sichtbare Knopf „Weiter“, „Installieren“ bzw. „Fertigstellen“ weiter. Jeder Dialog des
    /// Installers (Laufzeitfehler, Pflichtfeld-Meldung, …) beendet den Test mit seinem Text.
    /// </summary>
    private static async Task FuehreAssistentDurchAsync(UIA3Automation automation, Process installer, string raum, string raumnummer, string setupLog)
    {
        var raumSeiteGefuellt = false;
        var fensterGesehen = false;
        var frist = DateTime.UtcNow + InstallerTimeout;
        var letzterFortschritt = DateTime.UtcNow;
        var letzteGeklickteSeite = string.Empty;
        var klicksAufSeite = 0;
        while (!installer.HasExited)
        {
            Assert.True(DateTime.UtcNow < frist, $"Installer lief länger als {InstallerTimeout}, Log: {setupLog}");

            var assistent = FindeAssistent(automation);
            fensterGesehen |= assistent is not null;
            if (FindeFremdesFenster(automation, installer, assistent) is { } dialog)
            {
                var text = DialogText(dialog);
                SchliesseDialog(dialog);
                var marke = IstLaufzeitfehler(text) ? MarkeLaufzeitfehler + " " : string.Empty;
                Assert.Fail($"{marke}Der Installer zeigte bei der Erstinstallation ohne settings.json einen Dialog: {text} (Log: {setupLog})");
            }

            if (assistent is not null && Gilt(() => Sichtbar(assistent, "Raumbezeichnung:")) && !raumSeiteGefuellt)
            {
                // Nach Lage statt nach UIA-Baumreihenfolge: Raumbezeichnung steht über der Raumnummer (InitializeWizard).
                var felder = assistent.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit))
                    .Where(e => Gilt(() => !Verdeckt(e))).OrderBy(e => e.BoundingRectangle.Top).ToList();
                Assert.True(felder.Count == 2, $"Raum-Seite: {felder.Count} sichtbare Eingabefelder statt 2.");
                felder[0].AsTextBox().Text = raum;
                felder[1].AsTextBox().Text = raumnummer;
                raumSeiteGefuellt = true;
            }

            if (assistent is not null && Weiterknopf(assistent) is { } knopf)
            {
                var seite = Seitenkennung(assistent);
                Assert.True(seite != letzteGeklickteSeite || klicksAufSeite < 2,
                    $"Der Assistent bleibt nach zwei Klicks ohne Meldung auf derselben Seite: {seite} (Log: {setupLog})");
                try
                {
                    Druecke(knopf);
                }
                catch (Exception ex) when (IstUiaFehler(ex))
                {
                    // Seite wechselte zwischen Suchen und Klicken; die nächste Runde sieht den neuen Stand.
                    await Task.Delay(TimeSpan.FromMilliseconds(300));
                    continue;
                }

                klicksAufSeite = seite == letzteGeklickteSeite ? klicksAufSeite + 1 : 1;
                letzteGeklickteSeite = seite;
                letzterFortschritt = DateTime.UtcNow;
                await WarteAufSeitenwechselAsync(automation, installer, assistent, seite);
                continue;
            }

            // Während des Kopierens gibt es keinen Weiter-Knopf; verschwindet der Assistent ganz, hängt der Installer.
            var fensterTimeout = fensterGesehen ? SeitenTimeout : ErstesFensterTimeout;
            if (assistent is null && DateTime.UtcNow - letzterFortschritt > fensterTimeout)
            {
                Assert.Fail($"Kein Fenster des Installers seit {fensterTimeout} (Titel „{AssistentTitelAnfang}…“), Log: {setupLog}");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        Assert.True(raumSeiteGefuellt, $"Die Raum-Seite wurde nicht angezeigt, obwohl keine settings.json vorlag (Log: {setupLog}).");
    }

    /// <summary>
    /// Invoke wirkt bei Win32-Knöpfen asynchron. Ohne Warten sähe die nächste Runde auf einer langsamen VM noch die alte
    /// Seite und klickte ein zweites Mal, dann auf der leeren Raum-Seite. Ein Dialog oder das Prozessende beendet das Warten.
    /// </summary>
    private static async Task WarteAufSeitenwechselAsync(UIA3Automation automation, Process installer, AutomationElement assistent, string vorher)
    {
        var bis = DateTime.UtcNow + SeitenTimeout;
        while (DateTime.UtcNow < bis && !installer.HasExited)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            if (FindeFremdesFenster(automation, installer, assistent) is not null || Seitenkennung(assistent) != vorher)
            {
                return;
            }
        }
    }

    /// <summary>Sichtbare Texte des Assistenten; jede Seite hat eigene Überschrift und Beschreibung.</summary>
    private static string Seitenkennung(AutomationElement assistent)
    {
        try
        {
            return string.Join("|", assistent.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                .Where(t => !Verdeckt(t)).Select(t => t.Properties.Name.ValueOrDefault));
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            // Fenster wird gerade umgebaut oder geschlossen: zählt als Wechsel.
            return Guid.NewGuid().ToString();
        }
    }

    /// <summary>
    /// unins000.exe kopiert sich nach %TEMP% und kehrt zurück, bevor diese zweite Phase fertig ist; %ProgramData%\HaelpMi
    /// löscht erst deren usPostUninstall. Ihr Ende steht im Log: „Log closed.“ ist die letzte Zeile jedes Laufs.
    /// </summary>
    private static async Task WarteAufDeinstallationsendeAsync(string deinstallLog)
    {
        var frist = DateTime.UtcNow + InstallerTimeout;
        string[] zeilen = [];
        while (DateTime.UtcNow < frist)
        {
            zeilen = LiesGeteilt(deinstallLog);
            if (zeilen.Any(z => z.Contains("Log closed.", StringComparison.Ordinal)))
            {
                Assert.True(zeilen.Any(z => z.Contains("Uninstallation process succeeded.", StringComparison.Ordinal)),
                    $"Die Deinstallation endete ohne Erfolgsmeldung, Log: {deinstallLog}");
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        Assert.Fail($"Die zweite Phase der Deinstallation war nach {InstallerTimeout} nicht fertig ({zeilen.Length} Logzeilen), Log: {deinstallLog}");
    }

    // Die zweite Phase hält das Log zum Schreiben offen; es fehlt auch, solange sie noch nicht gestartet ist.
    private static string[] LiesGeteilt(string pfad)
    {
        if (!File.Exists(pfad))
        {
            return [];
        }

        using var strom = new FileStream(pfad, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var leser = new StreamReader(strom);
        return leser.ReadToEnd().Split('\n');
    }

    private static void PruefeSetupLog(string setupLog)
    {
        Assert.True(File.Exists(setupLog), $"{setupLog} fehlt.");
        var zeilen = File.ReadAllLines(setupLog);
        var fehler = zeilen.Where(IstLaufzeitfehler).ToList();
        Assert.True(fehler.Count == 0, $"{MarkeLaufzeitfehler} Setup-Log {setupLog} enthält Laufzeitfehler:\n{string.Join("\n", fehler)}");
        foreach (var datei in new[] { "settings.json", "deployment.json" })
        {
            Assert.True(zeilen.Any(z => z.Contains("Installationsdatei geschrieben: " + datei, StringComparison.Ordinal)),
                $"Setup-Log {setupLog} enthält keine Zeile „Installationsdatei geschrieben: {datei}“.");
        }
    }

    // Inno meldet Ausnahmen im [Code] als "Runtime error (at …)" bzw. übersetzt, mit der Ausnahme (z. B. Access violation).
    private static bool IstLaufzeitfehler(string text) =>
        text.Contains("Runtime error", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Laufzeitfehler", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Access violation", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Zugriffsverletzung", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gelesen als Text statt als Guid: Ein ungültiger Wert soll als Formatfehler sichtbar werden, nicht als Ladefehler.</summary>
    private static string JsonDeviceId(string pfad)
    {
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(pfad));
        return json.RootElement.TryGetProperty("DeviceId", out var wert) ? wert.GetString() ?? string.Empty : string.Empty;
    }

    private static AutomationElement? FindeAssistent(UIA3Automation automation)
    {
        foreach (var fenster in automation.GetDesktop().FindAllChildren())
        {
            if (Gilt(() => fenster.Properties.ClassName.ValueOrDefault == AssistentKlasse
                           || (fenster.Properties.Name.ValueOrDefault ?? string.Empty).StartsWith(AssistentTitelAnfang, StringComparison.Ordinal)))
            {
                return fenster;
            }
        }

        return null;
    }

    /// <summary>
    /// Jedes sichtbare Fenster des Installers außer dem Assistenten (MessageBox #32770 oder eigenes VCL-Fenster), auch bevor
    /// der Assistent existiert (Meldungen aus InitializeSetup) und auch, wenn es in UIA direkt unter dem Assistenten hängt.
    /// Der Stub startet den eigentlichen Installer als Kopie „&lt;Name&gt;.tmp“; beide Prozesse zählen.
    /// </summary>
    private static AutomationElement? FindeFremdesFenster(UIA3Automation automation, Process installer, AutomationElement? assistent)
    {
        var pids = InstallerPids(installer);
        var kandidaten = new List<AutomationElement>();
        try
        {
            kandidaten.AddRange(automation.GetDesktop().FindAllChildren()
                .Where(f => Gilt(() => pids.Contains(f.Properties.ProcessId.ValueOrDefault))));
            if (assistent is not null)
            {
                kandidaten.AddRange(assistent.FindAllChildren());
            }
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return null;
        }

        return kandidaten.FirstOrDefault(f => Gilt(() => IstDialogfenster(f, assistent)));
    }

    // Delphi-Programme haben ein unsichtbares Anwendungsfenster (TApplication); es zählt nie als Dialog.
    private static readonly string[] KeineDialogKlassen = [AssistentKlasse, "TApplication", "TMainForm"];

    private static bool IstDialogfenster(AutomationElement fenster, AutomationElement? assistent)
    {
        if (fenster.Properties.ControlType.ValueOrDefault != ControlType.Window || Verdeckt(fenster))
        {
            return false;
        }

        if (assistent is not null && fenster.Equals(assistent))
        {
            return false;
        }

        var rahmen = fenster.BoundingRectangle;
        return rahmen.Width > 0 && rahmen.Height > 0
               && !KeineDialogKlassen.Contains(fenster.Properties.ClassName.ValueOrDefault ?? string.Empty, StringComparer.Ordinal);
    }

    private static HashSet<int> InstallerPids(Process installer)
    {
        var name = Path.GetFileNameWithoutExtension(E2EUmgebung.InstallerPfad);
        var pids = new HashSet<int> { installer.Id };
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                if (p.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase)
                    || p.ProcessName.Equals(name + ".tmp", StringComparison.OrdinalIgnoreCase))
                {
                    pids.Add(p.Id);
                }
            }
        }

        return pids;
    }

    private static string DialogText(AutomationElement dialog)
    {
        try
        {
            var texte = dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                .Select(t => t.Properties.Name.ValueOrDefault).Where(t => !string.IsNullOrWhiteSpace(t));
            return $"„{dialog.Properties.Name.ValueOrDefault}“: {string.Join(" | ", texte)}";
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return $"(Text nicht lesbar: {ex.Message})";
        }
    }

    private static void SchliesseDialog(AutomationElement dialog)
    {
        try
        {
            HaelpMiApp.BestaetigeDialog(dialog);
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            // Der Prozess wird danach ohnehin beendet; der Dialogtext ist schon gesichert.
            Console.WriteLine($"T27: Dialog ließ sich nicht schließen ({ex.Message}).");
        }
    }

    /// <summary>Über den Namen statt nur den Steuerelementtyp: je nach Inno-Version und Stil meldet UIA den Knopf nicht als Button.</summary>
    private static AutomationElement? Weiterknopf(AutomationElement assistent)
    {
        try
        {
            return assistent.FindAllDescendants()
                .Where(k => Gilt(() => Weiterknoepfe.Contains(Knopfname(k)) && k.IsEnabled && !Verdeckt(k)))
                .OrderBy(k => k.Properties.ControlType.ValueOrDefault == ControlType.Button ? 0 : 1)
                .FirstOrDefault();
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return null;
        }
    }

    // Meldungsfenster (#32770) der Installer unterstützen IsOffscreen nicht; ohne Angabe zählt ein Element als sichtbar.
    private static bool Verdeckt(AutomationElement element) => element.Properties.IsOffscreen.ValueOrDefault;

    private static string Knopfname(AutomationElement knopf) =>
        (knopf.Properties.Name.ValueOrDefault ?? string.Empty).Replace("&", string.Empty, StringComparison.Ordinal).Trim()
            .Replace('\u00A0', ' ').TrimEnd('>', '›', ' ');

    /// <summary>Invoke, wo UIA es anbietet; sonst ein echter Mausklick wie beim Kunden.</summary>
    private static void Druecke(AutomationElement knopf)
    {
        if (knopf.Patterns.Invoke.PatternOrDefault is { } invoke)
        {
            invoke.Invoke();
        }
        else
        {
            knopf.Click();
        }
    }

    private static bool Sichtbar(AutomationElement wurzel, string name) =>
        wurzel.FindAllDescendants(cf => cf.ByName(name)).Any(e => !Verdeckt(e));

    // Ein Fenster kann zwischen Suchen und Abfragen verschwinden; das zählt als "nicht da".
    private static bool Gilt(Func<bool> bedingung)
    {
        try
        {
            return bedingung();
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return false;
        }
    }

    // FlaUI meldet ein verschwundenes oder gesperrtes Element mit eigenen Ausnahmen statt COMException.
    private static bool IstUiaFehler(Exception ex) =>
        ex is COMException or InvalidOperationException or ElementNotAvailableException or ElementNotEnabledException
            or PropertyNotSupportedException;
}
