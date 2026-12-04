using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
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

    public bool FertigHakenGesehen { get; set; }

    /// <summary>Texte der beantworteten Meldungen in ihrer Reihenfolge.</summary>
    public List<string> Dialoge { get; set; } = [];

    /// <summary>Exit-Code des vom Test gestarteten Prozesses (bei einer Verknüpfung der ersten Phase); null, wenn er nicht bekannt ist.</summary>
    public int? ExitCode { get; set; }

    /// <summary>Gefundene Fenster, Seiten und Klicks; steht bei einem Fehlschlag in der Meldung.</summary>
    public List<string> Protokoll { get; set; } = [];

    /// <summary>Fehlermeldung aus dem erhöhten Hilfsprozess; null, wenn die Bedienung durchlief.</summary>
    public string? Fehler { get; set; }
}

internal enum AuftragArt
{
    Installer,
    Verknuepfung,
    Gestartet,
}

/// <summary>Was der erhöhte Hilfsprozess bedienen soll; als JSON-Datei übergeben.</summary>
internal sealed class AssistentAuftrag
{
    public AuftragArt Art { get; init; }

    /// <summary>Installer-.exe, Verknüpfung (.lnk) oder bei <see cref="AuftragArt.Gestartet"/> leer.</summary>
    public string Ziel { get; init; } = string.Empty;

    public string Argumente { get; init; } = string.Empty;

    /// <summary>Prozessname ohne .exe, dessen Fenster bedient werden (z. B. „unins000“).</summary>
    public string Programm { get; init; } = string.Empty;

    public required AssistentOptionen Optionen { get; init; }

    /// <summary>Datei, die der Hilfsprozess anlegt, sobald er bedienbereit ist; erst dann startet der Test den Installer.</summary>
    public string? BereitDatei { get; init; }

    /// <summary>Datei, die der Test anlegt, wenn der von ihm gestartete Prozess schon beendet ist (z. B. stiller Abbruch).</summary>
    public string? StarterBeendetDatei { get; init; }
}

/// <summary>
/// Bedient Assistent und Meldungen der Inno-Setup-Installer und des Deinstallers über UI Automation, wie ein Kunde:
/// Raum-Seite ausfüllen, „Weiter“, „Installieren“ bzw. „Fertigstellen“ klicken und erwartete Meldungen beantworten. Die
/// Seitenfolge ist nicht festgeschrieben. Jede nicht erwartete Meldung beendet den Test mit ihrem Text.
/// <para>
/// Installer und Deinstaller laufen erhöht (beim Kunden nach der UAC-Abfrage, auf den Test-VMs ohne Abfrage), der
/// Runner mit eingeschränktem Token. Windows sperrt UI Automation von niedriger zu höherer Integritätsstufe (UIPI), der
/// Assistent wäre sichtbar, aber nicht bedienbar. Läuft der Test nicht erhöht, startet er sich deshalb selbst als erhöhten
/// Hilfsprozess (<see cref="Programm"/>), der die Fenster bedient; Auftrag und Ergebnis gehen als JSON-Datei.
/// </para>
/// <para>
/// Installer und Verknüpfung startet weiter der Test selbst, wie der Kunde aus der Shell: Nur dann starten die
/// postinstall-Einträge (runasoriginaluser) Agent und Konfiguration ohne Adminrechte. Aus einem erhöhten Prozess
/// gestartet, liefen sie erhöht und wären für die Folgetests ebenso gesperrt. Der Hilfsprozess bekommt eine frische
/// Umgebung (runas); er liest deshalb nur den Auftrag, keine Umgebungsvariablen und kein <see cref="E2EUmgebung"/>.
/// </para>
/// </summary>
internal static class InstallerAssistent
{
    private static readonly TimeSpan Gesamtzeit = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SeitenTimeout = TimeSpan.FromSeconds(60);

    // Ohne laufenden Prozess so lange weiter beobachten: der Deinstaller startet sich als Kopie im Temp-Ordner neu.
    private static readonly TimeSpan Nachlauf = TimeSpan.FromSeconds(5);

    // Beschriftungen aus compiler:Languages\German.isl ohne '&'; sie bestimmen, welcher Knopf weiterführt.
    private static readonly string[] Weiterknoepfe = ["Weiter >", "Installieren", "Fertigstellen"];

