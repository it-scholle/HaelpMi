using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;
using FlaUI.UIA3;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>Knopf, mit dem eine erwartete Meldung des Installers beantwortet wird.</summary>
internal enum Antwort
{
    Ja,
    Nein,
    OK,
}

/// <summary>Erwartete Meldung des Installers oder Deinstallers: Textausschnitt und Antwort.</summary>
internal sealed record Dialogregel(string Enthaelt, Antwort Antwort);

internal sealed class AssistentOptionen
{
    /// <summary>Raum für die Raum-Seite; null heißt, die Seite darf nicht erscheinen (Update, Reparatur).</summary>
    public string? Raum { get; init; }

    public string? Raumnummer { get; init; }

    /// <summary>Klickt auf der Raum-Seite zuerst mit leeren Feldern und nur mit Raum weiter und erwartet die Pflichtfeld-Meldungen.</summary>
    public bool PflichtfelderPruefen { get; init; }

    /// <summary>Beschriftung des Hakens auf der Fertig-Seite, der angehakt sein muss; null = keine Prüfung.</summary>
    public string? FertigHaken { get; init; }

    /// <summary>Meldungen, die erscheinen dürfen; jede andere Meldung macht den Test rot.</summary>
    public IReadOnlyList<Dialogregel> Dialoge { get; init; } = [];

    /// <summary>Fehlerbild-Marke für Laufzeitfehler im Installer-Skript, z. B. „[T1A]“.</summary>
    public string? MarkeLaufzeitfehler { get; init; }

    /// <summary>Setup-Log, nur für Meldungen.</summary>
    public required string Log { get; init; }
}

internal sealed class AssistentErgebnis
{
    public bool RaumSeiteGesehen { get; set; }

    public bool PasswortEingegeben { get; set; }

    /// <summary>Vorgeschlagenes Konto auf der Kontoseite des Admin-Installers; null, wenn sie nicht kam.</summary>
    public string? VorgeschlagenesKonto { get; set; }

    public bool FertigHakenGesehen { get; set; }

    /// <summary>Texte der beantworteten Meldungen in ihrer Reihenfolge.</summary>
    public List<string> Dialoge { get; set; } = [];

    /// <summary>Exit-Code des vom Test gestarteten Prozesses (bei einer Verknüpfung der ersten Phase); null, wenn er nicht bekannt ist.</summary>
    public int? ExitCode { get; set; }

    /// <summary>Gefundene Fenster, Seiten und Klicks; steht bei einem Fehlschlag in der Meldung.</summary>
    public List<string> Protokoll { get; set; } = [];
}

/// <summary>
/// Bedient Assistent und Meldungen der Inno-Setup-Installer und des Deinstallers über UI Automation, wie ein Kunde:
/// Raum-Seite ausfüllen, „Weiter“, „Installieren“ bzw. „Fertigstellen“ klicken und erwartete Meldungen beantworten. Die
/// Seitenfolge ist nicht festgeschrieben. Jede nicht erwartete Meldung beendet den Test mit ihrem Text.
/// </summary>
internal static class InstallerAssistent
{
    private static readonly TimeSpan Gesamtzeit = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SeitenTimeout = TimeSpan.FromSeconds(60);

    // Ohne laufenden Prozess so lange weiter beobachten: der Deinstaller startet sich als Kopie im Temp-Ordner neu.
    private static readonly TimeSpan Nachlauf = TimeSpan.FromSeconds(5);

    // Beschriftungen aus compiler:Languages\German.isl ohne '&'; sie bestimmen, welcher Knopf weiterführt.
    // Verglichen wird ohne „>“ und Leerzeichen am Ende, die Inno-Versionen schreiben „Weiter >“ unterschiedlich.
    private static readonly string[] Weiterknoepfe = ["Weiter", "Installieren", "Fertigstellen"];

    // Bis zum ersten Fenster: der Stub entpackt das ganze Setup (~60 MB) nach %TEMP%, auf den VMs dauerte das bis 26 s.
    private static readonly TimeSpan ErstesFensterTimeout = TimeSpan.FromMinutes(3);

