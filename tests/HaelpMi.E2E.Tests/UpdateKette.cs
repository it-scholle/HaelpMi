using System.Text.Json;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using HaelpMi.Core.UpdateArea;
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

    private static readonly TimeSpan Frist = TimeSpan.FromSeconds(30);

    /// <summary>Installation, Selbsttest und Neustart von Agent und Dienst auf dem Admin-PC.</summary>
    public static readonly TimeSpan EigenesUpdate = TimeSpan.FromMinutes(12);

    /// <summary>Bis die Welle B und C erreicht (erste Welle ein PC, dann der Rest, mit Wartezeiten des Orchestrators).</summary>
    public static readonly TimeSpan Verteilung = TimeSpan.FromMinutes(30);

    public sealed record Paket(string Name, string Version, string Exe, string Manifest);

    /// <summary>false, wenn der Lauf keine Pakete hat (produkt_ref: Altstände kennen die Test-Anbieterschlüssel nicht).</summary>
    public static bool Moeglich => E2EUmgebung.ProduktRef is null;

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
    public static string DienstZustand() =>
        Prozess.PowerShell("$d = Get-Service HaelpMiUpdateService -ErrorAction SilentlyContinue; if ($null -eq $d) { 'fehlt' } else { $d.Status.ToString() }");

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
        await WarteBisAsync(() => InstallierteVersion() == version && AgentDateiVersion() == version, timeout,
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

    private static DashboardSeite OeffneUpdates(HaelpMiApp app)
    {
        var seite = DashboardSeite.Oeffne(app);
        seite.WaehleTab("Updates");
        return seite;
    }

    private static async Task<AutomationElement> WarteAufAufgabeAsync(DashboardSeite seite, string knopfText, TimeSpan timeout)
    {
        AutomationElement? knopf = null;
        await WarteBisAsync(() =>
        {
            knopf = seite.Fenster.FindFirstDescendant(c => c.ByAutomationId("TaskButton"));
            return knopf is not null && !knopf.IsOffscreen && knopf.Name == knopfText;
        }, timeout, () => $"Der Reiter „Updates“ zeigt den Knopf „{knopfText}“ nicht (jetzt: „{knopf?.Name}“, Aufgabe: „{seite.Element("TaskText").Name}“).");
        return knopf!;
    }

    /// <summary>Wählt im Windows-Dateidialog des Einlese-Fensters eine Datei: Pfad eintippen, Eingabe.</summary>
    private static async Task WaehleDateiAsync(HaelpMiApp app, Window fenster, string knopfId, string pfad)
    {
        Element(fenster, knopfId).AsButton().Invoke();
        var dialog = app.WarteAuf(() => app.FindeDialog(KonfigProzess), "Dateiauswahl des Einlese-Fensters", Frist);
        dialog.SetForeground();
        await Task.Delay(500);
        Keyboard.Type(pfad);
        Keyboard.Press(VirtualKeyShort.ENTER);
        await WarteBisAsync(() => app.FindeDialog(KonfigProzess) is null, Frist, $"Die Dateiauswahl schließt sich nach Eingabe von {pfad} nicht.");
    }

    /// <summary>„Update-Dateien einlesen“ im Reiter „Updates“ mit Programm- und Echtheitsdatei.</summary>
    public static async Task LiesPaketEinAsync(HaelpMiApp app, DashboardSeite seite, Paket paket, string erwartung = "")
    {
        (await WarteAufAufgabeAsync(seite, UpdateTexts.Get("Btn.Import"), TimeSpan.FromSeconds(90))).AsButton().Invoke();
        var fenster = app.WarteAuf(() => app.FindeFensterMitKind(KonfigProzess, "PrimaryButton", "CancelButton"), "Einlese-Fenster für Update-Dateien", Frist);
        await WaehleDateiAsync(app, fenster, "FilePanel_Import.File1", paket.Exe);
        await WaehleDateiAsync(app, fenster, "FilePanel_Import.File2", paket.Manifest);
        await WarteBisAsync(() => Element(fenster, "PrimaryButton").IsEnabled, TimeSpan.FromSeconds(60),
            () => $"„{UpdateTexts.Get("Btn.Import")}“ bleibt gesperrt, die Prüfung der Dateien meldet: {NameVon(fenster, "StatusText")}");
        Element(fenster, "PrimaryButton").AsButton().Invoke();
        await WarteBisAsync(() => app.FindeFensterMitKind(KonfigProzess, "PrimaryButton", "CancelButton") is null, TimeSpan.FromSeconds(60),
            () => $"Das Einlese-Fenster schließt sich nach dem Einlesen nicht, Meldung: {NameVon(fenster, "StatusText")}");
    }

    /// <summary>Knopf der Aufgabe („Nur diesen PC aktualisieren“, „Für alle PCs freigeben“) und die Bestätigung im Dialog.</summary>
    public static async Task GibFreiAsync(HaelpMiApp app, DashboardSeite seite, string knopfTextKey)
    {
        (await WarteAufAufgabeAsync(seite, UpdateTexts.Get(knopfTextKey), TimeSpan.FromSeconds(90))).AsButton().Invoke();
        var dialog = app.WarteAuf(() => app.FindeFensterMitKind(KonfigProzess, "UpdateDialogButton_ok"), $"Bestätigung „{UpdateTexts.Get(knopfTextKey)}“", Frist);
        Element(dialog, "UpdateDialogButton_ok").AsButton().Invoke();
    }

    /// <summary>
    /// A liest <paramref name="paket"/> ein, aktualisiert nur sich und gibt es danach für alle frei. Kehrt zurück, wenn A auf der neuen
    /// Version läuft und die Freigabe für alle gegeben ist.
    /// </summary>
    public static async Task AktualisiereUndGibFreiAsync(Paket paket)
    {
        using (var app = new HaelpMiApp())
        {
            await app.SchliesseSenderBannerAsync();
            var seite = OeffneUpdates(app);
            await LiesPaketEinAsync(app, seite, paket);
            await GibFreiAsync(app, seite, "Btn.ThisPc");
        }

        await WarteAufVersionAsync(paket.Version, EigenesUpdate, "A");
        await WarteAufAgentAsync(TimeSpan.FromMinutes(2));

        using (var app = new HaelpMiApp())
        {
            await app.SchliesseSenderBannerAsync();
            var seite = OeffneUpdates(app);
            await GibFreiAsync(app, seite, "Btn.All");
            await Task.Delay(TimeSpan.FromSeconds(3));
        }

        BeendeKonfiguration();
    }

    // ------------------------------------------------------------------ B und C

    /// <summary>B und C: Kein Handgriff, nur Warten, bis die neue Version da ist; dann stimmen Dienst, Agent und Signal.</summary>
    public static async Task WarteAufAutomatischesUpdateAsync(string geraet, string zielVersionMarke)
    {
        StelleDienstSicher(geraet.ToUpperInvariant());
        Rendezvous.Signal($"{Praefix}-{geraet}-id", EigeneDeviceId().ToString());
        var ziel = (await Rendezvous.WaitForAsync(zielVersionMarke, TimeSpan.FromMinutes(25))).Trim();
        await WarteAufVersionAsync(ziel, Verteilung, geraet.ToUpperInvariant());
        Rendezvous.Signal($"{Praefix}-{geraet}-aktuell", ziel);
    }
}