    // Fenstertitel aus German.isl (SetupWindowTitle "Setup - %1"); die Klasse ist der VCL-Name des Assistenten.
    private const string AssistentKlasse = "TWizardForm";
    private const string AssistentTitelAnfang = "Setup - ";

    // Delphi-Programme haben ein unsichtbares Anwendungsfenster (TApplication); der Fortschritt des Deinstallers ist
    // kein Dialog. Beide zählen nie als Meldung.
    private static readonly string[] KeineDialogKlassen = [AssistentKlasse, "TApplication", "TMainForm", "TUninstallProgressForm"];

    // Reserve über die Gesamtzeit hinaus für Start des Hilfsprozesses und Aufräumen der Installer-Reste.
    private static readonly TimeSpan HilfsprozessReserve = TimeSpan.FromMinutes(2);

    // dotnet-Start des Hilfsprozesses auf einer langsamen VM.
    private static readonly TimeSpan HilfsprozessStart = TimeSpan.FromSeconds(60);

    private static readonly JsonSerializerOptions JsonOptionen = new() { WriteIndented = true };

    /// <summary>Startet einen Installer wie per Doppelklick (Shell); <paramref name="argumente"/> nur für das Setup-Log.</summary>
    public static Task<AssistentErgebnis> StarteUndFuehreDurchAsync(string exe, string argumente, AssistentOptionen optionen) =>
        AusfuehrenAsync(new AssistentAuftrag
        {
            Art = AuftragArt.Installer, Ziel = exe, Argumente = argumente,
            Programm = Path.GetFileNameWithoutExtension(exe), Optionen = optionen,
        });

    /// <summary>Startet eine Startmenü-Verknüpfung (z. B. „HälpMi entfernen“) und bedient, was der Installer bzw. Deinstaller zeigt.</summary>
    public static Task<AssistentErgebnis> StarteVerknuepfungUndFuehreDurchAsync(string lnk, string zielProgramm, AssistentOptionen optionen)
    {
        Assert.True(File.Exists(lnk), $"Startmenü-Verknüpfung fehlt: {lnk}");
        return AusfuehrenAsync(new AssistentAuftrag { Art = AuftragArt.Verknuepfung, Ziel = lnk, Programm = zielProgramm, Optionen = optionen });
    }

    /// <summary>Bedient einen Installer bzw. Deinstaller, den die App selbst gestartet hat (z. B. „Jetzt deinstallieren“).</summary>
    public static Task<AssistentErgebnis> BedieneGestartetenAsync(string programm, AssistentOptionen optionen) =>
        AusfuehrenAsync(new AssistentAuftrag { Art = AuftragArt.Gestartet, Programm = programm, Optionen = optionen });

