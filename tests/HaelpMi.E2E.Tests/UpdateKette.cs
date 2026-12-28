using System.Text.Json;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using System.IO.Pipes;
using HaelpMi.Core.Ipc;
using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Auto-Update über den Kundenweg (#325, T49 ff.): Der Admin (A) liest ein mit dem Test-Anbieterschlüssel signiertes Paket im
/// Dashboard ein und gibt es frei; B und C bekommen es ohne Handgriff. Die Pakete baut der Workflow (ci/e2e/pakete-bauen.ps1) und
/// legt sie nur auf A ab (HAELPMI_E2E_PAKETE); B und C holen sie über die Verteilung.
/// </summary>
internal static class UpdateKette
{
    public const string Praefix = "t49";

    public const string MarkeZiel = "t49-a-freigegeben";

    /// <summary>A hat T9 bis T42 hinter sich und beginnt T49; erst dann darf C seinen Agent wieder starten.</summary>
    public const string MarkeABeginnt = "t49-a-beginnt";

    private static readonly TimeSpan Frist = TimeSpan.FromSeconds(30);

    /// <summary>Installation, Selbsttest und Neustart von Agent und Dienst auf dem Admin-PC.</summary>
    public static readonly TimeSpan EigenesUpdate = TimeSpan.FromMinutes(12);

    /// <summary>Bis die Welle B und C erreicht (erste Welle ein PC, dann der Rest, mit Wartezeiten des Orchestrators).</summary>
    public static readonly TimeSpan Verteilung = TimeSpan.FromMinutes(30);

    public sealed record Paket(string Name, string Version, string Exe, string Manifest);

    /// <summary>false, wenn der Lauf keine Pakete hat (produkt_ref: Altstände kennen die Test-Anbieterschlüssel nicht).</summary>
    public static bool Moeglich => E2EUmgebung.ProduktRef is null;

    /// <summary>Wie <see cref="Moeglich"/>, vermerkt aber bei Nein den Fall in <c>nicht-geprueft.txt</c> und im Testprotokoll.</summary>
    public static bool Pruefbar([System.Runtime.CompilerServices.CallerMemberName] string fall = "")
    {
        if (Moeglich)
        {
            return true;
        }
        Artefakte.NichtGeprueft(fall, "produkt_ref: Altstände kennen die Test-Anbieterschlüssel nicht");
        return false;
    }

    public static string BasisVersion { get; private set; } = "";

    public static Paket LiesPaket(string name)
    {
        var ordner = Environment.GetEnvironmentVariable("HAELPMI_E2E_PAKETE");
        Assert.False(string.IsNullOrWhiteSpace(ordner), "HAELPMI_E2E_PAKETE fehlt: Der Workflow hat keine Update-Pakete auf A abgelegt.");
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ordner!, "pakete.json")));
        BasisVersion = doc.RootElement.GetProperty("basis").GetString()!;
        foreach (var p in doc.RootElement.GetProperty("pakete").EnumerateArray())
        {
            if (p.GetProperty("name").GetString() == name)
            {
                return new Paket(name, p.GetProperty("version").GetString()!,
                    Path.Combine(ordner!, p.GetProperty("exe").GetString()!), Path.Combine(ordner!, p.GetProperty("manifest").GetString()!));
            }
        }

        throw new InvalidOperationException($"pakete.json kennt das Paket '{name}' nicht.");
    }

    // ------------------------------------------------------------------ Zustand dieses PCs

    public static string? InstallierteVersion() => Installerwege.LiesDisplayVersion();

    public static string? AgentDateiVersion() => Altstand.AgentVersion()?.ToString();

    /// <summary>Zustand des Update-Dienstes (Running, Stopped …) oder „fehlt“.</summary>
    public static string DienstZustand()
    {
        // sc.exe statt PowerShell: Der PowerShell-Start brauchte auf den Test-VMs zeitweise mehr als 60 s.
        var ergebnis = Prozess.Ausfuehren("sc.exe", "query HaelpMiUpdateService", TimeSpan.FromSeconds(30));
        var treffer = System.Text.RegularExpressions.Regex.Match(ergebnis.StdOut, @"STATE\s*:\s*\d+\s+(\w+)");
        if (!treffer.Success)
        {
            return ergebnis.Ausgabe.Contains("1060", StringComparison.Ordinal) ? "fehlt" : $"unbekannt ({ergebnis.Ausgabe.Trim()})";
        }

        return string.Concat(treffer.Groups[1].Value.Split('_').Select(t => char.ToUpperInvariant(t[0]) + t[1..].ToLowerInvariant()));
    }

    /// <summary>
    /// Der Installer wartet den Dienststart nicht ab; auf den Test-VMs scheitert er manchmal mit Fehler 1053 (#352). Ein einmaliger
    /// Startversuch, dann gilt: läuft er nicht, scheitert der Fall mit der Marke [DIENST #352] statt als Produktfehler des Updates.
    /// </summary>
    public static void StelleDienstSicher(string geraet)
    {
        if (DienstZustand() == "Running")
        {
            return;
        }

        var vorher = DienstZustand();
        Prozess.Ausfuehren("sc.exe", "start HaelpMiUpdateService", TimeSpan.FromSeconds(60));
        var frist = DateTime.UtcNow.AddSeconds(30);
        while (DienstZustand() != "Running" && DateTime.UtcNow < frist)
        {
            Thread.Sleep(1000);
        }

        Assert.True(DienstZustand() == "Running",
            $"[DIENST #352] Der Update-Dienst läuft auf {geraet} nicht (vorher: {vorher}, nach sc start: {DienstZustand()}); bekannter Dienststart-Fehler 1053 auf den Test-VMs, kein Fehler des Updates.{Environment.NewLine}{DienstDiagnose()}");
    }

    /// <summary>Warum der Dienst nicht startet: Dienststatus, Fehler der Dienststeuerung, .NET-Abstürze und Logdateien des Dienstes.</summary>
    private static string DienstDiagnose() => Prozess.PowerShell(
        "$o = @(); $o += (sc.exe qc HaelpMiUpdateService | Out-String); " +
        "$o += (Get-WinEvent -FilterHashtable @{LogName='System'; ProviderName='Service Control Manager'} -MaxEvents 6 -ErrorAction SilentlyContinue | ForEach-Object { $_.TimeCreated.ToString('HH:mm:ss') + ' ' + $_.Message }) -join \"`n\"; " +
        "$o += (Get-WinEvent -FilterHashtable @{LogName='Application'; Level=2} -MaxEvents 4 -ErrorAction SilentlyContinue | ForEach-Object { $_.TimeCreated.ToString('HH:mm:ss') + ' ' + $_.ProviderName + ' ' + $_.Message.Substring(0, [Math]::Min(600, $_.Message.Length)) }) -join \"`n\"; " +
        "foreach ($l in Get-ChildItem (Join-Path $env:ProgramFiles 'HaelpMi-Update'), (Join-Path $env:ProgramData 'HaelpMi-Update') -Recurse -Include *.log -ErrorAction SilentlyContinue) { $o += $l.FullName; $o += (Get-Content $l.FullName -Tail 15 -ErrorAction SilentlyContinue) -join \"`n\" }; " +
        "$o -join \"`n\"");

    public static async Task WarteAufVersionAsync(string version, TimeSpan timeout, string wer)
    {
        await WarteBisAsync(() =>
            {
                return InstallierteVersion() == version && AgentDateiVersion() == version;
            }, timeout,
            () => $"{wer}: Nach {timeout} ist nicht Version {version} installiert (Registry: {InstallierteVersion()}, Agent-Datei: {AgentDateiVersion()}, Dienst: {DienstZustand()}).");
        await WarteBisAsync(() => Prozess.LaeuftInEigenerSitzung(AgentProzess), TimeSpan.FromMinutes(3),
            $"{wer}: Nach dem Update läuft kein Agent in der Sitzung des Tests.");
        Assert.Equal("Running", DienstZustand());
    }

    // ------------------------------------------------------------------ Admin-PC

    /// <summary>Stellt sicher, dass die angegebenen PCs im Geräteverzeichnis stehen; sonst lässt A sie im Dashboard zu.</summary>
    public static async Task StelleZulassungSicherAsync(IReadOnlyList<Guid> ids)
    {
        if (ids.All(id => LiesConfig()?.DeviceDirectory.ContainsKey(id) == true))
        {
            return;
        }

        await Zulassung.ZulasseUeberDashboardAsync(ids);
    }

    internal static DashboardSeite OeffneUpdates(HaelpMiApp app)
    {
        var seite = DashboardSeite.Oeffne(app);
        seite.WaehleTabPerId("DevicesTabItem");
        return seite;
    }

    private static async Task<AutomationElement> WarteAufAufgabeAsync(DashboardSeite seite, string knopfText, TimeSpan timeout)
    {
        AutomationElement? knopf = null;
        await WarteBisAsync(() =>
        {
            knopf = seite.Fenster.FindFirstDescendant(c => c.ByAutomationId("TaskButton"));
            return knopf is not null && !knopf.IsOffscreen && knopf.Name == knopfText;
        }, timeout, () => $"Die Updatekarte zeigt den Knopf „{knopfText}“ nicht (jetzt: „{knopf?.Name}“, Aufgabe: „{seite.Element("TaskText").Name}“).");
        return knopf!;
    }

    /// <summary>
    /// Wartet für das Foto bis zu 20 s, bis der Reiter „Updates“ „Update läuft.“ zeigt (statt fester Pause, die den Zustand vor dem Klick
    /// erwischt). Läuft die Meldung nicht ein, entsteht das Foto trotzdem; ein Foto ist kein Testergebnis.
    /// </summary>
    private static async Task WarteAufLaufMeldungFuerFotoAsync(DashboardSeite seite)
    {
        var laeuft = UpdateTexts.Get("Task.Running.Text");
        var ende = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < ende)
        {
            try
            {
                if (seite.Element("TaskText").Name.Contains(laeuft, StringComparison.Ordinal))
                {
                    break;
                }
            }
            catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                // Element kurz nicht lesbar (Fenster baut sich um): weiter versuchen.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        await Task.Delay(TimeSpan.FromMilliseconds(500));
    }

    /// <summary>Nach „Aktualisieren“ zeigt der Reiter sofort, dass das Update läuft bzw. auf das Ende eines Alarms wartet.</summary>
    private static async Task WarteAufLaufZustandAsync(DashboardSeite seite)
    {
        var erwartet = new[] { UpdateTexts.Get("Task.Running.Text"), UpdateTexts.Get("Task.ThisPcWaiting.Text") };
        await WarteBisAsync(() => erwartet.Any(t => seite.Element("TaskText").Name.Contains(t, StringComparison.Ordinal)), TimeSpan.FromSeconds(20),
            () => $"Nach „Aktualisieren“ zeigt der Reiter weder Lauf noch Wartezustand, sondern „{seite.Element("TaskText").Name}“.");
    }

    /// <summary>
    /// Wartet bis zur Frist auf die Update-Meldung unten rechts (Fenster des Agents) und legt beim ersten Sehen ein Bildschirmfoto ab.
    /// Das Ergebnis steht in <c>toast-beobachtung.txt</c>: Die Meldung lebt im Agent und verschwindet beim Neustart, ein Foto
    /// zu früh oder zu spät zeigt sie nicht, ohne dass sie fehlt.
    /// </summary>
    /// <returns>Läuft seit der ersten Sichtung; null, wenn die Meldung nicht zu sehen war.</returns>
    private static async Task<System.Diagnostics.Stopwatch?> BeobachteToastAsync(HaelpMiApp app, string text, string foto, TimeSpan frist, Func<bool>? abbruch = null)
    {
        var ende = DateTime.UtcNow + frist;
        var gesehen = false;
        while (DateTime.UtcNow < ende && !gesehen && abbruch?.Invoke() != true)
        {
            try
            {
                gesehen = app.FindeToast("UpdateResultToastWindow") is { } fenster && fenster.Name.Contains(text, StringComparison.Ordinal);
            }
            catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                // Fenster baut sich gerade auf oder zu: erneut versuchen.
            }

            if (!gesehen)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(150));
            }
        }

        var seit = gesehen ? System.Diagnostics.Stopwatch.StartNew() : null;
        if (gesehen)
        {
            // Das Fenster ist schon da, blendet aber 280 ms ein (Opacity 0 bis 1): ein sofortiges Foto zeigt es leer (Lauf 50631049668).
            await Task.Delay(TimeSpan.FromMilliseconds(1200));
            Bildschirmfotos.Bildschirm(foto);
        }

        var zeile = $"{DateTime.UtcNow:HH:mm:ss} „{text}“: {(gesehen ? "gesehen" : $"nicht gesehen innerhalb {frist.TotalSeconds:0} s")} ({foto})";
        Console.WriteLine("Toast " + zeile);
        Directory.CreateDirectory(Artefakte.Ordner);
        File.AppendAllText(Path.Combine(Artefakte.Ordner, "toast-beobachtung.txt"), zeile + Environment.NewLine);
        return seit;
    }

    /// <summary>Wählt im Windows-Dateidialog des Einlese-Fensters eine Datei: Pfad eintippen, Eingabe.</summary>
    private static async Task WaehleDateiAsync(HaelpMiApp app, Window fenster, string knopfId, string pfad)
    {
        Element(fenster, knopfId).AsButton().Invoke();
        AutomationElement? dialog = null;
        await WarteBisAsync(() => (dialog = app.FindeDialogUeberall(KonfigProzess)) is not null, Frist,
            "Dateiauswahl des Einlese-Fensters ist nicht erschienen.");
        dialog!.Focus();
        await Task.Delay(500);
        Keyboard.Type(pfad);
        Keyboard.Press(VirtualKeyShort.ENTER);
        await WarteBisAsync(() => app.FindeDialogUeberall(KonfigProzess) is null, Frist, $"Die Dateiauswahl schließt sich nach Eingabe von {pfad} nicht.");
    }

    /// <summary>„Update-Dateien einlesen“ im Reiter „Updates“ mit einer Datei (die Schwesterdatei findet das Fenster im selben Ordner).</summary>
    public static async Task LiesPaketEinAsync(HaelpMiApp app, DashboardSeite seite, Paket paket, string erwartung = "")
    {
        (await WarteAufAufgabeAsync(seite, UpdateTexts.Get("Btn.Import"), TimeSpan.FromSeconds(90))).AsButton().Invoke();
        var fenster = app.WarteAuf(() => app.FindeFensterMitKind(KonfigProzess, "PrimaryButton", "CancelButton"), "Einlese-Fenster für Update-Dateien", Frist);
        Bildschirmfotos.Fenster(fenster, "u2a-update-einlesen-leer");
        await WaehleDateiAsync(app, fenster, "FilePanel_Import.File1", paket.Exe);
        await WaehleZwischenUpdateFallsGefordertAsync(app, fenster);
        await WarteBisAsync(() => Element(fenster, "PrimaryButton").IsEnabled, TimeSpan.FromSeconds(60),
            () => $"„{UpdateTexts.Get("Btn.Import")}“ bleibt gesperrt, die Prüfung der Dateien meldet: {NameVon(fenster, "StatusText")}");
        Bildschirmfotos.Fenster(fenster, "u2b-update-einlesen-geprueft");
        Element(fenster, "PrimaryButton").AsButton().Invoke();
        await WarteBisAsync(() => app.FindeFensterMitKind(KonfigProzess, "PrimaryButton", "CancelButton") is null, TimeSpan.FromSeconds(60),
            () => $"Das Einlese-Fenster schließt sich nach dem Einlesen nicht, Meldung: {NameVon(fenster, "StatusText")}");
    }

    /// <summary>
    /// Verlangt das Fenster ein Zwischen-Update (zweite Dateizeile erscheint), wird dessen Paket gewählt: „Update-Dateien einlesen“
    /// bleibt gesperrt, bis auch diese Datei gewählt ist.
    /// </summary>
    private static async Task WaehleZwischenUpdateFallsGefordertAsync(HaelpMiApp app, Window fenster)
    {
        const string zeile = "BridgeFilePanel_Import.File1";
        await WarteBisAsync(
            () => Element(fenster, "PrimaryButton").IsEnabled || fenster.FindFirstDescendant(c => c.ByAutomationId(zeile)) is { IsOffscreen: false },
            TimeSpan.FromSeconds(60), () => $"Weder Zwischen-Update-Zeile noch freigegebener Knopf, Meldung: {NameVon(fenster, "StatusText")}");
        if (fenster.FindFirstDescendant(c => c.ByAutomationId(zeile)) is not { IsOffscreen: false })
        {
            return;
        }

        Bildschirmfotos.Fenster(fenster, "u2c-einlesen-zwischen-update-fehlt");
        var hinweis = NameVon(fenster, "BridgeExplain");
        var treffer = System.Text.RegularExpressions.Regex.Match(hinweis, @"\d+\.\d+\.\d+");
        Assert.True(treffer.Success, $"Zwischen-Update ohne lesbare Version im Hinweis: '{hinweis}'");
        await WaehleDateiAsync(app, fenster, zeile, LiesPaketMitVersion(treffer.Value).Exe);
    }

    private static Paket LiesPaketMitVersion(string version)
    {
        var ordner = Environment.GetEnvironmentVariable("HAELPMI_E2E_PAKETE");
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ordner!, "pakete.json")));
        foreach (var p in doc.RootElement.GetProperty("pakete").EnumerateArray())
        {
            if (p.GetProperty("version").GetString() == version)
            {
                return LiesPaket(p.GetProperty("name").GetString()!);
            }
        }

        throw new InvalidOperationException($"pakete.json hat kein Paket mit Version {version} (Zwischen-Update).");
    }

    /// <summary>„Aktualisieren“ in der Zeile des eigenen PCs: ein Klick, ohne Rückfrage.</summary>
    public static async Task AktualisiereDiesenPcAsync(DashboardSeite seite)
    {
        var id = $"DeviceUpdateButton_{EigeneDeviceId()}";
        AutomationElement? knopf = null;
        await WarteBisAsync(() => (knopf = seite.Fenster.FindFirstDescendant(c => c.ByAutomationId(id))) is not null,
            TimeSpan.FromSeconds(90), () => $"In der Zeile dieses PCs steht kein Knopf „Aktualisieren“ (Aufgabe: „{seite.Element("TaskText").Name}“).");
        knopf!.AsButton().Invoke();
    }

    /// <summary>Knopf der Updatekarte, mit einem Klick und ohne Rückfrage.</summary>
    public static async Task GibFreiAsync(HaelpMiApp app, DashboardSeite seite, string knopfTextKey)
    {
        (await WarteAufAufgabeAsync(seite, UpdateTexts.Get(knopfTextKey), TimeSpan.FromSeconds(90))).AsButton().Invoke();
    }

    /// <summary>
    /// A liest <paramref name="paket"/> ein, aktualisiert nur sich und gibt es danach für alle frei. Kehrt zurück, wenn A auf der neuen
    /// Version läuft und die Freigabe für alle gegeben ist.
    /// </summary>
    /// <returns>Befund zur Ende-Meldung oder null; der Aufrufer prüft ihn erst, wenn auch B und C fertig sind.</returns>
    public static async Task<string?> AktualisiereUndGibFreiAsync(Paket paket, Action? freigegeben = null, IReadOnlyList<Guid>? beobachte = null)
    {
        // Mit bald ablaufender Lizenz zeigt der neue Agent beim Start den Lizenzhinweis, der stehen bleibt: Die Ende-Meldung muss
        // sich darüber setzen. Gleiche Ausstellungszeit wie die gültige Lizenz, B und C übernehmen sie deshalb nicht.
        Lizenz.Einspielen(Lizenz.Bald);
        Task<string?> endeMeldung;
        using (var app = new HaelpMiApp())
        {
            await app.SchliesseSenderBannerAsync();
            var seite = OeffneUpdates(app);
            await Task.Delay(TimeSpan.FromSeconds(2));
            Bildschirmfotos.Fenster(seite.Fenster, "u1-updates-vor-dem-einlesen");
            await LiesPaketEinAsync(app, seite, paket);
            await Task.Delay(TimeSpan.FromSeconds(2));
            Bildschirmfotos.Fenster(seite.Fenster, "u3-updates-eingelesen-aktualisieren");
            await AktualisiereDiesenPcAsync(seite);
            // Nach einem Alarm früherer Fälle beginnt das Update erst nach der Sperrzeit.
            var beginn = BeobachteToastAsync(app, UpdateToastModel.TextFor(UpdateToastKind.Starting), "u4b-bildschirm-toast-beginn",
                new UpdateGateOptions().QuietAfterAlarm + TimeSpan.FromMinutes(3));
            await WarteAufLaufZustandAsync(seite);
            Bildschirmfotos.Fenster(seite.Fenster, "u4-updates-waehrend-update");
            var beginnGesehen = await beginn is not null;
            // Die Ende-Meldung steht nur 10 s und kann schon kommen, während noch auf die Version gewartet wird: nebenher beobachten.
            var ende = Task.Run(() => PruefeEndeMeldungAsync(EigenesUpdate + TimeSpan.FromMinutes(6)));
            endeMeldung = beginnGesehen ? ende : ende.ContinueWith(t =>
                $"Die Meldung „{UpdateToastModel.TextFor(UpdateToastKind.Starting)}“ ist nach „Aktualisieren“ nicht erschienen. {t.Result}");
        }

        await WarteAufVersionAsync(paket.Version, EigenesUpdate, "A");
        var endeBefund = await endeMeldung;
        Lizenz.Einspielen(Lizenz.Gueltig);
        await WarteAufAgentAsync(TimeSpan.FromMinutes(2));

        using (var app = new HaelpMiApp())
        {
            await app.SchliesseSenderBannerAsync();
            var seite = OeffneUpdates(app);
            await Task.Delay(TimeSpan.FromSeconds(2));
            Bildschirmfotos.Fenster(seite.Fenster, "u5-updates-nach-eigenem-update");
            Bildschirmfotos.Fenster(seite.Fenster, "u6-geraete-updates-version-und-zustand");
            // Geräteliste mit langem Rechnernamen: Name gekürzt, keine Überlappung mit Raum und Benutzer; danach die Erklärung zur Spalte „Verifiziert“.
            if (seite.Fenster.FindFirstDescendant(c => c.ByAutomationId("VerifiziertHilfeButton")) is { } hilfe)
            {
                hilfe.AsButton().Invoke();
                await Task.Delay(TimeSpan.FromMilliseconds(500));
                Bildschirmfotos.Fenster(seite.Fenster, "u6c-verifiziert-hilfe-und-geraeteliste");
                hilfe.AsButton().Invoke();
            }
            // Das Lizenz-Banner erscheint nur bei einem Lizenzproblem; ohne Banner entsteht kein Foto (u6 zeigt den Reiter).
            if (seite.Fenster.FindFirstDescendant(c => c.ByAutomationId("ImportLicenseButton")) is { IsOffscreen: false })
            {
                Bildschirmfotos.Fenster(seite.Fenster, "u6b-lizenz-banner");
            }

            Bildschirmfotos.Fenster(seite.Fenster, "u6d-updates-alle-aktualisieren-knopf");
            await GibFreiAsync(app, seite, "Btn.All");
            freigegeben?.Invoke();
            // Die anderen PCs haben die Version noch nicht: hinter ihrer Version steht ein Symbol, beim eigenen (aktuellen) PC keines.
            await WarteBisAsync(() => seite.Fenster.FindAllDescendants().Any(e => e.Properties.AutomationId.ValueOrDefault?.StartsWith("UpdateStateButton_", StringComparison.Ordinal) == true),
                Frist, "Nach „Alle aktualisieren“ steht hinter keiner Version ein Zustandssymbol.");
            Assert.Null(seite.Fenster.FindFirstDescendant(c => c.ByAutomationId($"UpdateStateButton_{EigeneDeviceId()}")));
            // Die Fotos laufen zwischen den Beobachtungsrunden: Davor gemacht, könnte ein PC schon fertig sein, ehe er gesehen wurde.
            Action[] fotos =
            {
                () => Bildschirmfotos.Fenster(seite.Fenster, "u7-updates-alle-aktualisiert-verteilung"),
                () => FotoZustandsTooltip(seite, "u7b-bildschirm-tooltip-zustand"),
                () => FotoSchmalesFenster(seite, "u7c-updates-schmales-fenster"),
            };
            if (beobachte is not null)
            {
                await SieheInstallationAsync(seite, beobachte, new Queue<Action>(fotos));
            }
            else
            {
                await Task.Delay(TimeSpan.FromSeconds(3));
                foreach (var foto in fotos)
                {
                    foto();
                }
            }
        }

        BeendeKonfiguration();
        return endeBefund;
    }

    /// <summary>
    /// Die Meldung „Aktualisiert“ nach dem eigenen Update: Sie erscheint, steht mindestens 10 s und liegt nicht unter dem Lizenzhinweis.
    /// Gemessen wird ab der ersten Sichtung, also etwas später als das Erscheinen; deshalb gilt 7 s später „noch da“ als erfüllt.
    /// </summary>
    /// <returns>null, wenn alles stimmt, sonst der Befund.</returns>
    private static async Task<string?> PruefeEndeMeldungAsync(TimeSpan frist)
    {
        using var app = new HaelpMiApp();
        const string foto = "u5b-bildschirm-nach-update-toast-ende";
        if (await BeobachteToastAsync(app, UpdateToastModel.TextFor(UpdateToastKind.Done), foto, frist) is not { } gesehenSeit)
        {
            return $"Die Meldung „{UpdateToastModel.TextFor(UpdateToastKind.Done)}“ ist innerhalb {frist} nach dem eigenen Update nicht erschienen.";
        }

        var befunde = new List<string>();
        var hinweis = app.FindeToast("LicenseReminderToastWindow");
        if (hinweis is null)
        {
            befunde.Add("Der Lizenzhinweis (bald ablaufende Lizenz) ist nicht sichtbar, die Überdeckung ist damit nicht geprüft.");
        }

        var geprueft = false;
        while (gesehenSeit.Elapsed < TimeSpan.FromSeconds(30))
        {
            try
            {
                if (app.FindeToast("UpdateResultToastWindow") is not { } meldung)
                {
                    break;
                }

                // Ab 7 s: Die Sichtung selbst hinkt dem Erscheinen etwas nach, die Meldung steht 10 s.
                if (!geprueft && gesehenSeit.Elapsed >= TimeSpan.FromSeconds(7))
                {
                    if (hinweis is not null && meldung.BoundingRectangle.IntersectsWith(hinweis.BoundingRectangle))
                    {
                        befunde.Add($"Die Ende-Meldung {meldung.BoundingRectangle} und der Lizenzhinweis {hinweis.BoundingRectangle} überschneiden sich.");
                    }

                    geprueft = true;
                    Bildschirmfotos.Bildschirm("u5c-bildschirm-toast-ende-nach-7s");
                }
            }
            catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                // Fenster kurz nicht lesbar: erneut versuchen.
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        var dauer = gesehenSeit.Elapsed;
        File.AppendAllText(Path.Combine(Artefakte.Ordner, "toast-beobachtung.txt"), $"Ende-Meldung sichtbar für mindestens {dauer.TotalSeconds:0.0} s{Environment.NewLine}");
        if (!geprueft)
        {
            befunde.Add($"Die Ende-Meldung war schon nach {dauer.TotalSeconds:0.0} s weg (verlangt: 10 s).");
        }

        // Der Hinweis bliebe sonst über dem Dashboard stehen und in den folgenden Fotos.
        hinweis?.FindFirstDescendant(c => c.ByAutomationId("CloseButton"))?.AsButton().Invoke();
        return befunde.Count == 0 ? null : string.Join(" ", befunde);
    }

    /// <summary>
    /// T49, Admin-Sicht ohne jeden Klick: hinter der Version jedes anderen PCs steht erst „wird installiert“, danach kein Symbol (aktuell).
    /// </summary>
    private static async Task SieheInstallationAsync(DashboardSeite seite, IReadOnlyList<Guid> ids, Queue<Action> fotos)
    {
        var laeuft = UpdateTexts.Get("State.RunningName");
        var gesehen = new HashSet<Guid>();
        var fertig = new HashSet<Guid>();
        var zuletzt = new Dictionary<Guid, string>();
        await WarteBisAsync(() =>
        {
            foreach (var id in ids.Where(id => !fertig.Contains(id)))
            {
                try
                {
                    var symbol = seite.Fenster.FindFirstDescendant(c => c.ByAutomationId($"UpdateStateButton_{id}"));
                    zuletzt[id] = symbol?.Name ?? "(kein Symbol)";
                    if (symbol?.Name.Contains(laeuft, StringComparison.Ordinal) == true)
                    {
                        if (gesehen.Add(id))
                        {
                            Bildschirmfotos.Fenster(seite.Fenster, $"u7a-admin-sieht-wird-installiert-{gesehen.Count}");
                        }
                    }
                    else if (symbol is null && gesehen.Contains(id))
                    {
                        fertig.Add(id);
                    }
                }
                catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException)
                {
                    // Zeile wird gerade ersetzt: beim nächsten Durchgang erneut lesen.
                }
            }

            // Höchstens ein Foto je Runde, damit die Beobachtung nur kurz aussetzt.
            if (fotos.TryDequeue(out var foto))
            {
                foto();
                return false;
            }

            return fertig.Count == ids.Count;
        }, Verteilung, () => $"Admin-Ansicht: nicht jeder PC zeigte „wird installiert“ und danach „aktuell“ (gesehen: {gesehen.Count}, fertig: {fertig.Count} von {ids.Count}; zuletzt: {string.Join(" | ", zuletzt.Select(z => $"{z.Key}: {z.Value}"))}).");
    }

    // ------------------------------------------------------------------ Agent-Schnittstelle des Dashboards (ohne Fenster)

    // Nach „Für alle PCs freigeben“ zeigt das Dashboard nur noch „Verteilung anhalten“ und kein Einlesen mehr; T50 ff. nehmen darum
    // dieselben Aktionen über die Schnittstelle, die auch das Dashboard benutzt (UpdateAreaClient). T49 bleibt der Kundenweg.
    internal static readonly UpdateAreaClient Bereich = new(new IpcClient());

    public static async Task<UpdateAreaReply> SendeAsync(UpdateAreaRequest anfrage, string was)
    {
        var antwort = await Bereich.SendAsync(anfrage);
        Assert.True(antwort is not null, $"{was}: Der Agent antwortet nicht auf der Schnittstelle des Dashboards.");
        return antwort!;
    }

    /// <summary>Prüft Dateien wie das Einlese-Fenster, ohne etwas abzulegen.</summary>
    public static Task<UpdateAreaReply> PruefeDateienAsync(string manifest, string exe, string was) =>
        SendeAsync(new UpdateAreaRequest(UpdateAreaAction.CheckFiles, manifest, exe), was);

    /// <summary>Liest ein Paket (und optional dessen Brückenversion) ein; scheitert, wenn der Agent es ablehnt.</summary>
    public static async Task LiesEinAsync(Paket paket, Paket? bruecke = null)
    {
        var antwort = await SendeAsync(new UpdateAreaRequest(UpdateAreaAction.ImportFiles, paket.Manifest, paket.Exe, bruecke?.Manifest, bruecke?.Exe),
            $"Einlesen von {paket.Name}");
        Assert.True(antwort.Ok, $"Der Agent lehnt das Einlesen von Paket '{paket.Name}' ({paket.Version}) ab: {antwort.Code} ({antwort.Detail}).");
    }

    public static async Task FuehreAusAsync(UpdateAreaAction aktion, string was)
    {
        var antwort = await SendeAsync(new UpdateAreaRequest(aktion), was);
        Assert.True(antwort.Ok, $"{was}: Der Agent lehnt ab: {antwort.Code} ({antwort.Detail}).");
    }

    /// <summary>„Nur diesen PC aktualisieren“ über die Schnittstelle und warten, bis dieser PC auf der Version des Pakets läuft.</summary>
    public static async Task GibDiesemPcFreiUndWarteAsync(Paket paket, string wer, TimeSpan? frist = null)
    {
        // Der Agent endet für die Installation; ob seine Antwort noch ankommt, ist offen. Entscheidend ist, dass der Dienst das Update annimmt.
        var antwort = await Bereich.SendAsync(new UpdateAreaRequest(UpdateAreaAction.ApproveThisPc));
        if (antwort is not null)
        {
            Assert.True(antwort.Ok, $"{wer}: „Nur diesen PC aktualisieren“ wird abgelehnt: {antwort.Code} ({antwort.Detail}).");
        }

        await UpdateRueckweg.WarteAufUpdateStartAsync(paket.Version, wer);
        await WarteAufVersionAsync(paket.Version, frist ?? EigenesUpdate, wer);
        await WarteAufAgentAsync(TimeSpan.FromMinutes(2));
        // Die Version steht schon nach dem Kopieren der Dateien in der Registry. Danach läuft noch Selbsttest und Bereitmeldung des
        // Update-Dienstes; beendet der Test den Agent in dieser Zeit, startet der Helfer ihn ohne Einmalwert neu und es kommt zu doppelten Starts.
        ServiceStatus? status = null;
        await WarteBisAsync(() =>
        {
            status = TryStatus();
            return status is { UpdatePhase: null, LastResult: { Success: true } letzte } && letzte.Version == paket.Version;
        }, TimeSpan.FromMinutes(3), () => $"{wer}: Der Update-Dienst hat das Update auf {paket.Version} nicht abgeschlossen (Phase: {status?.UpdatePhase}, Ergebnis: {status?.LastResult}).");
    }

    /// <summary>Wartet, bis die übernommene Konfiguration dieses PCs das erste Alarm-Profil mit diesem Text enthält.</summary>
    public static Task WarteAufProfilTextAsync(string text, TimeSpan frist, string wer) =>
        WarteBisAsync(() => LiesConfig()?.AlarmProfiles.FirstOrDefault()?.Text == text, frist,
            () => $"{wer}: Die Konfiguration mit dem Profiltext „{text}“ ist nach {frist} nicht angekommen (Stand: {LiesEinstellungen()?.AppliedConfigVersion}, Text: {LiesConfig()?.AlarmProfiles.FirstOrDefault()?.Text}).");

    // ------------------------------------------------------------------ Update-Dienst

    public static async Task<ServiceStatus> DienstStatusAsync()
    {
        // Der Dienst startet nach Updates neu und trennt dabei laufende Verbindungen; ein abgebrochener Aufruf wird wiederholt.
        ServiceStatus? status = null;
        for (var versuch = 1; versuch <= 4 && status is null; versuch++)
        {
            try
            {
                status = await new UpdateServiceClient().GetStatusAsync();
            }
            catch (IOException) when (versuch < 4)
            {
            }

            if (status is null && versuch < 4)
            {
                await Task.Delay(TimeSpan.FromSeconds(5));
            }
        }

        Assert.True(status is not null, "Der Update-Dienst antwortet nicht auf „Status“.");
        return status!;
    }

    internal static ServiceStatus? TryStatus()
    {
        try
        {
            return new UpdateServiceClient().GetStatusAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Wartet auf das Ende eines gescheiterten Updates: Der Dienst meldet den Fehlschlag der Version, das Journal ist abgeräumt
    /// (<c>UpdatePhase</c> leer) und der alte Stand läuft wieder (Registry-Eintrag, Programmdateien, Dienst, Agent).
    /// </summary>
    public static async Task<ServiceStatus> WarteAufRueckwegAsync(string fehlerVersion, string alteVersion, string wer)
    {
        ServiceStatus? status = null;
        await WarteBisAsync(() =>
        {
            status = TryStatus();
            return status is { UpdatePhase: null, LastResult: { Success: false } letzte } && letzte.Version == fehlerVersion;
        }, EigenesUpdate, () => $"{wer}: Der Rückweg von {fehlerVersion} ist nach {EigenesUpdate} nicht abgeschlossen (Dienst: {DienstZustand()}, Phase: {status?.UpdatePhase}, Ergebnis: {status?.LastResult}).");
        await WarteBisAsync(() => Prozess.LaeuftInEigenerSitzung(AgentProzess), TimeSpan.FromMinutes(3), $"{wer}: Nach dem Rückweg läuft kein Agent in der Sitzung des Tests.");
        Assert.Equal(alteVersion, InstallierteVersion());
        Assert.Equal(alteVersion, AgentDateiVersion());
        Assert.Equal(alteVersion, status!.InstalledVersion);
        Assert.Contains(fehlerVersion, status.FailedVersions);
        Assert.Equal("Running", DienstZustand());
        return status;
    }

    /// <summary>Die höchste angenommene Freigabe dieses PCs (Epoche, Nummer) laut Dienst.</summary>
    public static (long Epoche, long Nummer) FreigabeStand(ServiceStatus status) => (status.ApprovalEpoch, status.ApprovalNumber);

    /// <summary>Die Freigabe, die dieser Agent zuletzt angenommen hat (Umschlag aus seinem Datenordner), als Vorlage für Wiederholungsangriffe.</summary>
    public static byte[] LiesGeltendeFreigabe()
    {
        var datei = Path.Combine(HaelpMi.Core.Storage.AppPaths.RootFolder, "update", "approval.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(datei));
        var feld = doc.RootElement.TryGetProperty("Envelope", out var gross) ? gross : doc.RootElement.GetProperty("envelope");
        return Convert.FromBase64String(feld.GetString()!);
    }

    /// <summary>Letzte Zeilen des Audit-Protokolls des Dienstes (nur für SYSTEM und Administratoren lesbar; der Runner ist erhöht).</summary>
    public static string DienstAudit(int zeilen = 40)
    {
        // Direkt lesen statt per PowerShell, dessen Start auf den Test-VMs unter Last mehr als 60 s brauchte.
        var datei = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HaelpMi-Update", "audit.log");
        if (!File.Exists(datei))
        {
            return "audit.log fehlt";
        }

        using var strom = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var leser = new StreamReader(strom, System.Text.Encoding.UTF8);
        var alle = new Queue<string>();
        while (leser.ReadLine() is { } zeile)
        {
            alle.Enqueue(zeile);
            if (alle.Count > zeilen)
            {
                alle.Dequeue();
            }
        }

        return string.Join(Environment.NewLine, alle);
    }

    /// <summary>Eine Verbindung, die ein Angreifer ohne den Agent aufbaut: nur Rahmen, wie sie auf der Pipe vorgesehen sind (oder nicht).</summary>
    public static async Task<NamedPipeClientStream> OeffnePipeAsync(string server = ".")
    {
        var pipe = new NamedPipeClientStream(server, HaelpMi.Core.Models.AppConstants.UpdateServiceIpcPipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(10_000);
        return pipe;
    }

    // ------------------------------------------------------------------ Hilfen für Aus- und Einschalten (T50, T52)

    /// <summary>Simuliert „PC aus“ für den Update-Weg: Agent und Update-Dienst werden beendet, der PC bleibt als Gerät im Netz stumm.</summary>
    public static void SchalteAus()
    {
        Prozess.Beenden(AgentProzess);
        Prozess.Ausfuehren("sc.exe", "stop HaelpMiUpdateService", TimeSpan.FromSeconds(60));
        var frist = DateTime.UtcNow.AddSeconds(30);
        while (DienstZustand() == "Running" && DateTime.UtcNow < frist)
        {
            Thread.Sleep(1000);
        }

        Assert.NotEqual("Running", DienstZustand());
    }

    public static async Task SchalteEinAsync(string geraet)
    {
        StelleDienstSicher(geraet.ToUpperInvariant());
        await StarteAgentAsync();
    }

    // ------------------------------------------------------------------ T64

    /// <summary>T64 vorher: C steht nach dem Auto-Update auf der Zielversion, der Agent läuft; der Deinstaller bekommt also einen aktualisierten PC.</summary>
    public static async Task PruefeVorDeinstallationNachUpdateAsync()
    {
        var ziel = (await Rendezvous.WaitForAsync("t52-ziel", ZweiGeraete.GegenseiteTimeout)).Trim();
        Assert.Equal(ziel, InstallierteVersion());
        Assert.True(Prozess.LaeuftInEigenerSitzung(AgentProzess), "T64: Der Agent läuft vor der Deinstallation nicht.");
        Assert.Equal("Running", DienstZustand());
    }

    /// <summary>T64 nachher: Update-Dienst, Aufgabe zum Fortsetzen, Programme und Prozesse sind weg, auch die des Update-Weges.</summary>
    public static void PruefeNachDeinstallationNachUpdate()
    {
        Assert.Equal("fehlt", DienstZustand());
        var aufgabe = Prozess.Ausfuehren("schtasks.exe", "/Query /TN \"HaelpMiUpdateResume\"");
        Assert.True(aufgabe.ExitCode != 0, "T64: Die Aufgabe „HaelpMiUpdateResume“ existiert nach der Deinstallation noch.");
        Assert.False(Directory.Exists(E2EUmgebung.ProgrammOrdner) && Directory.EnumerateFiles(E2EUmgebung.ProgrammOrdner, "HaelpMi.*.exe").Any(),
            $"T64: Im Programmordner {E2EUmgebung.ProgrammOrdner} liegen nach der Deinstallation noch Programmdateien.");
        foreach (var name in new[] { "HaelpMi.Agent", "HaelpMi.Config", "HaelpMi.UpdateService" })
        {
            Assert.False(Prozess.LaeuftInEigenerSitzung(name) || System.Diagnostics.Process.GetProcessesByName(name).Length > 0,
                $"T64: Der Prozess {name} läuft nach der Deinstallation noch.");
        }
    }

    // ------------------------------------------------------------------ B und C

    /// <summary>Fotos auf B und C nach dem automatischen Update: Ende-Meldung, „Über HälpMi“ mit Gerätename. Kein Testergebnis.</summary>
    private static async Task FotosNachUpdateAsync(string geraet)
    {
        try
        {
            using var app = new HaelpMiApp();
            await BeobachteToastAsync(app, UpdateToastModel.TextFor(UpdateToastKind.Done), $"{geraet}-toast-ende", TimeSpan.FromMinutes(6));
            await WarteAufAgentAsync(TimeSpan.FromMinutes(2));
            await Tray.KontextmenueAsync(app.Automation, "Über HälpMi");
            var ueber = app.WarteAuf(() => app.FindeFenster(AgentProzess, "Über HälpMi", null), "Fenster „Über HälpMi“", TimeSpan.FromSeconds(30));
            Bildschirmfotos.Fenster(ueber, $"{geraet}-ueber-haelpmi");
            Element(ueber, "CloseButton").AsButton().Invoke();
        }
        catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException or IOException or TimeoutException or Xunit.Sdk.XunitException)
        {
            Console.WriteLine($"Fotos nach Update {geraet}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Kurzhilfe des ersten Zustandssymbols: nur überfahren, nicht klicken (ein Klick kann ein Lösungsfenster öffnen). Kein Testergebnis.</summary>
    private static void FotoZustandsTooltip(DashboardSeite seite, string name)
    {
        try
        {
            var symbol = seite.Fenster.FindAllDescendants()
                .FirstOrDefault(e => e.Properties.AutomationId.ValueOrDefault?.StartsWith("UpdateStateButton_", StringComparison.Ordinal) == true);
            if (symbol is null)
            {
                Console.WriteLine($"Foto {name}: kein Zustandssymbol sichtbar.");
                return;
            }

            seite.Fenster.SetForeground();
            var r = symbol.BoundingRectangle;
            Mouse.MoveTo(new System.Drawing.Point(r.Left + (r.Width / 2), r.Top + (r.Height / 2)));
            Thread.Sleep(TimeSpan.FromSeconds(2));
            Bildschirmfotos.Bildschirm(name);
            Mouse.MoveTo(new System.Drawing.Point(0, 0));
        }
        catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Console.WriteLine($"Foto {name}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Reiter in der Mindestbreite des Dashboards (860), danach wieder maximiert. Kein Testergebnis.</summary>
    private static void FotoSchmalesFenster(DashboardSeite seite, string name)
    {
        try
        {
            var fenster = seite.Fenster.Patterns.Window.PatternOrDefault;
            fenster?.SetWindowVisualState(FlaUI.Core.Definitions.WindowVisualState.Normal);
            Thread.Sleep(500);
            seite.Fenster.Patterns.Transform.PatternOrDefault?.Resize(860, 720);
            Bildschirmfotos.Fenster(seite.Fenster, name);
            fenster?.SetWindowVisualState(FlaUI.Core.Definitions.WindowVisualState.Maximized);
        }
        catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Console.WriteLine($"Foto {name}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Foto des Reiters „Updates“ auf dem Admin-Gerät in seinem aktuellen Zustand (z. B. „wird installiert“, „Fehler“). Kein Testergebnis.</summary>
    internal static async Task FotoUpdatesReiterAsync(string name)
    {
        try
        {
            using var app = new HaelpMiApp();
            var seite = OeffneUpdates(app);
            await Task.Delay(TimeSpan.FromSeconds(2));
            Bildschirmfotos.Fenster(seite.Fenster, name);
            FotoZustandsTooltip(seite, name + "-bildschirm-tooltip");
        }
        catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException or IOException or TimeoutException or Xunit.Sdk.XunitException)
        {
            Console.WriteLine($"Foto {name}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>B und C: Kein Handgriff, nur Warten, bis die neue Version da ist; dann stimmen Dienst, Agent und Signal.</summary>
    public static async Task WarteAufAutomatischesUpdateAsync(string geraet, string zielVersionMarke)
    {
        StelleDienstSicher(geraet.ToUpperInvariant());
        // C ist seit T19 still: ohne laufenden Agent kommt weder die Freigabe an noch holt er das Paket.
        if (!Prozess.LaeuftInEigenerSitzung(AgentProzess))
        {
            await StarteAgentAsync();
        }

        Rendezvous.Signal($"{Praefix}-{geraet}-id", EigeneDeviceId().ToString());
        var ziel = (await Rendezvous.WaitForAsync(zielVersionMarke, TimeSpan.FromMinutes(25))).Trim();
        // Fotos und Toast-Beobachtung (nur Handtest): kein Testergebnis, ein Fehler hier bricht den Lauf nicht ab.
        try
        {
            using var app = new HaelpMiApp();
            var fertig = false;
            var beginn = BeobachteToastAsync(app, UpdateToastModel.TextFor(UpdateToastKind.Starting), $"{geraet}-toast-beginn", Verteilung, () => fertig);
            await WarteAufVersionAsync(ziel, Verteilung, geraet.ToUpperInvariant());
            fertig = true;
            await beginn;
        }
        catch (Exception ex) when (ex is FlaUI.Core.Exceptions.FlaUIException or System.Runtime.InteropServices.COMException or InvalidOperationException or IOException)
        {
            Console.WriteLine($"Foto/Toast {geraet}: {ex.GetType().Name}: {ex.Message}");
            await WarteAufVersionAsync(ziel, Verteilung, geraet.ToUpperInvariant());
        }

        await FotosNachUpdateAsync(geraet);
        Rendezvous.Signal($"{Praefix}-{geraet}-aktuell", ziel);
    }
}
