using FlaUI.Core.Capturing;

namespace HaelpMi.E2E.Tests;

/// <summary>Sammelt bei einem Fehlschlag Screenshot und HälpMi-Logs nach &lt;Wurzel&gt;\out, von wo der Workflow sie hochlädt.</summary>
internal static class Artefakte
{
    public static string Ordner => Path.Combine(E2EUmgebung.Wurzel, "out");

    // xUnit 2 hat keinen Fehlschlag-Hook, deshalb umschließt jeder Test seinen Rumpf hiermit.
    /// <param name="abbruch">Präfix der Rendezvous-Marken des Tests (z. B. "t6"); bei einem Fehlschlag erfährt die Gegenseite davon, siehe <see cref="Rendezvous.Abbrechen"/>.</param>
    public static async Task SichereAsync(string testName, Func<Task> rumpf, string? abbruch = null)
    {
        try
        {
            await rumpf();
        }
        catch
        {
            if (abbruch is not null)
            {
                Rendezvous.Abbrechen(abbruch);
            }

            Sammle(testName);
            throw;
        }
    }

    public static string Sammle(string testName)
    {
        var ziel = Path.Combine(Ordner, $"{DateTime.Now:yyyyMMdd-HHmmss}-{testName}");
        Directory.CreateDirectory(ziel);

        Versuche(ziel, () => Capture.Screen().ToFile(Path.Combine(ziel, "bildschirm.png")));

        foreach (var ordner in E2EUmgebung.LogOrdner())
        {
            Versuche(ziel, () => KopiereDateien(ordner, "*.log", ziel));
        }

        Versuche(ziel, () => KopiereDateien(E2EUmgebung.DatenOrdner, "*.json", Path.Combine(ziel, "daten")));
        Versuche(ziel, () => File.WriteAllText(Path.Combine(ziel, "netzwerk.txt"), Prozess.PowerShell(NetzwerkDiagnose)));
        Versuche(ziel, () => KopiereDateien(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "HaelpMi-uninstall-diagnostics.log", ziel));

        return ziel;
    }

    /// <summary>
    /// Diagnose im Moment eines Befunds, noch bevor der Test aufräumt oder die Lizenz zurückwechselt: zuerst Screenshot,
    /// dann die Fensterliste des Agents und das Ende der Betriebs-Logs, danach Logs und Daten wie bei <see cref="Sammle"/>.
    /// </summary>
    public static string SammleSofort(string testName, HaelpMiApp app)
    {
        var ziel = Path.Combine(Ordner, $"{DateTime.Now:yyyyMMdd-HHmmss}-{testName}-sofort");
        Directory.CreateDirectory(ziel);

        Versuche(ziel, () => Capture.Screen().ToFile(Path.Combine(ziel, "bildschirm.png")));
        Versuche(ziel, () => File.WriteAllText(Path.Combine(ziel, "fenster.txt"), app.FensterListe(HaelpMiApp.AgentProzess)));
        Versuche(ziel, () => File.WriteAllText(Path.Combine(ziel, "log-ende.txt"), LogEnde(LogEndeZeilen)));

        foreach (var ordner in E2EUmgebung.LogOrdner())
        {
            Versuche(ziel, () => KopiereDateien(ordner, "*.log", ziel));
        }

        Versuche(ziel, () => KopiereDateien(E2EUmgebung.DatenOrdner, "*.json", Path.Combine(ziel, "daten")));
        return ziel;
    }

    private const int LogEndeZeilen = 200;

    private static string LogEnde(int zeilen)
    {
        var text = new System.Text.StringBuilder();
        foreach (var ordner in E2EUmgebung.LogOrdner().Where(Directory.Exists))
        {
            foreach (var datei in Directory.GetFiles(ordner, "*.log"))
            {
                try
                {
                    AnhaengenLogEnde(text, datei, zeilen);
                }
                catch (IOException ex)
                {
                    text.AppendLine($"=== {datei}: nicht lesbar ({ex.Message}) ===");
                }
            }
        }

        return text.ToString();
    }

    private static void AnhaengenLogEnde(System.Text.StringBuilder text, string datei, int zeilen)
    {
        // Der Agent schreibt weiter; nur lesend und mit geteiltem Zugriff öffnen.
        using var stream = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var leser = new StreamReader(stream);
        var ende = new Queue<string>();
        while (leser.ReadLine() is { } zeile)
        {
            ende.Enqueue(zeile);
            if (ende.Count > zeilen)
            {
                ende.Dequeue();
            }
        }

        text.AppendLine($"=== {datei} (letzte {ende.Count} Zeilen) ===");
        foreach (var zeile in ende)
        {
            text.AppendLine(zeile);
        }
    }

    // Die Installer legen Programmregeln an ("HälpMi Agent", beim Admin zusätzlich "HälpMi Konfiguration"),
    // ältere Stände Portregeln nur für 51500/51501; für Vergleichsläufe werden beide Arten aufgelistet.
    private const string NetzwerkDiagnose = """
        '--- Firewall-Profile ---'
        Get-NetFirewallProfile | Format-Table Name, Enabled, DefaultInboundAction -AutoSize | Out-String -Width 200
        '--- Regeln HälpMi* ---'
        Get-NetFirewallRule -DisplayName 'HälpMi*' -ErrorAction SilentlyContinue | ForEach-Object {
            $f = $_ | Get-NetFirewallPortFilter
            '{0} | {1} | {2} | {3} | {4}/{5}' -f $_.DisplayName, $_.Enabled, $_.Direction, $_.Action, $f.Protocol, $f.LocalPort
        }
        '--- Programmregeln HaelpMi* (z. B. nach einer Windows-Firewall-Abfrage) ---'
        Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue | Where-Object Program -like '*HaelpMi*' | ForEach-Object {
            $r = $_ | Get-NetFirewallRule
            '{0} | {1} | {2} | {3} | {4}' -f $r.DisplayName, $r.Enabled, $r.Direction, $r.Action, $_.Program
        }
        '--- Ports 51500-51506 ---'
        netstat -ano | Select-String ':5150[0-6]\s'
        """;

    private static void KopiereDateien(string quelle, string muster, string ziel)
    {
        if (!Directory.Exists(quelle))
        {
            return;
        }

        foreach (var datei in Directory.GetFiles(quelle, muster))
        {
            Directory.CreateDirectory(ziel);
            File.Copy(datei, Path.Combine(ziel, Path.GetFileName(datei)), overwrite: true);
        }
    }

    // Das Einsammeln darf den eigentlichen Testfehler nie überdecken.
    private static void Versuche(string ziel, Action aktion)
    {
        try
        {
            aktion();
        }
        catch (Exception ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(ziel, "sammelfehler.txt"), ex + Environment.NewLine);
            }
            catch (IOException)
            {
            }
        }
    }
}