    /// <summary>Einstieg des erhöhten Hilfsprozesses: Auftrag lesen, bedienen, Ergebnis schreiben (auch im Fehlerfall).</summary>
    public static async Task<int> HilfsprozessAsync(string auftragPfad, string ergebnisPfad)
    {
        var ergebnis = new AssistentErgebnis();
        try
        {
            var auftrag = JsonSerializer.Deserialize<AssistentAuftrag>(File.ReadAllText(auftragPfad), JsonOptionen)
                ?? throw new InvalidOperationException($"Auftrag {auftragPfad} ist leer.");
            if (auftrag.BereitDatei is { } bereit)
            {
                File.WriteAllText(bereit, string.Empty);
            }

            ergebnis = await BedieneLaufendenAsync(auftrag, ergebnis);
        }
        catch (Exception ex)
        {
            // Assert-Meldungen unverändert durchreichen; alles andere mit Stacktrace, der Test sieht sonst nichts davon.
            ergebnis.Fehler = ex is Xunit.Sdk.XunitException ? ex.Message : ex.ToString();
        }

        var tmp = ergebnisPfad + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(ergebnis, JsonOptionen));
        File.Move(tmp, ergebnisPfad, overwrite: true);
        return ergebnis.Fehler is null ? 0 : 1;
    }

    private static async Task<AssistentErgebnis> AusfuehrenAsync(AssistentAuftrag auftrag)
    {
        if (IstErhoeht())
        {
            var ergebnis = new AssistentErgebnis();
            try
            {
                return auftrag.Art == AuftragArt.Gestartet
                    ? await BedieneLaufendenAsync(auftrag, ergebnis)
                    : await FuehreDurchAsync(Starte(auftrag), auftrag.Programm, auftrag.Optionen, ergebnis);
            }
            catch (Xunit.Sdk.XunitException ex)
            {
                Assert.Fail($"{ex.Message}\nAblauf:\n{string.Join("\n", ergebnis.Protokoll.TakeLast(25))}");
                throw;
            }
        }

        var ordner = Path.Combine(Path.GetTempPath(), "haelpmi-e2e-assistent", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(ordner);
        var auftragPfad = Path.Combine(ordner, "auftrag.json");
        var ergebnisPfad = Path.Combine(ordner, "ergebnis.json");
        var hilfsauftrag = new AssistentAuftrag
        {
            Art = AuftragArt.Gestartet, Programm = auftrag.Programm, Optionen = auftrag.Optionen,
            BereitDatei = Path.Combine(ordner, "bereit"), StarterBeendetDatei = Path.Combine(ordner, "starter-beendet"),
        };
        File.WriteAllText(auftragPfad, JsonSerializer.Serialize(hilfsauftrag, JsonOptionen));

        var start = new ProcessStartInfo(DotnetHost(), $"\"{typeof(InstallerAssistent).Assembly.Location}\" {Programm.AssistentBefehl} \"{auftragPfad}\" \"{ergebnisPfad}\"")
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        using var hilfe = Process.Start(start) ?? throw new InvalidOperationException("Erhöhter Hilfsprozess ließ sich nicht starten.");
        var bereitBis = DateTime.UtcNow + HilfsprozessStart;
        while (!File.Exists(hilfsauftrag.BereitDatei) && !File.Exists(ergebnisPfad) && BeendetMit(hilfe) is null)
        {
            Assert.True(DateTime.UtcNow < bereitBis, $"Der erhöhte Hilfsprozess meldete sich nicht binnen {HilfsprozessStart} (Auftrag {auftragPfad}).");
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        // Ist der Hilfsprozess schon fertig (Fehler beim Anlauf), bliebe ein gestarteter Installer unbedient stehen.
        using var gestartet = File.Exists(hilfsauftrag.BereitDatei) && !File.Exists(ergebnisPfad) ? Starte(auftrag) : null;
        var bis = DateTime.UtcNow + Gesamtzeit + HilfsprozessReserve;
        int? exitHilfe = null;
        while (!File.Exists(ergebnisPfad) && DateTime.UtcNow < bis && exitHilfe is null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            if (gestartet is not null && BeendetMit(gestartet) is not null && !File.Exists(hilfsauftrag.StarterBeendetDatei))
            {
                File.WriteAllText(hilfsauftrag.StarterBeendetDatei!, string.Empty);
            }

            exitHilfe = BeendetMit(hilfe);
        }

        // Das Ergebnis wird vor dem Prozessende geschrieben; nach dem Ende kurz nachsehen.
        if (exitHilfe is not null && !File.Exists(ergebnisPfad))
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        Assert.True(File.Exists(ergebnisPfad),
            $"Der erhöhte Hilfsprozess lieferte kein Ergebnis ({(exitHilfe is { } code ? $"beendet mit Exit-Code {code}" : $"nach {Gesamtzeit + HilfsprozessReserve}")}; "
            + $"{auftrag.Art} {auftrag.Ziel} {auftrag.Programm}, Log: {auftrag.Optionen.Log}). Läuft er noch, kann der Test ihn ohne Adminrechte nicht beenden.");
        var antwort = JsonSerializer.Deserialize<AssistentErgebnis>(File.ReadAllText(ergebnisPfad), JsonOptionen)
            ?? throw new InvalidOperationException($"Ergebnis {ergebnisPfad} ist leer.");
        if (antwort.Fehler is { } fehler)
        {
            Assert.Fail($"{fehler}\nAblauf im Hilfsprozess:\n{string.Join("\n", antwort.Protokoll.TakeLast(25))}");
        }

        if (gestartet is not null)
        {
            gestartet.WaitForExit(TimeSpan.FromSeconds(10));
            antwort.ExitCode = BeendetMit(gestartet);
        }

        return antwort;
    }

    /// <summary>Wie der Kunde aus der Shell; null bei <see cref="AuftragArt.Gestartet"/> (die App startete den Prozess selbst).</summary>
    private static Process? Starte(AssistentAuftrag auftrag) => auftrag.Art switch
    {
        AuftragArt.Installer => Process.Start(new ProcessStartInfo(auftrag.Ziel, auftrag.Argumente) { UseShellExecute = true })
            ?? throw new InvalidOperationException($"{auftrag.Ziel} ließ sich nicht starten."),
        AuftragArt.Verknuepfung => Process.Start(new ProcessStartInfo(auftrag.Ziel) { UseShellExecute = true }),
        _ => null,
    };

    /// <summary>Im Hilfsprozess: auf die Prozesse des Programms warten und sie bedienen.</summary>
    private static async Task<AssistentErgebnis> BedieneLaufendenAsync(AssistentAuftrag auftrag, AssistentErgebnis ergebnis)
    {
        var bis = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (Pids(null, auftrag.Programm).Count == 0)
        {
            if (auftrag.StarterBeendetDatei is { } beendet && File.Exists(beendet))
            {
                // Still abgebrochen, bevor ein Fenster kam; ob das gewollt ist, prüft der Aufrufer (Exit-Code, Meldungen).
                ergebnis.Protokoll.Add($"{Zeit()} {auftrag.Programm} war beendet, bevor der Hilfsprozess ihn sah.");
                return ergebnis;
            }

            Assert.True(DateTime.UtcNow < bis, $"{auftrag.Programm} startete nicht binnen 30 s.");
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        return await FuehreDurchAsync(null, auftrag.Programm, auftrag.Optionen, ergebnis);
    }

    private static int? BeendetMit(Process prozess)
    {
        try
        {
            return prozess.HasExited ? prozess.ExitCode : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Handle ohne Abfragerecht auf den erhöhten Prozess: dann zählt nur die Ergebnisdatei bzw. die Frist.
            return null;
        }
    }

    private static bool IstErhoeht()
    {
        using var identitaet = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identitaet).IsInRole(WindowsBuiltInRole.Administrator);
    }

    // dotnet test setzt DOTNET_HOST_PATH auf das laufende dotnet; sonst über PATH wie im Workflow.
    private static string DotnetHost() =>
        Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } pfad && File.Exists(pfad) ? pfad : "dotnet";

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

            var knopf = assistent is null ? null : Weiterknopf(assistent);
            if (assistent is not null && knopf is null && Seitenkennung(assistent) is var ohneKnopf && ohneKnopf != letzteProtokollSeite)
            {
                letzteProtokollSeite = ohneKnopf;
                ergebnis.Protokoll.Add($"{Zeit()} Seite ohne Weiter-Knopf: {Kurz(ohneKnopf)}");
            }

            if (assistent is not null && knopf is not null)
            {
                var seite = Seitenkennung(assistent);
                if (seite != letzteProtokollSeite)
                {
                    letzteProtokollSeite = seite;
                    ergebnis.Protokoll.Add($"{Zeit()} Seite: {Kurz(seite)}");
                }

                ergebnis.Protokoll.Add($"{Zeit()} Klick „{Beschriftung(knopf)}“");
                Assert.True(seite != letzteGeklickteSeite || klicksAufSeite < 2,
                    $"Der Assistent bleibt nach zwei Klicks ohne Meldung auf derselben Seite: {seite} (Log: {optionen.Log})");
                if (optionen.FertigHaken is { } haken && Beschriftung(knopf) == "Fertigstellen")
                {
                    PruefeFertigHaken(assistent, haken, optionen);
                    ergebnis.FertigHakenGesehen = true;
                }

                try
                {
                    knopf.Invoke();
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
            if (assistent is null && DateTime.UtcNow - letzterFortschritt > SeitenTimeout
                && !automation.GetDesktop().FindAllChildren().Any(f => Gilt(() => pids.Contains(f.Properties.ProcessId.ValueOrDefault) && !f.IsOffscreen)))
            {
                Assert.Fail($"Kein Fenster des Installers seit {SeitenTimeout}, Prozesse laufen noch (Log: {optionen.Log})");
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

    private static List<TextBox> Raumfelder(AutomationElement assistent)
    {
        // Nach Lage statt nach UIA-Baumreihenfolge: Raumbezeichnung steht über der Raumnummer (InitializeWizard).
        var felder = assistent.FindAllDescendants(cf => cf.ByControlType(ControlType.Edit))
            .Where(e => Gilt(() => !e.IsOffscreen)).OrderBy(e => e.BoundingRectangle.Top).ToList();
        Assert.True(felder.Count == 2, $"Raum-Seite: {felder.Count} sichtbare Eingabefelder statt 2.");
        return felder.Select(f => f.AsTextBox()).ToList();
    }

    private static async Task KlickeWeiterUndErwarteMeldungAsync(UIA3Automation automation, HashSet<int> pids, AutomationElement assistent, string erwartet, AssistentOptionen optionen, AssistentErgebnis ergebnis)
    {
        var knopf = Weiterknopf(assistent) ?? throw new InvalidOperationException("Raum-Seite ohne Knopf „Weiter >“.");
        knopf.Invoke();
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
        var kaestchen = assistent.FindAllDescendants(cf => cf.ByControlType(ControlType.CheckBox))
            .Where(k => Gilt(() => !k.IsOffscreen)).ToList();
        var treffer = kaestchen.FirstOrDefault(k => Gilt(() => (k.Properties.Name.ValueOrDefault ?? string.Empty).Contains(haken, StringComparison.Ordinal)));
        Assert.True(treffer is not null,
            $"Fertig-Seite ohne Haken „{haken}“; sichtbar: {string.Join(" | ", kaestchen.Select(k => k.Properties.Name.ValueOrDefault))} (Log: {optionen.Log})");
        Assert.True(treffer!.AsCheckBox().IsChecked == true, $"Haken „{haken}“ ist auf der Fertig-Seite nicht vorausgewählt.");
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
                .Where(t => !t.IsOffscreen).Select(t => t.Properties.Name.ValueOrDefault));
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
        foreach (var fenster in automation.GetDesktop().FindAllChildren())
        {
            if (Gilt(() => fenster.Properties.ClassName.ValueOrDefault == AssistentKlasse
                           || (pids.Contains(fenster.Properties.ProcessId.ValueOrDefault)
                               && (fenster.Properties.Name.ValueOrDefault ?? string.Empty).StartsWith(AssistentTitelAnfang, StringComparison.Ordinal))))
            {
                return fenster;
            }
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
        if (fenster.Properties.ControlType.ValueOrDefault != ControlType.Window || fenster.IsOffscreen)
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

    private static Button? Weiterknopf(AutomationElement assistent)
    {
        try
        {
            return assistent.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
                .Where(k => Weiterknoepfe.Contains(Beschriftung(k)) && k.IsEnabled && !k.IsOffscreen)
                .Select(k => k.AsButton())
                .FirstOrDefault();
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return null;
        }
    }

    private static string Zeit() => DateTime.Now.ToString("HH:mm:ss.fff");

    private static string Kurz(string text) => text.Length <= 200 ? text : text[..200] + "…";

    /// <summary>Sichtbare und unsichtbare Fenster der Installer-Prozesse, für das Protokoll.</summary>
    private static string Fensterliste(UIA3Automation automation, HashSet<int> pids)
    {
        try
        {
            var fenster = automation.GetDesktop().FindAllChildren()
                .Where(f => Gilt(() => pids.Contains(f.Properties.ProcessId.ValueOrDefault)))
                .Select(f => $"{f.Properties.ClassName.ValueOrDefault}/„{f.Properties.Name.ValueOrDefault}“/{(Gilt(() => f.IsOffscreen) ? "verdeckt" : "sichtbar")}")
                .ToList();
            return fenster.Count == 0 ? "keine" : string.Join("; ", fenster);
        }
        catch (Exception ex) when (IstUiaFehler(ex))
        {
            return $"nicht lesbar ({ex.Message})";
        }
    }

    private static string Beschriftung(AutomationElement knopf) =>
        (knopf.Properties.Name.ValueOrDefault ?? string.Empty).Replace("&", string.Empty, StringComparison.Ordinal).Trim();

    private static bool Sichtbar(AutomationElement wurzel, string name) =>
        wurzel.FindAllDescendants(cf => cf.ByName(name)).Any(e => !e.IsOffscreen);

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
        ex is COMException or InvalidOperationException or ElementNotAvailableException or ElementNotEnabledException;
}