    // Fenstertitel aus German.isl (SetupWindowTitle "Setup - %1"); die Klasse ist der VCL-Name des Assistenten.
    private const string AssistentKlasse = "TWizardForm";
    private const string AssistentTitelAnfang = "Setup - ";

    // Delphi-Programme haben ein unsichtbares Anwendungsfenster (TApplication); der Fortschritt des Deinstallers ist
    // kein Dialog. Beide zählen nie als Meldung.
    private static readonly string[] KeineDialogKlassen = [AssistentKlasse, "TApplication", "TMainForm", "TUninstallProgressForm"];

    /// <summary>Startet einen Installer wie per Doppelklick (Shell); <paramref name="argumente"/> nur für das Setup-Log.</summary>
    public static Task<AssistentErgebnis> StarteUndFuehreDurchAsync(string exe, string argumente, AssistentOptionen optionen) =>
        MitAblaufAsync(optionen, ergebnis => FuehreDurchAsync(
            Process.Start(new ProcessStartInfo(exe, argumente) { UseShellExecute = true })
                ?? throw new InvalidOperationException($"{exe} ließ sich nicht starten."),
            Path.GetFileNameWithoutExtension(exe), optionen, ergebnis));

    /// <summary>Startet eine Startmenü-Verknüpfung (z. B. „HälpMi entfernen“) und bedient, was der Installer bzw. Deinstaller zeigt.</summary>
    public static Task<AssistentErgebnis> StarteVerknuepfungUndFuehreDurchAsync(string lnk, string zielProgramm, AssistentOptionen optionen)
    {
        Assert.True(File.Exists(lnk), $"Startmenü-Verknüpfung fehlt: {lnk}");
        return MitAblaufAsync(optionen, ergebnis => FuehreDurchAsync(
            Process.Start(new ProcessStartInfo(lnk) { UseShellExecute = true }), zielProgramm, optionen, ergebnis));
    }

    /// <summary>Bedient einen Installer bzw. Deinstaller, den die App selbst gestartet hat (z. B. „Jetzt deinstallieren“).</summary>
    public static Task<AssistentErgebnis> BedieneGestartetenAsync(string programm, AssistentOptionen optionen) =>
        MitAblaufAsync(optionen, async ergebnis =>
        {
            var bis = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (Pids(null, programm).Count == 0)
            {
                Assert.True(DateTime.UtcNow < bis, $"{programm} startete nicht binnen 30 s.");
                await Task.Delay(TimeSpan.FromMilliseconds(300));
            }

            return await FuehreDurchAsync(null, programm, optionen, ergebnis);
        });

    /// <summary>Hängt bei einem Fehlschlag die letzten Schritte (Fenster, Seiten, Klicks) an die Meldung.</summary>
    private static async Task<AssistentErgebnis> MitAblaufAsync(AssistentOptionen optionen, Func<AssistentErgebnis, Task<AssistentErgebnis>> bedienen)
    {
        var ergebnis = new AssistentErgebnis();
        try
        {
            return await bedienen(ergebnis);
        }
        catch (Xunit.Sdk.XunitException ex)
        {
            throw new Xunit.Sdk.XunitException($"{ex.Message}\nAblauf:\n{string.Join("\n", ergebnis.Protokoll.TakeLast(25))}");
        }
    }

    private static bool IstErhoeht()
    {
        using var identitaet = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identitaet).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static async Task<AssistentErgebnis> FuehreDurchAsync(Process? gestartet, string programm, AssistentOptionen optionen, AssistentErgebnis ergebnis)
    {
        ergebnis.Protokoll.Add($"{Zeit()} Start {programm}{(gestartet is null ? string.Empty : $" (PID {gestartet.Id})")}, erhöht: {IstErhoeht()}");
        using var automation = new UIA3Automation();
        try
        {
            await BedieneAsync(automation, gestartet, programm, optionen, ergebnis);
        }
        finally
        {
            BeendeReste(gestartet, programm);
        }

        if (gestartet is not null)
        {
            using (gestartet)
            {
                gestartet.WaitForExit(TimeSpan.FromSeconds(10));
                ergebnis.ExitCode = gestartet.HasExited ? gestartet.ExitCode : null;
            }
        }

        return ergebnis;
    }

