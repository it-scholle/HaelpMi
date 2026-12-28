using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Dashboard-Aktionen über die Oberfläche, die T6 bis T9 nicht berühren (Inventar D3, D6 bis D9, D11, D13 bis D16, L2,
/// L3, docs/wissen/kundenaktionen-e2e.md). Arbeitet mit eigenem Profil und eigener Gruppe und löscht beide am Ende.
/// </summary>
internal static class Dashboardwege
{
    private const string ProfilName = "E2E-T35";
    private const string GruppenName = "E2E-T35-Gruppe";
    private const string Alarmtext = "E2E-T35 Alarmtext";

    /// <summary>A ist mit T35 und T36 fertig; erst dann ändert B Raum (T34) und Installation (T32).</summary>
    public const string MarkeAFertig = "t36-a-fertig";

    private static readonly TimeSpan SpeicherTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// T35: Alarmtext, Räume und Gruppen als Sender, Räume als Empfänger, Anzeige „Nutzer / Gerät / Beides“,
    /// „Empfängerliste übertragen“ mit „Abbrechen“ und „Auswahl übernehmen“, „Rückgängig“, Profil und Gruppe löschen.
    /// </summary>
    public static async Task ProfileUndGruppenAsync(string raumB)
    {
        using var app = new HaelpMiApp();
        await app.SchliesseSenderBannerAsync();
        var seite = DashboardSeite.Oeffne(app);

        seite.WaehleTab("Gruppen");
        var gruppe = await seite.NeueGruppeAsync();
        await seite.SetzeTextAsync("GroupNameBox", GruppenName, c => c.DeviceGroups.Any(g => g.Id == gruppe && g.Name == GruppenName), "GroupStatusText");

        seite.WaehleTab("Alarm-Profile");
        var profil = await seite.NeuesProfilAsync();
        await seite.SetzeTextAsync("ProfileNameBox", ProfilName, c => Profil(c, profil)?.Name == ProfilName);
        await seite.SetzeTextAsync("ProfileTextBox", Alarmtext, c => Profil(c, profil)?.Text == Alarmtext);

        // Raum A als Sender, Raum B als Empfänger. Raum-Einträge heißen „<Raum> (<Nummer>)“.
        var raumA = $"{E2EUmgebung.Raum} ({E2EUmgebung.Raumnummer})";
        await seite.KlickeListenEintragAsync("SenderRoomsList", n => n.StartsWith(raumA, StringComparison.Ordinal), $"Sender-Raum {raumA}",
            () => seite.HatListenEintraege("RecipientRoomsList"));
        await seite.KlickeListenEintragAsync("RecipientRoomsList", n => n.StartsWith(raumB + " (", StringComparison.Ordinal), $"Empfänger-Raum {raumB}",
            () => Zuordnungen(profil, EntityKind.Room).Any(r => r.Recipients.Any(e => e.Kind == EntityKind.Room)), wirkungPflicht: true);
        await WarteBisAsync(() => Zuordnungen(profil, EntityKind.Room).Any(r => r.Recipients.Any(e => e.Kind == EntityKind.Room)), SpeicherTimeout,
            "Raum A → Raum B ist nach dem Klick nicht in shared-config.json gespeichert.");

        // Gruppe als Sender, ein Nutzer (B) als Empfänger. Die Sender-Auswahl ist nur farblich markiert, für UIA unsichtbar.
        // Erkennbar ist sie an „Empfängerliste übertragen“: bedienbar nur, wenn der gewählte Sender Empfänger hat (Raum A
        // ja, die neue Gruppe nein).
        await WarteBisAsync(() => seite.Element("TransferRecipientsButton").IsEnabled, SpeicherTimeout,
            "Raum A mit Empfänger Raum B ist gewählt, aber „Empfängerliste übertragen“ bleibt gesperrt; die Wirkung des Gruppen-Klicks wäre nicht prüfbar.");
        await seite.KlickeListenEintragAsync("SenderGroupsList", n => n.Contains(GruppenName, StringComparison.Ordinal), $"Sender-Gruppe {GruppenName}",
            () => !seite.Element("TransferRecipientsButton").IsEnabled, wirkungPflicht: true);
        await seite.KlickeListenEintragAsync("RecipientUsersList", n => n.Contains($"({raumB})", StringComparison.Ordinal), "Empfänger B",
            () => Zuordnungen(profil, EntityKind.Group).Any(r => r.Recipients.Any(e => e.Kind == EntityKind.Device)), wirkungPflicht: true);
        await WarteBisAsync(() => Zuordnungen(profil, EntityKind.Group).Any(r => r.Recipients.Any(e => e.Kind == EntityKind.Device)), SpeicherTimeout,
            () => $"Gruppe → B ist nach dem Klick nicht in shared-config.json gespeichert. Zuordnungen: {ZuordnungenText(profil)}");

        await PruefeAnzeigeModiAsync(seite);

        // Raum A wieder als Sender. Gruppe und Raum A haben beide Empfänger, der Wechsel allein ist für UIA unsichtbar. Deshalb
        // zuerst ein Nutzer ohne Empfänger (sperrt „Empfängerliste übertragen“), dann Raum A (gibt den Knopf wieder frei).
        await seite.KlickeListenEintragAsync("SenderUsersList", _ => true, "Sender-Nutzer ohne Empfänger",
            () => !seite.Element("TransferRecipientsButton").IsEnabled, wirkungPflicht: true);
        await seite.KlickeListenEintragAsync("SenderRoomsList", n => n.StartsWith(raumA, StringComparison.Ordinal), $"Sender-Raum {raumA}",
            () => seite.Element("TransferRecipientsButton").IsEnabled, wirkungPflicht: true);

        // Übertragen-Modus mit Abbrechen: nichts ändert sich.
        var vorUebertragen = Zuordnungen(profil, EntityKind.Group).SelectMany(r => r.Recipients).ToList();
        seite.Element("TransferRecipientsButton").AsButton().Invoke();
        await WarteBisAsync(() => Sichtbar(seite, "TransferCancelButton"), TimeSpan.FromSeconds(5), "„Empfängerliste übertragen“ zeigt keinen Übertragen-Modus.");
        seite.Element("TransferCancelButton").AsButton().Invoke();
        await WarteBisAsync(() => Sichtbar(seite, "TransferRecipientsButton"), TimeSpan.FromSeconds(5), "„Abbrechen“ beendet den Übertragen-Modus nicht.");
        Assert.Equal(vorUebertragen, Zuordnungen(profil, EntityKind.Group).SelectMany(r => r.Recipients).ToList());

        // Übertragen auf die Gruppe: deren Empfänger werden die von Raum A (Raum B).
        seite.Element("TransferRecipientsButton").AsButton().Invoke();
        await WarteBisAsync(() => Sichtbar(seite, "TransferApplyButton"), TimeSpan.FromSeconds(5), "Übertragen-Modus erscheint nicht.");
        // Der Ziel-Klick schaltet nur die Markierung um, für UIA unsichtbar; ein zweiter Klick nähme ihn zurück. Deshalb kein
        // Wiederholen, sondern Klickpunkt und Listenzustand in der Fehlermeldung.
        var zielKlick = await seite.KlickeListenEintragAsync("SenderGroupsList", n => n.Contains(GruppenName, StringComparison.Ordinal),
            $"Ziel-Gruppe {GruppenName}");
        var vorUebernehmen = seite.Bedienelemente("SenderGroupsList");
        seite.Element("TransferApplyButton").AsButton().Invoke();
        await WarteBisAsync(() => Zuordnungen(profil, EntityKind.Group).Any(r => r.Recipients.Any(e => e.Kind == EntityKind.Room)), SpeicherTimeout,
            () => $"„Auswahl übernehmen“ überträgt die Empfänger von Raum A nicht auf die Gruppe (Status: „{seite.Statustext()}“). " +
                  $"Ziel-Klick: {zielKlick}. Vor „Auswahl übernehmen“: {vorUebernehmen}. Zuordnungen: {ZuordnungenText(profil)}");
        Assert.Contains("übertragen", seite.Statustext(), StringComparison.Ordinal);

        // Rückgängig nimmt die Übertragung zurück.
        seite.Element("UndoProfileButton").AsButton().Invoke();
        await WarteBisAsync(() => Zuordnungen(profil, EntityKind.Group).SelectMany(r => r.Recipients).SequenceEqual(vorUebertragen), SpeicherTimeout,
            () => $"„Rückgängig“ stellt die Empfänger der Gruppe nicht wieder her (Status: „{seite.Statustext()}“).");

        // Löschen. „Rückgängig“ nach dem Löschen prüft T35 nicht: danach ist ein anderes Profil gewählt (Produktbefund im PR).
        await seite.WaehleProfilAsync(ProfilName);
        seite.Element("DeleteProfileIconButton").AsButton().Invoke();
        await BeantworteLoeschRueckfrageAsync(app, loeschen: false, foto: "t35-loeschrueckfrage-profil");
        Assert.Contains(LiesConfig()!.AlarmProfiles, p => p.Id == profil);
        seite.Element("DeleteProfileIconButton").AsButton().Invoke();
        await BeantworteLoeschRueckfrageAsync(app);
        await WarteBisAsync(() => LiesConfig()?.AlarmProfiles.Any(p => p.Id == profil) == false, SpeicherTimeout, "Profil wurde nicht gelöscht.");

        seite.WaehleTab("Gruppen");
        await seite.KlickeListenEintragAsync("GroupsList", n => n == GruppenName, $"Gruppe {GruppenName}",
            () => DashboardSeite.Wert(seite.Element("GroupNameBox")) == GruppenName);
        await WarteBisAsync(() => seite.Element("DeleteGroupButton").IsEnabled, TimeSpan.FromSeconds(30), "„Löschen“ wird für die Gruppe nicht bedienbar (Edit-Lock?).");
        seite.Element("DeleteGroupButton").AsButton().Invoke();
        await BeantworteLoeschRueckfrageAsync(app);
        await WarteBisAsync(() => LiesConfig()?.DeviceGroups.Any(g => g.Id == gruppe) == false, SpeicherTimeout, "Gruppe wurde nicht gelöscht.");
        BeendeKonfiguration();
    }

    /// <summary>
    /// T66: Gruppe 1 ändern, danach Gruppe 2 und ein Alarm-Profil, dann bei Gruppe 1 „Rückgängig“: Nur Gruppe 1 geht zurück.
    /// Ebenso „Rückgängig“ beim Profil: Gruppe 2 bleibt geändert. Läuft nur auf A.
    /// </summary>
    public static async Task RueckgaengigNurGewaehlterEintragAsync()
    {
        const string alt1 = "E2E-T66-Eins";
        const string neu1 = "E2E-T66-Eins-neu";
        const string alt2 = "E2E-T66-Zwei";
        const string neu2 = "E2E-T66-Zwei-neu";
        const string altProfil = "E2E-T66-Profil";
        const string neuProfil = "E2E-T66-Profil-neu";

        using var app = new HaelpMiApp();
        await app.SchliesseSenderBannerAsync();
        var seite = DashboardSeite.Oeffne(app);

        seite.WaehleTab("Gruppen");
        var eins = await seite.NeueGruppeAsync();
        await SetzeGruppenNameAsync(seite, eins, alt1);
        var zwei = await seite.NeueGruppeAsync();
        await SetzeGruppenNameAsync(seite, zwei, alt2);
        seite.WaehleTab("Alarm-Profile");
        var profil = await seite.NeuesProfilAsync();
        await seite.SetzeTextAsync("ProfileNameBox", altProfil, c => Profil(c, profil)?.Name == altProfil);

        seite.WaehleTab("Gruppen");
        await WaehleGruppeAsync(seite, alt1);
        await SetzeGruppenNameAsync(seite, eins, neu1);
        await WaehleGruppeAsync(seite, alt2);
        await SetzeGruppenNameAsync(seite, zwei, neu2);
        seite.WaehleTab("Alarm-Profile");
        await seite.WaehleProfilAsync(altProfil);
        await seite.SetzeTextAsync("ProfileNameBox", neuProfil, c => Profil(c, profil)?.Name == neuProfil);

        seite.WaehleTab("Gruppen");
        await WaehleGruppeAsync(seite, neu1);
        seite.Element("UndoGroupButton").AsButton().Invoke();
        await WarteBisAsync(() => LiesGruppenName(eins) == alt1, SpeicherTimeout,
            () => $"„Rückgängig“ stellt den Namen der ersten Gruppe nicht wieder her (Status: „{seite.Statustext("GroupStatusText")}“).");
        Assert.Equal(neu2, LiesGruppenName(zwei));
        Assert.Equal(neuProfil, Profil(LiesConfig(), profil)?.Name);
        await PruefeFeldNachRueckgaengigAsync(seite, "GroupNameBox", alt1, () => LiesGruppenName(eins));

        seite.WaehleTab("Alarm-Profile");
        await seite.WaehleProfilAsync(neuProfil);
        seite.Element("UndoProfileButton").AsButton().Invoke();
        await WarteBisAsync(() => Profil(LiesConfig(), profil)?.Name == altProfil, SpeicherTimeout,
            () => $"„Rückgängig“ stellt den Profilnamen nicht wieder her (Status: „{seite.Statustext()}“).");
        Assert.Equal(alt1, LiesGruppenName(eins));
        Assert.Equal(neu2, LiesGruppenName(zwei));
        await PruefeFeldNachRueckgaengigAsync(seite, "ProfileNameBox", altProfil, () => Profil(LiesConfig(), profil)?.Name);

        // Aufräumen.
        await seite.WaehleProfilAsync(altProfil);
        seite.Element("DeleteProfileIconButton").AsButton().Invoke();
        await BeantworteLoeschRueckfrageAsync(app);
        await WarteBisAsync(() => LiesConfig()?.AlarmProfiles.Any(p => p.Id == profil) == false, SpeicherTimeout, "T66: Profil wurde nicht gelöscht.");
        seite.WaehleTab("Gruppen");
        foreach (var (id, name) in new[] { (eins, alt1), (zwei, neu2) })
        {
            await WaehleGruppeAsync(seite, name);
            seite.Element("DeleteGroupButton").AsButton().Invoke();
            await BeantworteLoeschRueckfrageAsync(app);
            await WarteBisAsync(() => LiesConfig()?.DeviceGroups.Any(g => g.Id == id) == false, SpeicherTimeout, "T66: Gruppe wurde nicht gelöscht.");
        }

        BeendeKonfiguration();
    }

    public static async Task RueckgaengigNachNeuanlageAsync()
    {
        using var app = new HaelpMiApp();
        await app.SchliesseSenderBannerAsync();
        var seite = DashboardSeite.Oeffne(app);

        seite.WaehleTab("Gruppen");
        var gruppe = await seite.NeueGruppeAsync();
        seite.Element("UndoGroupButton").AsButton().Invoke();
        await WarteBisAsync(() => LiesConfig()?.DeviceGroups.Any(g => g.Id == gruppe) == false, SpeicherTimeout,
            () => $"„Rückgängig“ entfernt die neue Gruppe nicht (Status: „{seite.Statustext("GroupStatusText")}“).");
        await WarteBisAsync(() => !seite.Element("GroupNameBox").IsEnabled, TimeSpan.FromSeconds(10),
            "Nach dem Rückgängig bleibt das Formular der entfernten Gruppe bearbeitbar.");

        seite.WaehleTab("Alarm-Profile");
        var profil = await seite.NeuesProfilAsync();
        seite.Element("UndoProfileButton").AsButton().Invoke();
        await WarteBisAsync(() => LiesConfig()?.AlarmProfiles.Any(p => p.Id == profil) == false, SpeicherTimeout,
            () => $"„Rückgängig“ entfernt das neue Profil nicht (Status: „{seite.Statustext()}“).");
        // Ohne verbliebenes Profil bleibt das Formular gesperrt, sonst wird der Nachrücker nach seiner eigenen Sperre bearbeitbar.
        var nachruecker = LiesConfig()!.AlarmProfiles.Count > 0;
        await WarteBisAsync(() => seite.Element("ProfileNameBox").IsEnabled == nachruecker
                && DashboardSeite.Wert(seite.Element("ProfileNameBox")) != "Neues Profil", TimeSpan.FromSeconds(30),
            () => $"Das Formular passt nach dem Rückgängig nicht zum Stand (Status: „{seite.Statustext()}“).");

        BeendeKonfiguration();
    }

    /// <summary>Das Feld zeigt den zurückgesetzten Stand, und Betreten und Verlassen speichert nichts Altes.</summary>
    private static async Task PruefeFeldNachRueckgaengigAsync(DashboardSeite seite, string feldId, string erwartet, Func<string?> gespeichert)
    {
        await WarteBisAsync(() => DashboardSeite.Wert(seite.Element(feldId)) == erwartet, TimeSpan.FromSeconds(10),
            () => $"{feldId} zeigt nach „Rückgängig“ '{DashboardSeite.Wert(seite.Element(feldId))}' statt '{erwartet}'.");
        seite.Element(feldId).Focus();
        Thread.Sleep(200);
        Keyboard.Type(VirtualKeyShort.TAB);
        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.Equal(erwartet, gespeichert());
    }

    private static string? LiesGruppenName(Guid id) => LiesConfig()?.DeviceGroups.FirstOrDefault(g => g.Id == id)?.Name;

    private static Task SetzeGruppenNameAsync(DashboardSeite seite, Guid gruppe, string name) =>
        seite.SetzeTextAsync("GroupNameBox", name, c => c.DeviceGroups.Any(g => g.Id == gruppe && g.Name == name), "GroupStatusText");

    private static async Task WaehleGruppeAsync(DashboardSeite seite, string name)
    {
        await seite.KlickeListenEintragAsync("GroupsList", n => n == name, $"Gruppe {name}",
            () => DashboardSeite.Wert(seite.Element("GroupNameBox")) == name, wirkungPflicht: true);
        await WarteBisAsync(() => seite.Element("GroupNameBox").IsEnabled, TimeSpan.FromSeconds(30), $"Gruppe {name} wird nicht bearbeitbar (Edit-Lock?).");
    }

    private static async Task PruefeAnzeigeModiAsync(DashboardSeite seite)
    {
        var rechner = Environment.MachineName;
        seite.Element("UserLabelModeDeviceButton").AsButton().Invoke();
        await WarteBisAsync(() => seite.ListenNamen("SenderUsersList").Any(n => n.StartsWith(rechner + " (", StringComparison.OrdinalIgnoreCase)),
            TimeSpan.FromSeconds(5), () => $"Anzeige „Gerät“ zeigt keinen Rechnernamen: {string.Join(" | ", seite.ListenNamen("SenderUsersList"))}");
        seite.Element("UserLabelModeBothButton").AsButton().Invoke();
        await WarteBisAsync(() => seite.ListenNamen("SenderUsersList").Any(n => n.Contains(" / " + rechner + " (", StringComparison.OrdinalIgnoreCase)),
            TimeSpan.FromSeconds(5), () => $"Anzeige „Beides“ zeigt nicht „Nutzer / Rechner“: {string.Join(" | ", seite.ListenNamen("SenderUsersList"))}");
        seite.Element("UserLabelModeUserButton").AsButton().Invoke();
        await WarteBisAsync(() => !seite.ListenNamen("SenderUsersList").Any(n => n.Contains(" / ", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(5), "Anzeige „Nutzer“ zeigt weiter „Nutzer / Rechner“.");
    }

    /// <summary>
    /// T36: Reiter „Geräte / Lizenz“: Notiz zu B (bleibt lokal), „User-Installer exportieren“ mit Hinweis und „Ordner
    /// öffnen“, „Lizenz einspielen“ im Reiter mit ungültigem Schlüssel („Abbrechen“) und gültigem.
    /// </summary>
    public static async Task GeraeteReiterAsync(Guid b)
    {
        using var app = new HaelpMiApp();
        var seite = DashboardSeite.Oeffne(app);
        seite.WaehleTabPerId("DevicesTabItem");

        // Notiz: Speichern beim Verlassen, nur lokal in devices.json.
        const string notiz = "E2E-T36 Notiz";
        var feld = ZeilenElement(seite, b, e => e.Properties.ControlType.ValueOrDefault == ControlType.Edit, "Notizfeld");
        feld.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(notiz);
        Keyboard.Type(VirtualKeyShort.TAB);
        await WarteBisAsync(() => LiesGeraete().FirstOrDefault(d => d.DeviceId == b)?.Note == notiz, SpeicherTimeout, "Notiz zu B wurde nicht gespeichert.");

        // Export: Hinweis mit Dateiname, Datei im Downloads-Ordner, „Ordner öffnen“ öffnet den Explorer.
        var downloads = HaelpMi.Core.Interop.KnownFolders.GetDownloadsFolder();
        var vorher = Directory.Exists(downloads) ? Directory.GetFiles(downloads, "*.exe").ToHashSet() : new HashSet<string>();
        seite.Element("ExportUserInstallerButton").AsButton().Invoke();
        Window? hinweis = null;
        await WarteBisAsync(() => (hinweis = app.FindeFensterMitKind(KonfigProzess, "OpenFolderButton")) is not null, TimeSpan.FromSeconds(60),
            () => $"Kein Hinweis „User-Installer exportiert“ (Status: „{SichtbarerText(seite.Fenster, "ExportStatusText")}“).");
        var neu = Directory.GetFiles(downloads, "*.exe").Where(f => !vorher.Contains(f)).ToList();
        Assert.True(neu.Count == 1 && new FileInfo(neu[0]).Length > 0, $"Export legte {neu.Count} neue .exe in {downloads} ab.");
        var explorerVorher = ExplorerFenster(app);
        Element(hinweis!, "OpenFolderButton").AsButton().Invoke();
        await WarteBisAsync(() => ExplorerFenster(app) > explorerVorher, TimeSpan.FromSeconds(15), "„Ordner öffnen“ öffnet kein Explorer-Fenster.");
        SchliesseExplorer(app);
        File.Delete(neu[0]);

        // Lizenz im Reiter: erst ein ungültiger Schlüssel (Meldung, „Abbrechen“), dann der gültige.
        Element(seite.Fenster, "ImportLicenseFromDevicesTabButton").AsButton().Invoke();
        var schluessel = await WarteAufElementAsync(app, "KeyTextBox", "Der Dialog „Lizenz einspielen“ öffnet sich nicht.");
        schluessel.AsTextBox().Text = "kein Lizenzschlüssel";
        (app.FindeElement(KonfigProzess, "ImportButton") ?? throw new InvalidOperationException("Knopf „Einspielen“ fehlt.")).AsButton().Invoke();
        await WarteBisAsync(() => FehlerOderMeldung(app).Contains("nicht als Lizenzschlüssel erkannt", StringComparison.Ordinal), TimeSpan.FromSeconds(10),
            () => $"Ungültiger Schlüssel: keine Meldung „nicht als Lizenzschlüssel erkannt“ (sichtbar: „{FehlerOderMeldung(app)}“).");
        if (app.FindeDialogUeberall(KonfigProzess) is { } meldung)
        {
            BestaetigeDialog(meldung);
        }

        (app.FindeElement(KonfigProzess, "CancelButton") ?? throw new InvalidOperationException("Knopf „Abbrechen“ fehlt.")).AsButton().Invoke();
        await WarteBisAsync(() => app.FindeElement(KonfigProzess, "KeyTextBox") is null, TimeSpan.FromSeconds(10), "„Abbrechen“ schließt „Lizenz einspielen“ nicht.");
        Assert.Equal(LicenseStatus.Valid, Lizenz.Status().Status);

        Element(seite.Fenster, "ImportLicenseFromDevicesTabButton").AsButton().Invoke();
        schluessel = await WarteAufElementAsync(app, "KeyTextBox", "Der Dialog „Lizenz einspielen“ öffnet sich beim zweiten Mal nicht.");
        schluessel.AsTextBox().Text = Lizenz.Schluesseltext(Lizenz.Gueltig);
        (app.FindeElement(KonfigProzess, "ImportButton") ?? throw new InvalidOperationException("Knopf „Einspielen“ fehlt.")).AsButton().Invoke();
        AutomationElement? bestaetigung = null;
        await WarteBisAsync(() => (bestaetigung = app.FindeDialogUeberall(KonfigProzess)) is not null, TimeSpan.FromSeconds(10),
            () => $"Keine Bestätigung nach „Einspielen“ (Fehlertext: „{FehlerOderMeldung(app)}“).");
        BestaetigeDialog(bestaetigung!);
        Assert.Equal(LicenseStatus.Valid, Lizenz.Status().Status);
        BeendeKonfiguration();
    }

    /// <summary>
    /// T39: Das schon vergebene Kürzel im Tastenkürzel-Feld noch einmal drücken. Es darf keinen Alarm auslösen und bleibt
    /// eingetragen; nach der Eingabe (das Feld verlässt sich selbst) und nach dem Ende des Dashboards (mit dem Fokus im Feld) löst es wieder
    /// aus. Einziger Empfänger ist A selbst und zählt beim Versand nicht: Ein Alarm zeigt nur auf A das Banner „Kein Empfänger
    /// eingestellt!“ (rund 30 s später den Wartungshinweis) und stört kein anderes Gerät.
    /// </summary>
    public static async Task EigenesKuerzelErneutEingebenAsync()
    {
        const string name = "E2E-T39";
        var kuerzel = new HotkeyDefinition(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0xDC);
        Func<string, bool> diesesGeraet = n => n.Contains("dieses Gerät", StringComparison.Ordinal);

        using var app = new HaelpMiApp();
        await app.SchliesseSenderBannerAsync();
        var seite = DashboardSeite.Oeffne(app);
        seite.WaehleTab("Alarm-Profile");
        var profil = await seite.NeuesProfilAsync();
        await seite.SetzeTextAsync("ProfileNameBox", name, c => Profil(c, profil)?.Name == name);

        var bestanden = false;
        try
        {
            await seite.SetzeHotkeyAsync(kuerzel, c => Profil(c, profil)?.Hotkey == kuerzel);
            await seite.KlickeListenEintragAsync("SenderUsersList", diesesGeraet, "Sender A", () => seite.HatListenEintraege("RecipientUsersList"));
            await seite.KlickeListenEintragAsync("RecipientUsersList", diesesGeraet, "Empfänger A",
                () => Zuordnungen(profil, EntityKind.Device).Count > 0, wirkungPflicht: true);

            // Vorprobe: Ohne wirksames Kürzel wäre „kein Alarm“ im Feld kein Nachweis.
            await Task.Delay(1000);
            DrueckeHotkey(kuerzel);
            app.ErwarteBanner("T39 Vorprobe, Fokus außerhalb des Felds");
            await app.SchliesseSenderBannerAsync();

            var feld = seite.Element("ProfileHotkeyBox");
            seite.Fenster.SetForeground();
            feld.Click();
            await Task.Delay(1000);
            DrueckeHotkey(kuerzel);
            await WarteKeinFensterAsync(app.FindeSenderBanner, TimeSpan.FromSeconds(5),
                "[T39A] Das eigene Kürzel im Tastenkürzel-Feld löst den Alarm aus, statt nur eingetragen zu werden.");
            Assert.Equal(kuerzel.Format(), DashboardSeite.Wert(feld));
            Assert.Equal(kuerzel, Profil(LiesConfig(), profil)?.Hotkey);

            // Das Feld zeigte das Kürzel schon vorher. Dass die Tasten ankommen, belegt erst der Wechsel hin und zurück.
            var anderes = new HotkeyDefinition(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, 0x77);
            await seite.SetzeHotkeyAsync(anderes, c => Profil(c, profil)?.Hotkey == anderes);
            await seite.SetzeHotkeyAsync(kuerzel, c => Profil(c, profil)?.Hotkey == kuerzel);

            // Ohne Klick woanders hin: Das Feld hat den Eingabemodus selbst verlassen.
            await Task.Delay(1000);
            DrueckeHotkey(kuerzel);
            app.ErwarteBanner("T39 nach der Eingabe, ohne das Tastenkürzel-Feld von Hand zu verlassen");
            await app.SchliesseSenderBannerAsync();

            seite.Fenster.SetForeground();
            feld.Click();
            await Task.Delay(1000);
            BeendeKonfiguration();
            await Task.Delay(1000);
            DrueckeHotkey(kuerzel);
            app.ErwarteBanner("T39 nach dem Ende des Dashboards mit Fokus im Tastenkürzel-Feld");
            bestanden = true;
        }
        finally
        {
            try
            {
                await app.SchliesseSenderBannerAsync();
                seite = DashboardSeite.Oeffne(app);
                seite.WaehleTab("Alarm-Profile");
                await seite.WaehleProfilAsync(name);
                seite.Element("DeleteProfileIconButton").AsButton().Invoke();
                await BeantworteLoeschRueckfrageAsync(app);
                await WarteBisAsync(() => LiesConfig()?.AlarmProfiles.Any(p => p.Id == profil) == false, SpeicherTimeout, "T39: Profil wurde nicht gelöscht.");
                BeendeKonfiguration();
            }
            // Ein Fehler beim Aufräumen darf die eigentliche Meldung samt Marke nicht verdecken.
            catch (Exception ex) when (!bestanden)
            {
                Console.WriteLine($"T39 aufräumen: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// T37 auf A: C als deinstalliert markieren, Markierung aufheben, erneut markieren (C deinstalliert sich über den
    /// Hinweis), danach C endgültig löschen. Gegenstück: <see cref="GeraetEntferntAufCAsync"/>.
    /// </summary>
    public static async Task GeraetEntfernenAufAAsync()
    {
        var c = await DeviceIdDerGegenseiteAsync("c");
        Rendezvous.Signal("t37-a-bereit");
        await Rendezvous.WaitForAsync("t37-c-bereit", GegenseiteTimeout);
        await WarteAufGeraetAsync(c, DiscoveryTimeout);

        using var app = new HaelpMiApp();
        var seite = DashboardSeite.Oeffne(app);
        seite.WaehleTabPerId("DevicesTabItem");

        await KlickeZeilenKnopfAsync(seite, c, "Als deinstalliert markieren");
        await WarteBisAsync(() => LiesGeraete().FirstOrDefault(d => d.DeviceId == c)?.Removed == true, SpeicherTimeout, "C ist nach dem Klick nicht als deinstalliert markiert.");
        await WarteAufSigniertenStatusAsync(c, s => s.Removed, "C als deinstalliert markiert");
        Rendezvous.Signal("t37-markiert");
        await Rendezvous.WaitForAsync("t37-c-hinweis-da", ZweiGeraete.SchrittTimeout);

        await KlickeZeilenKnopfAsync(seite, c, "Als deinstalliert markieren");
        await WarteBisAsync(() => LiesGeraete().FirstOrDefault(d => d.DeviceId == c)?.Removed == false, SpeicherTimeout, "Markierung von C lässt sich nicht aufheben.");
        await WarteAufSigniertenStatusAsync(c, s => !s.Removed, "Markierung von C aufgehoben");
        Rendezvous.Signal("t37-aufgehoben");
        await Rendezvous.WaitForAsync("t37-c-hinweis-weg", ZweiGeraete.SchrittTimeout);

        await KlickeZeilenKnopfAsync(seite, c, "Als deinstalliert markieren");
        Rendezvous.Signal("t37-markiert-2");
        await Rendezvous.WaitForAsync("t37-c-deinstalliert", TimeSpan.FromMinutes(10));

        await KlickeZeilenKnopfAsync(seite, c, "Gerät löschen");
        await BeantworteLoeschRueckfrageAsync(app);
        await WarteBisAsync(() => LiesGeraete().All(d => d.DeviceId != c), SpeicherTimeout, "C steht nach „Gerät löschen“ noch in devices.json.");
        await WarteAufSigniertenStatusAsync(c, s => s.DeletedAtUtc is not null, "C gelöscht");
        // #351: „Gerät löschen“ steht im signierten Protokoll von Zulassen und Sperren.
        var eintrag = LiesConfig()?.DeviceApprovalLog.Entries.LastOrDefault(e => e.DeviceId == c);
        Assert.True(eintrag is { Action: DeviceApprovalAction.Delete }, $"Das Protokoll enthält keinen Eintrag „Delete“ für C (letzter Eintrag: {eintrag?.Action.ToString() ?? "keiner"}).");
        BeendeKonfiguration();
    }

    /// <summary>T37 auf C: Hinweis „Jetzt deinstallieren“ erscheint und verschwindet mit der Markierung; der Knopf startet den Deinstaller.</summary>
    public static async Task GeraetEntferntAufCAsync(Guid c)
    {
        // C ist seit T19 still (sonst spielte es in T6 bis T10 mit); A erreicht T37 erst gegen Ende der Suite.
        await Rendezvous.WaitForAsync("t37-a-bereit", TimeSpan.FromMinutes(90));
        await HaelpMiApp.StarteAgentAsync();
        Rendezvous.Signal("t37-c-bereit", c.ToString());
        using var app = new HaelpMiApp();

        await Rendezvous.WaitForAsync("t37-markiert", GegenseiteTimeout);
        var hinweis = app.WarteAuf(() => app.FindeToast("DeviceRemovedToastWindow"), "Hinweis „Jetzt deinstallieren“ nach der Markierung", TimeSpan.FromMinutes(2));
        Rendezvous.Signal("t37-c-hinweis-da");

        await Rendezvous.WaitForAsync("t37-aufgehoben", ZweiGeraete.SchrittTimeout);
        await WarteBisAsync(() => app.FindeToast("DeviceRemovedToastWindow") is null, TimeSpan.FromMinutes(2),
            "Hinweis „Jetzt deinstallieren“ bleibt nach dem Aufheben der Markierung stehen.");
        Rendezvous.Signal("t37-c-hinweis-weg");

        await Rendezvous.WaitForAsync("t37-markiert-2", ZweiGeraete.SchrittTimeout);
        hinweis = app.WarteAuf(() => app.FindeToast("DeviceRemovedToastWindow"), "Hinweis „Jetzt deinstallieren“ nach erneuter Markierung", TimeSpan.FromMinutes(2));
        // T64: Die Deinstallation trifft einen PC, der sich selbst aktualisiert hat, mit laufendem Agent und Update-Dienst.
        var nachUpdate = UpdateKette.Moeglich && Rendezvous.Existiert("t52-ziel");
        if (nachUpdate)
        {
            await UpdateKette.PruefeVorDeinstallationNachUpdateAsync();
        }

        Element(hinweis, "UninstallButton").AsButton().Invoke();
        await Installerwege.DeinstallierenLaeuftAsync("C", "t37", datenEntfernen: true);
        if (nachUpdate)
        {
            UpdateKette.PruefeNachDeinstallationNachUpdate();
        }

        Rendezvous.Signal("t37-c-deinstalliert");
    }

    private static async Task BeantworteLoeschRueckfrageAsync(HaelpMiApp app, bool loeschen = true, string? foto = null)
    {
        var knopfId = "UpdateDialogButton_" + (loeschen ? LoeschRueckfragen.LoeschenId : "cancel");
        Window? Rueckfrage() => app.FindeFensterMitKind(KonfigProzess, knopfId);
        await WarteBisAsync(() => Rueckfrage() is not null, TimeSpan.FromSeconds(10), "Die Rückfrage vor dem Löschen erscheint nicht.");
        if (foto is not null)
        {
            Bildschirmfotos.Fenster(Rueckfrage()!, foto);
        }

        Element(Rueckfrage()!, knopfId).AsButton().Invoke();
        await WarteBisAsync(() => Rueckfrage() is null, TimeSpan.FromSeconds(10), "Die Rückfrage vor dem Löschen schließt nicht.");
    }

    private static async Task KlickeZeilenKnopfAsync(DashboardSeite seite, Guid geraet, string name)
    {
        // Die Geräteliste baut sich neu auf, sobald das Dashboard einen weiteren PC bemerkt; dann fehlt die Zeile kurz.
        AutomationElement? gefunden = null;
        await WarteBisAsync(() =>
        {
            try
            {
                gefunden = ZeilenElement(seite, geraet,
                    e => e.Properties.ControlType.ValueOrDefault == ControlType.Button && e.Properties.Name.ValueOrDefault == name, $"Knopf „{name}“");
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }, TimeSpan.FromSeconds(20), $"Knopf „{name}“ in der Zeile von {geraet} nicht gefunden.");
        var knopf = gefunden!;
        await WarteBisAsync(() => knopf.IsEnabled, TimeSpan.FromSeconds(10), $"Knopf „{name}“ in der Zeile von {geraet} ist gesperrt.");
        seite.Fenster.SetForeground();
        knopf.AsButton().Invoke();
        await Task.Delay(500);
    }

    /// <summary>Element in der Zeile eines Geräts: gleiche Höhe wie dessen Schalter DeviceActiveToggle_&lt;Id&gt;.</summary>
    private static AutomationElement ZeilenElement(DashboardSeite seite, Guid geraet, Func<AutomationElement, bool> passt, string beschreibung)
    {
        var schalter = seite.Element($"DeviceActiveToggle_{geraet}");
        schalter.Patterns.ScrollItem.PatternOrDefault?.ScrollIntoView();
        var zeile = schalter.BoundingRectangle;
        var mitte = zeile.Top + (zeile.Height / 2);
        var treffer = seite.Element("DevicesList").FindAllDescendants()
            .Where(e => passt(e))
            .FirstOrDefault(e => Math.Abs(e.BoundingRectangle.Top + (e.BoundingRectangle.Height / 2) - mitte) <= Math.Max(20, zeile.Height));
        return treffer ?? throw new InvalidOperationException($"{beschreibung} in der Zeile von {geraet} nicht gefunden.");
    }

    private static List<RecipientAssignment> Zuordnungen(Guid profil, EntityKind senderArt) =>
        Profil(LiesConfig(), profil)?.RecipientAssignments.Where(r => r.Sender.Kind == senderArt).ToList() ?? [];

    private static string ZuordnungenText(Guid profil) =>
        string.Join("; ", (Profil(LiesConfig(), profil)?.RecipientAssignments ?? []).Select(r =>
            $"{r.Sender.Kind} → {string.Join(", ", r.Recipients.Select(e => e.Kind.ToString()))}"));

    private static AlarmProfile? Profil(SharedConfig? config, Guid id) => config?.AlarmProfiles.FirstOrDefault(p => p.Id == id);

    private static bool Sichtbar(DashboardSeite seite, string id)
    {
        var element = seite.Fenster.FindFirstDescendant(cf => cf.ByAutomationId(id));
        return element is not null && !element.IsOffscreen;
    }

    private static async Task<AutomationElement> WarteAufElementAsync(HaelpMiApp app, string id, string meldung)
    {
        AutomationElement? element = null;
        await WarteBisAsync(() => (element = app.FindeElement(KonfigProzess, id)) is not null, TimeSpan.FromSeconds(10), meldung);
        return element!;
    }

    /// <summary>Fehlertext im Dialog „Lizenz einspielen“ oder Text einer Meldung des Konfigurationsprogramms.</summary>
    private static string FehlerOderMeldung(HaelpMiApp app)
    {
        var fehler = app.FindeElement(KonfigProzess, "ErrorText")?.Name ?? string.Empty;
        var dialog = app.FindeDialogUeberall(KonfigProzess);
        var meldung = dialog is null ? string.Empty : string.Join(" ", dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(t => t.Name));
        return $"{fehler} {meldung}".Trim();
    }

    private static int ExplorerFenster(HaelpMiApp app) =>
        app.Automation.GetDesktop().FindAllChildren(cf => cf.ByClassName("CabinetWClass")).Length;

    private static void SchliesseExplorer(HaelpMiApp app)
    {
        foreach (var fenster in app.Automation.GetDesktop().FindAllChildren(cf => cf.ByClassName("CabinetWClass")))
        {
            fenster.AsWindow().Close();
        }
    }
}
