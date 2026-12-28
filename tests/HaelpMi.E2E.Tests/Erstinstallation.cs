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

        Ausweise.PruefeEntfernt(deinstallLog);

        // %ProgramData%\HaelpMi bleibt bis zur Installation leer wie bei einem neuen Gerät; der Installer legt den Ordner mit
        // seinen Rechten an ([Dirs]). lizenz.json kommt erst danach, vor dem rechtelosen Neustart des Agents.
        var raum = E2EUmgebung.Raum + " T27";
        var raumnummer = E2EUmgebung.Raumnummer;
        var setupLog = Path.Combine(Artefakte.Ordner, $"installer-{geraet}-t27.log");
        var ergebnis = await InstallerAssistent.StarteUndFuehreDurchAsync(E2EUmgebung.InstallerPfad, $"/LOG=\"{setupLog}\"",
            new AssistentOptionen { Raum = raum, Raumnummer = raumnummer, MarkeLaufzeitfehler = MarkeLaufzeitfehler, Log = setupLog });

        Assert.True(ergebnis.RaumSeiteGesehen, $"Die Raum-Seite wurde nicht angezeigt, obwohl keine settings.json vorlag (Log: {setupLog}).");
        Assert.True(ergebnis.ExitCode == 0, $"Installer endete mit Exit-Code {ergebnis.ExitCode}, Log: {setupLog}");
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

    /// <param name="settingsNeu">false bei Update/Reparatur: settings.json lag vor und bleibt unverändert.</param>
    internal static void PruefeSetupLog(string setupLog, string marke = MarkeLaufzeitfehler, bool settingsNeu = true)
    {
        Assert.True(File.Exists(setupLog), $"{setupLog} fehlt.");
        var zeilen = File.ReadAllLines(setupLog);
        var fehler = zeilen.Where(InstallerAssistent.IstLaufzeitfehler).ToList();
        Assert.True(fehler.Count == 0, $"{marke} Setup-Log {setupLog} enthält Laufzeitfehler:\n{string.Join("\n", fehler)}");
        var erwartet = new List<string> { "Installationsdatei geschrieben: deployment.json" };
        erwartet.Add(settingsNeu ? "Installationsdatei geschrieben: settings.json" : "Installationsdatei vorhanden, unverändert: settings.json");
        foreach (var zeile in erwartet)
        {
            Assert.True(zeilen.Any(z => z.Contains(zeile, StringComparison.Ordinal)),
                $"Setup-Log {setupLog} enthält keine Zeile „{zeile}“.");
        }
    }

    /// <summary>Gelesen als Text statt als Guid: Ein ungültiger Wert soll als Formatfehler sichtbar werden, nicht als Ladefehler.</summary>
    internal static string JsonDeviceId(string pfad)
    {
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(pfad));
        return json.RootElement.TryGetProperty("DeviceId", out var wert) ? wert.GetString() ?? string.Empty : string.Empty;
    }
}