    private static async Task BedieneAsync(UIA3Automation automation, Process? gestartet, string programm, AssistentOptionen optionen, AssistentErgebnis ergebnis)
    {
        var frist = DateTime.UtcNow + Gesamtzeit;
        var letzterFortschritt = DateTime.UtcNow;
        var ohneProzessSeit = (DateTime?)null;
        var letzteGeklickteSeite = string.Empty;
        var klicksAufSeite = 0;
        var letzteProtokollSeite = string.Empty;
        var letzteFensterliste = DateTime.MinValue;
        var assistentGesehen = false;
        while (true)
        {
            Assert.True(DateTime.UtcNow < frist, $"Installer lief länger als {Gesamtzeit}, Log: {optionen.Log}");

            var pids = Pids(gestartet, programm);
            if (pids.Count == 0)
            {
                ohneProzessSeit ??= DateTime.UtcNow;
                if (DateTime.UtcNow - ohneProzessSeit > Nachlauf)
                {
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(500));
                continue;
            }

            ohneProzessSeit = null;
            var assistent = FindeAssistent(automation, pids);
            if (assistent is null && DateTime.UtcNow - letzteFensterliste > TimeSpan.FromSeconds(15))
            {
                letzteFensterliste = DateTime.UtcNow;
                ergebnis.Protokoll.Add($"{Zeit()} Kein Assistent; PIDs {string.Join(",", pids)}; Fenster: {Fensterliste(automation, pids)}");
            }

            if (FindeDialog(automation, pids, assistent) is { } dialog)
            {
                BeantworteDialog(dialog, optionen, ergebnis);
                letzterFortschritt = DateTime.UtcNow;
                await Task.Delay(TimeSpan.FromMilliseconds(500));
                continue;
            }

            if (assistent is not null && Gilt(() => Sichtbar(assistent, "Raumbezeichnung:")) && !ergebnis.RaumSeiteGesehen)
            {
                Assert.True(optionen.Raum is not null,
                    $"Der Installer zeigt die Raum-Seite, obwohl settings.json vorliegt (Update/Reparatur muss sie überspringen), Log: {optionen.Log}");
                ergebnis.RaumSeiteGesehen = true;
                await FuelleRaumSeiteAsync(automation, pids, assistent, optionen, ergebnis);
            }

            if (assistent is not null && !ergebnis.PasswortEingegeben && Passwortfeld(assistent) is { } passwortfeld)
            {
                passwortfeld.Text = E2EUmgebung.InstallerPasswort
                    ?? throw new InvalidOperationException("Der Installer verlangt ein Passwort, passwort.txt fehlt neben der Installer-exe.");
                ergebnis.PasswortEingegeben = true;
            }

            if (assistent is not null && ergebnis.VorgeschlagenesKonto is null && Gilt(() => Sichtbar(assistent, "Windows-Konto (Domäne\\Name):")))
            {
                ergebnis.VorgeschlagenesKonto = SichtbareFelder(assistent).Single().AsTextBox().Text;
            }

            assistentGesehen |= assistent is not null;
            var knopf = assistent is null ? null : Weiterknopf(assistent);
            if (assistent is not null && knopf is null && Seitenkennung(assistent) is var ohneKnopf && ohneKnopf != letzteProtokollSeite)
            {
                letzteProtokollSeite = ohneKnopf;
                ergebnis.Protokoll.Add($"{Zeit()} Seite ohne Weiter-Knopf: {Kurz(ohneKnopf)}");
                ergebnis.Protokoll.Add($"{Zeit()} Elemente: {Elementliste(assistent)}");
            }

            if (assistent is not null && knopf is not null)
            {
                var seite = Seitenkennung(assistent);
                if (seite != letzteProtokollSeite)
                {
                    letzteProtokollSeite = seite;
                    ergebnis.Protokoll.Add($"{Zeit()} Seite: {Kurz(seite)}");
                }

                ergebnis.Protokoll.Add($"{Zeit()} Klick „{Beschriftung(knopf)}“ ({knopf.Properties.ControlType.ValueOrDefault})");
                Assert.True(seite != letzteGeklickteSeite || klicksAufSeite < 2,
                    $"Der Assistent bleibt nach zwei Klicks ohne Meldung auf derselben Seite: {seite} (Log: {optionen.Log})");
                if (optionen.FertigHaken is { } haken && Knopfname(knopf) == "Fertigstellen")
                {
                    PruefeFertigHaken(assistent, haken, optionen);
                    ergebnis.FertigHakenGesehen = true;
                }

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
                await WarteAufSeitenwechselAsync(automation, gestartet, programm, assistent, seite);
                continue;
            }

            // Während des Kopierens gibt es keinen Weiter-Knopf; ohne jedes Fenster hängt der Installer.
            // Unter Last fehlt das Fenster zeitweise in UI Automation, während der Installer weiterkopiert; ein Setup-Log, das noch wächst, gilt als Fortschritt.
            if (!string.IsNullOrEmpty(optionen.Log) && File.Exists(optionen.Log) && DateTime.UtcNow - File.GetLastWriteTimeUtc(optionen.Log) < SeitenTimeout)
            {
                letzterFortschritt = DateTime.UtcNow;
            }

            var fensterTimeout = assistentGesehen ? SeitenTimeout : ErstesFensterTimeout;
            if (assistent is null && DateTime.UtcNow - letzterFortschritt > fensterTimeout
                && !automation.GetDesktop().FindAllChildren().Any(f => Gilt(() => pids.Contains(f.Properties.ProcessId.ValueOrDefault) && !Verdeckt(f))))
            {
                Assert.Fail($"Kein Fenster des Installers seit {fensterTimeout}, Prozesse laufen noch (Log: {optionen.Log})");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }
    }

    /// <summary>Raum-Seite: optional erst die Pflichtfeld-Meldungen auslösen, dann beide Felder füllen.</summary>
    private static async Task FuelleRaumSeiteAsync(UIA3Automation automation, HashSet<int> pids, AutomationElement assistent, AssistentOptionen optionen, AssistentErgebnis ergebnis)
    {
        var felder = Raumfelder(assistent);
        if (optionen.PflichtfelderPruefen)
        {
            felder[0].Text = string.Empty;
            felder[1].Text = string.Empty;
            await KlickeWeiterUndErwarteMeldungAsync(automation, pids, assistent, "Bitte eine Raumbezeichnung eingeben", optionen, ergebnis);
            felder[0].Text = optionen.Raum!;
            await KlickeWeiterUndErwarteMeldungAsync(automation, pids, assistent, "Bitte eine Raumnummer eingeben", optionen, ergebnis);
        }

        felder[0].Text = optionen.Raum!;
        felder[1].Text = optionen.Raumnummer ?? string.Empty;
    }

    private static List<AutomationElement> SichtbareFelder(AutomationElement assistent) =>
        assistent.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit)).Where(e => Gilt(() => !Verdeckt(e))).ToList();

    private static TextBox? Passwortfeld(AutomationElement assistent)
    {
        try
        {
            return SichtbareFelder(assistent).FirstOrDefault(f => f.Properties.IsPassword.ValueOrDefault)?.AsTextBox();
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return null; // Seite wechselt gerade, die nächste Runde sieht den neuen Stand.
        }
    }

    private static List<TextBox> Raumfelder(AutomationElement assistent)
    {
        // Nach Lage statt nach UIA-Baumreihenfolge: Raumbezeichnung steht über der Raumnummer (InitializeWizard).
        var felder = assistent.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit))
            .Where(e => Gilt(() => !Verdeckt(e))).OrderBy(e => e.BoundingRectangle.Top).ToList();
        Assert.True(felder.Count == 2, $"Raum-Seite: {felder.Count} sichtbare Eingabefelder statt 2.");
        return felder.Select(f => f.AsTextBox()).ToList();
    }

    private static async Task KlickeWeiterUndErwarteMeldungAsync(UIA3Automation automation, HashSet<int> pids, AutomationElement assistent, string erwartet, AssistentOptionen optionen, AssistentErgebnis ergebnis)
    {
        var knopf = Weiterknopf(assistent) ?? throw new InvalidOperationException($"Raum-Seite ohne Knopf „Weiter >“; Elemente: {Elementliste(assistent)}");
        Druecke(knopf);
        var bis = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        while (DateTime.UtcNow < bis)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            if (FindeDialog(automation, pids, assistent) is not { } dialog)
            {
                continue;
            }

            var text = DialogText(dialog);
            Assert.True(text.Contains(erwartet, StringComparison.Ordinal),
                $"Raum-Seite mit fehlendem Pflichtfeld: erwartet Meldung „{erwartet}“, erschienen ist {text} (Log: {optionen.Log})");
            Klicke(dialog, Antwort.OK);
            ergebnis.Dialoge.Add(text);
            await WarteBisAsync(() => FindeDialog(automation, pids, assistent) is null, TimeSpan.FromSeconds(10), $"Meldung „{erwartet}“ schließt nicht.");
            Assert.True(Gilt(() => Sichtbar(assistent, "Raumbezeichnung:")),
                $"Nach der Meldung „{erwartet}“ steht der Assistent nicht mehr auf der Raum-Seite (Pflichtfeld nicht durchgesetzt).");
            return;
        }

        Assert.Fail($"Raum-Seite mit fehlendem Pflichtfeld: keine Meldung „{erwartet}“, der Assistent ging weiter oder blieb stumm (Log: {optionen.Log})");
    }

    private static void PruefeFertigHaken(AutomationElement assistent, string haken, AssistentOptionen optionen)
    {
        // Über den Namen wie beim Weiter-Knopf; angehakt heißt Toggle-Zustand „On“.
        var treffer = assistent.FindAllDescendants()
            .FirstOrDefault(k => Gilt(() => !Verdeckt(k) && Beschriftung(k).Contains(haken, StringComparison.Ordinal)));
        Assert.True(treffer is not null, $"Fertig-Seite ohne Haken „{haken}“; Elemente: {Elementliste(assistent)} (Log: {optionen.Log})");
        var zustand = treffer!.Patterns.Toggle.PatternOrDefault?.ToggleState.ValueOrDefault;
        Assert.True(zustand == ToggleState.On, $"Haken „{haken}“ ist auf der Fertig-Seite nicht vorausgewählt (Zustand {zustand?.ToString() ?? "ohne Toggle"}).");
    }

    private static void BeantworteDialog(AutomationElement dialog, AssistentOptionen optionen, AssistentErgebnis ergebnis)
    {
        var text = DialogText(dialog);
        if (IstLaufzeitfehler(text))
        {
            Schliesse(dialog);
            Assert.Fail($"{optionen.MarkeLaufzeitfehler} Laufzeitfehler im Installer: {text} (Log: {optionen.Log})".TrimStart());
        }

        var regel = optionen.Dialoge.FirstOrDefault(r => text.Contains(r.Enthaelt, StringComparison.OrdinalIgnoreCase));
        if (regel is null)
        {
            Schliesse(dialog);
            Assert.Fail($"Unerwartete Meldung des Installers: {text} (Log: {optionen.Log})");
        }

        ergebnis.Protokoll.Add($"{Zeit()} Meldung {Kurz(text)} → {regel!.Antwort}");
        Klicke(dialog, regel.Antwort);
        ergebnis.Dialoge.Add(text);
    }

    private static void Klicke(AutomationElement dialog, Antwort antwort)
    {
        var (name, id) = antwort switch
        {
            Antwort.Ja => ("Ja", "6"),
            Antwort.Nein => ("Nein", "7"),
            _ => ("OK", "1"),
        };
        var knoepfe = dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Button));
        var knopf = knoepfe.FirstOrDefault(k => Beschriftung(k) == name)
            ?? knoepfe.FirstOrDefault(k => k.Properties.AutomationId.ValueOrDefault == id)
            ?? throw new InvalidOperationException(
                $"Knopf „{name}“ in der Meldung nicht gefunden; vorhanden: {string.Join(", ", knoepfe.Select(Beschriftung))}");
        knopf.AsButton().Invoke();
    }

    private static void Schliesse(AutomationElement dialog)
    {
        try
        {
            var knoepfe = dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Button));
            var knopf = knoepfe.FirstOrDefault(k => Beschriftung(k) is "OK" or "Nein" or "Abbrechen");
            knopf?.AsButton().Invoke();
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            // Der Prozess wird danach ohnehin beendet; der Text ist schon gesichert.
            Console.WriteLine($"Meldung ließ sich nicht schließen ({ex.Message}).");
        }
    }

    /// <summary>Hängt der Installer (z. B. hinter einer Meldung, an der der Test scheiterte), darf er die VM nicht blockieren.</summary>
    private static void BeendeReste(Process? gestartet, string programm)
    {
        foreach (var pid in Pids(gestartet, programm))
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                p.Kill(entireProcessTree: true);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException)
            {
                // Schon beendet; darf die eigentliche Fehlermeldung nicht ersetzen.
                Console.WriteLine($"Installer-Prozess {pid} ließ sich nicht beenden ({ex.Message}).");
            }
        }
    }

    /// <summary>
    /// Prozesse des Installers bzw. Deinstallers: Der Stub startet sich als „&lt;Name&gt;.tmp“, der Deinstaller unins000.exe
    /// seine zweite Phase als „_unins.tmp“ (ältere Inno-Versionen „_iu…tmp“) im Temp-Ordner. Alle zählen, auch bevor ein
    /// Fenster da ist.
    /// </summary>
    private static HashSet<int> Pids(Process? gestartet, string programm)
    {
        var pids = new HashSet<int>();
        if (gestartet is not null && Gilt(() => !gestartet.HasExited))
        {
            pids.Add(gestartet.Id);
        }

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                var name = p.ProcessName;
                if (name.Equals(programm, StringComparison.OrdinalIgnoreCase)
                    || name.Equals(programm + ".tmp", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("unins0", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("_unins.tmp", StringComparison.OrdinalIgnoreCase)
                    || (name.StartsWith("_iu", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)))
                {
                    pids.Add(p.Id);
                }
            }
        }

        return pids;
    }

    /// <summary>
    /// Invoke wirkt bei Win32-Knöpfen asynchron. Ohne Warten sähe die nächste Runde auf einer langsamen VM noch die alte
    /// Seite und klickte ein zweites Mal. Eine Meldung oder das Prozessende beendet das Warten.
    /// </summary>
    private static async Task WarteAufSeitenwechselAsync(UIA3Automation automation, Process? gestartet, string programm, AutomationElement assistent, string vorher)
    {
        var bis = DateTime.UtcNow + SeitenTimeout;
        while (DateTime.UtcNow < bis)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            var pids = Pids(gestartet, programm);
            if (pids.Count == 0 || FindeDialog(automation, pids, assistent) is not null || Seitenkennung(assistent) != vorher)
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

    // Inno meldet Ausnahmen im [Code] als "Runtime error (at …)" bzw. übersetzt, mit der Ausnahme (z. B. Access violation).
    public static bool IstLaufzeitfehler(string text) =>
        text.Contains("Runtime error", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Laufzeitfehler", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Access violation", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Zugriffsverletzung", StringComparison.OrdinalIgnoreCase);

    private static AutomationElement? FindeAssistent(UIA3Automation automation, HashSet<int> pids)
    {
        // Unter Last antwortet UI Automation zeitweise mit „Operation timed out“; das gilt als „noch nicht da“, der nächste Durchlauf fragt erneut.
        try
        {
            foreach (var fenster in automation.GetDesktop().FindAllChildren())
            {
                if (Gilt(() => fenster.Properties.ClassName.ValueOrDefault == AssistentKlasse
                               || (pids.Contains(fenster.Properties.ProcessId.ValueOrDefault)
                                   && (fenster.Properties.Name.ValueOrDefault ?? string.Empty).StartsWith(AssistentTitelAnfang, StringComparison.Ordinal))))
                {
                    return fenster;
                }
            }
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return null;
        }

        return null;
    }

    /// <summary>
    /// Jedes sichtbare Fenster der Installer-Prozesse außer dem Assistenten und dem Fortschritt des Deinstallers
    /// (MessageBox #32770 oder eigenes VCL-Fenster), auch bevor der Assistent existiert und auch, wenn es in UIA unter dem
    /// Assistenten hängt.
    /// </summary>
    private static AutomationElement? FindeDialog(UIA3Automation automation, HashSet<int> pids, AutomationElement? assistent)
    {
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

    public static string DialogText(AutomationElement dialog)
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

    private static string Zeit() => DateTime.Now.ToString("HH:mm:ss.fff");

    private static string Kurz(string text) => text.Length <= 200 ? text : text[..200] + "…";

    /// <summary>Sichtbare und unsichtbare Fenster der Installer-Prozesse, für das Protokoll.</summary>
    private static string Fensterliste(UIA3Automation automation, HashSet<int> pids)
    {
        try
        {
            var fenster = automation.GetDesktop().FindAllChildren()
                .Where(f => Gilt(() => pids.Contains(f.Properties.ProcessId.ValueOrDefault)))
                .Select(f => $"{f.Properties.ClassName.ValueOrDefault}/„{f.Properties.Name.ValueOrDefault}“/{(Gilt(() => Verdeckt(f)) ? "verdeckt" : "sichtbar")}")
                .ToList();
            return fenster.Count == 0 ? "keine" : string.Join("; ", fenster);
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return $"nicht lesbar ({ex.Message})";
        }
    }

    private static string Knopfname(AutomationElement knopf) =>
        Beschriftung(knopf).Replace('\u00A0', ' ').TrimEnd('>', '›', ' ');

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

    /// <summary>Bedienelemente des Assistenten für das Protokoll, wenn kein Weiter-Knopf erkannt wurde.</summary>
    private static string Elementliste(AutomationElement assistent)
    {
        try
        {
            var elemente = assistent.FindAllDescendants()
                .Where(e => Gilt(() => !Verdeckt(e)) && e.Properties.ControlType.ValueOrDefault is not ControlType.Text)
                .Take(40)
                .Select(e => $"{e.Properties.ControlType.ValueOrDefault}/{e.Properties.ClassName.ValueOrDefault}/„{e.Properties.Name.ValueOrDefault}“"
                             + $"{(Gilt(() => e.IsEnabled) ? string.Empty : "/gesperrt")}");
            return string.Join("; ", elemente);
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return $"nicht lesbar ({ex.Message})";
        }
    }

    private static string Beschriftung(AutomationElement knopf) =>
        (knopf.Properties.Name.ValueOrDefault ?? string.Empty).Replace("&", string.Empty, StringComparison.Ordinal).Trim();

    private static bool Sichtbar(AutomationElement wurzel, string name) =>
        wurzel.FindAllDescendants(cf => cf.ByName(name)).Any(e => !Verdeckt(e));

    private static async Task WarteBisAsync(Func<bool> bedingung, TimeSpan timeout, string meldung)
    {
        var bis = DateTime.UtcNow + timeout;
        while (!Gilt(bedingung))
        {
            Assert.True(DateTime.UtcNow < bis, meldung);
            await Task.Delay(TimeSpan.FromMilliseconds(300));
        }
    }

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
