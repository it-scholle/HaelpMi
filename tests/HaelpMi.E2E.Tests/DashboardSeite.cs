using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Bedient das Admin-Dashboard so, wie ein Admin es tut. Zwei Eigenheiten der Oberfläche bestimmen den Weg:
/// Textfelder speichern erst im LostFocus, und die Sender-/Empfänger-/Geräte-Listen reagieren nur auf
/// PreviewMouseLeftButtonUp (eine Auswahl per UIA ändert dort nichts) - deshalb echte Tastatur- und Mausereignisse.
/// </summary>
internal sealed class DashboardSeite
{
    public const string Gespeichert = "Gespeichert und an alle Geräte verteilt.";

    private static readonly TimeSpan FensterTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan SpeicherTimeout = TimeSpan.FromSeconds(15);

    private DashboardSeite(Window fenster) => Fenster = fenster;

    public Window Fenster { get; }

    public static DashboardSeite Oeffne(HaelpMiApp app)
    {
        BeendeKonfiguration();
        var fenster = app.OeffneUeberVerknuepfung(Role.Admin, FensterTimeout);

        // Maximiert passen die Listen ohne äußeres Scrollen auf den Bildschirm, die Mausklicks treffen sicher.
        fenster.Patterns.Window.PatternOrDefault?.SetWindowVisualState(WindowVisualState.Maximized);
        fenster.SetForeground();
        Thread.Sleep(500);
        return new DashboardSeite(fenster);
    }

    /// <summary>Dashboard, das ein anderer Weg geöffnet hat (z. B. „Dashboard öffnen“ im Erinnerungs-Toast).</summary>
    public static DashboardSeite Uebernimm(HaelpMiApp app)
    {
        var fenster = app.WarteAufFenster(KonfigProzess, FenstertitelFuerVerknuepfung(Role.Admin), null, FensterTimeout);
        fenster.Patterns.Window.PatternOrDefault?.SetWindowVisualState(WindowVisualState.Maximized);
        fenster.SetForeground();
        Thread.Sleep(500);
        return new DashboardSeite(fenster);
    }

    public AutomationElement Element(string automationId) => HaelpMiApp.Element(Fenster, automationId);

    public void WaehleTab(string kopf)
    {
        var tab = Fenster.FindFirstDescendant(cf => cf.ByControlType(ControlType.TabItem).And(cf.ByName(kopf)))
            ?? throw new InvalidOperationException($"Reiter '{kopf}' nicht gefunden.");
        tab.AsTabItem().Select();
        Thread.Sleep(500);
    }

    public void WaehleTabPerId(string automationId)
    {
        Element(automationId).AsTabItem().Select();
        Thread.Sleep(500);
    }

    /// <summary>Text eingeben und das Feld per Tab verlassen; erst das LostFocus speichert.</summary>
    /// <param name="statusId">AutomationId des Statustexts der Seite (ProfileStatusText oder GroupStatusText).</param>
    public async Task SetzeTextAsync(string feldId, string text, Func<SharedConfig, bool> gespeichert, string statusId = "ProfileStatusText")
    {
        Fenster.SetForeground();
        var feld = Element(feldId);
        feld.Focus();
        Thread.Sleep(200);
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(text);
        Keyboard.Type(VirtualKeyShort.TAB);
        await WarteAufSpeicherungAsync($"{feldId} = '{text}'", gespeichert, statusId);
    }

    public async Task SetzeHotkeyAsync(HotkeyDefinition hotkey, Func<SharedConfig, bool> gespeichert)
    {
        Fenster.SetForeground();
        var feld = Element("ProfileHotkeyBox");
        feld.Click();
        Thread.Sleep(300);
        DrueckeHotkey(hotkey);
        await WarteAufSpeicherungAsync($"Tastenkürzel {hotkey.Format()} (Feld zeigt '{Wert(feld)}')", gespeichert, "ProfileStatusText");
    }

    /// <summary>Klickt den ersten Listeneintrag, dessen UIA-Name passt.</summary>
    /// <param name="wirkung">
    /// Woran der Klick zu erkennen ist. Ein Klick, der in einen gerade laufenden Speichervorgang fällt, verpufft;
    /// ohne erkennbare Wirkung nach 5 s wird deshalb genau einmal erneut geklickt.
    /// </param>
    /// <param name="wirkungPflicht">
    /// true: zeigt auch der zweite Klick binnen 5 s keine Wirkung, schlägt der Test fehl und nennt die Bedienelemente der
    /// Liste, die Klickpunkte und was dort jeweils lag. So ist ein verlorener Klick (Test) von einem Klick zu unterscheiden,
    /// der ankommt, aber nichts bewirkt (Produkt).
    /// </param>
    /// <returns>Klickpunkte und was dort jeweils lag, für Fehlermeldungen zu Klicks ohne prüfbare Wirkung.</returns>
    public async Task<string> KlickeListenEintragAsync(string listId, Func<string, bool> passt, string beschreibung, Func<bool>? wirkung = null,
        bool wirkungPflicht = false)
    {
        var klicks = new List<string>();
        for (var versuch = 1; ; versuch++)
        {
            AutomationElement? eintrag = null;
            // Während eines Speichervorgangs ist die Liste gesperrt, ein Klick ginge ins Leere.
            await WarteBisAsync(() => Element(listId).IsEnabled && (eintrag = FindeListenEintrag(listId, passt)) is not null, TimeSpan.FromSeconds(15),
                () => $"Eintrag '{beschreibung}' fehlt in {listId}. Vorhanden: {string.Join(" | ", ListenNamen(listId))}");

            Fenster.SetForeground();
            eintrag!.Patterns.ScrollItem.PatternOrDefault?.ScrollIntoView();
            Thread.Sleep(200);
            klicks.Add($"Klick {versuch}: {Klickziel(eintrag)}");

            eintrag.Click();
            Thread.Sleep(300);

            if (wirkung is null)
            {
                return string.Join(" / ", klicks);
            }

            var bis = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (DateTime.UtcNow < bis)
            {
                if (wirkung())
                {
                    return string.Join(" / ", klicks);
                }

                await Task.Delay(250);
            }

            if (versuch == 2)
            {
                if (wirkungPflicht)
                {
                    Assert.Fail($"Klick auf '{beschreibung}' in {listId} zeigt nach 2 Versuchen keine Wirkung. " +
                                $"{string.Join(" / ", klicks)}. Danach: {Bedienelemente(listId)}");
                }

                return string.Join(" / ", klicks);
            }
        }
    }

    /// <summary>Wohin der Klick geht: Rahmen des Eintrags, Mitte, und welches Element dort laut UIA liegt (Überdeckung?).</summary>
    private string Klickziel(AutomationElement eintrag)
    {
        try
        {
            var r = eintrag.BoundingRectangle;
            var mitte = new System.Drawing.Point(r.Left + (r.Width / 2), r.Top + (r.Height / 2));
            var dort = Fenster.Automation.FromPoint(mitte);
            var imEintrag = dort is not null && (dort.Equals(eintrag) || IstNachfahre(dort, eintrag));
            return $"„{eintrag.Properties.Name.ValueOrDefault}“ Rahmen {r}, Offscreen {eintrag.Properties.IsOffscreen.ValueOrDefault}, " +
                   $"Mitte {mitte.X},{mitte.Y} → {Beschreibe(dort)}{(imEintrag ? " (im Eintrag)" : " (NICHT im Eintrag)")}, " +
                   $"Vordergrund {(IstImVordergrund(Fenster) ? "Dashboard" : "anderes Fenster")}";
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or FlaUI.Core.Exceptions.ElementNotAvailableException)
        {
            return $"nicht lesbar ({ex.Message})";
        }
    }

    private static bool IstNachfahre(AutomationElement element, AutomationElement vorfahr)
    {
        for (var e = element.Parent; e is not null; e = e.Parent)
        {
            if (e.Equals(vorfahr))
            {
                return true;
            }
        }

        return false;
    }

    private static string Beschreibe(AutomationElement? e) => e is null
        ? "nichts"
        : $"{e.Properties.ControlType.ValueOrDefault}/{e.Properties.ClassName.ValueOrDefault}/„{e.Properties.Name.ValueOrDefault}“" +
          $"/AutomationId „{e.Properties.AutomationId.ValueOrDefault}“";

    /// <summary>Zustand der Liste und der Bedienelemente, an denen eine Sender-Auswahl zu erkennen wäre.</summary>
    public string Bedienelemente(string listId)
    {
        string Lies(Func<string> wert)
        {
            try
            {
                return wert();
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or FlaUI.Core.Exceptions.ElementNotAvailableException)
            {
                return $"nicht lesbar ({ex.Message})";
            }
        }

        var eintraege = Lies(() => string.Join(" | ", Element(listId).FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem))
            .Select(e => $"„{e.Properties.Name.ValueOrDefault}“ {e.BoundingRectangle}{(e.IsEnabled ? string.Empty : " gesperrt")}" +
                         $"{(e.Patterns.SelectionItem.PatternOrDefault?.IsSelected.ValueOrDefault == true ? " ausgewählt" : string.Empty)}")));
        return $"{listId} {Lies(() => Element(listId).IsEnabled ? "bedienbar" : "gesperrt")}, Einträge: {eintraege}; " +
               $"„Empfängerliste übertragen“ {Lies(() => Element("TransferRecipientsButton").IsEnabled ? "bedienbar" : "gesperrt")}; " +
               $"Empfänger-Räume: {Lies(() => string.Join(" | ", ListenNamen("RecipientRoomsList")))}; " +
               $"Empfänger-Nutzer: {Lies(() => string.Join(" | ", ListenNamen("RecipientUsersList")))}; " +
               $"Statustext „{Statustext()}“; Fokus: {Lies(() => Beschreibe(Fenster.Automation.FocusedElement()))}";
    }

    public bool HatListenEintraege(string listId) => ListenNamen(listId).Count > 0;

    public List<string> ListenNamen(string listId)
    {
        try
        {
            return Element(listId).FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem))
                .Select(e => e.Properties.Name.ValueOrDefault ?? string.Empty)
                .ToList();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return new List<string>();
        }
    }

    /// <summary>Profil im Auswahlfeld wählen und warten, bis es reserviert und bearbeitbar ist.</summary>
    public async Task WaehleProfilAsync(string name)
    {
        var combo = Element("ProfileCombo").AsComboBox();
        combo.Expand();
        Thread.Sleep(300);
        try
        {
            // Über UIA-Namen oder angezeigten Text: In Altständen (produkt_ref) ist der UIA-Name nur ToString() des Datenobjekts.
            var eintrag = combo.Items.FirstOrDefault(i => Texte(i).Contains(name))
                ?? throw new InvalidOperationException(
                    $"Profil '{name}' nicht im Auswahlfeld. Vorhanden: {string.Join(" | ", combo.Items.SelectMany(Texte))}");
            eintrag.Select();
        }
        finally
        {
            combo.Collapse();
        }

        await WarteAufProfilAsync(name);
    }

    /// <summary>Legt über "+" ein Profil an und wartet, bis es gewählt und bearbeitbar ist.</summary>
    /// <returns>Id des neuen Profils.</returns>
    public async Task<Guid> NeuesProfilAsync()
    {
        var vorher = KonfigVorher().AlarmProfiles.Select(p => p.Id).ToHashSet();
        Element("NewProfileButton").AsButton().Invoke();
        Guid? neu = null;
        await WarteBisAsync(() => (neu = ProfilIds().Except(vorher).Cast<Guid?>().FirstOrDefault()) is not null, SpeicherTimeout,
            "Neues Alarm-Profil ist nicht in shared-config.json angekommen.");
        await WarteAufProfilAsync("Neues Profil");
        return neu!.Value;
    }

    /// <summary>Legt über "Neue Gruppe" eine Gruppe an und wartet, bis sie gewählt und bearbeitbar ist.</summary>
    /// <returns>Id der neuen Gruppe.</returns>
    public async Task<Guid> NeueGruppeAsync()
    {
        // "Alle" steht erst nach dem ersten Speichern in der Datei und wäre sonst die "neue" Gruppe.
        static HashSet<Guid> GruppenIds(SharedConfig? config) =>
            (config?.DeviceGroups ?? new()).Where(g => !g.IsBuiltInAllDevicesGroup).Select(g => g.Id).ToHashSet();

        var vorher = GruppenIds(KonfigVorher());
        Element("NewGroupButton").AsButton().Invoke();
        Guid? neu = null;
        await WarteBisAsync(() => (neu = GruppenIds(ZweiGeraete.LiesConfig()).Except(vorher).Cast<Guid?>().FirstOrDefault()) is not null, SpeicherTimeout,
            "Neue Gruppe ist nicht in shared-config.json angekommen.");
        await WarteBisAsync(() => Wert(Element("GroupNameBox")) == "Neue Gruppe" && Element("GroupNameBox").IsEnabled, LockTimeout,
            () => $"Neue Gruppe wird nicht bearbeitbar: Edit-Lock nicht gewährt (Statustext: '{Statustext("GroupStatusText")}').");
        return neu!.Value;
    }

    /// <summary>Wartet, bis das Profil im Formular steht und die Reservierung (Edit-Lock) gewährt ist.</summary>
    public Task WarteAufProfilAsync(string name) =>
        WarteBisAsync(() => Wert(Element("ProfileNameBox")) == name && Element("ProfileNameBox").IsEnabled, LockTimeout,
            () => $"Profil '{name}' wird nicht bearbeitbar (Formular zeigt '{Wert(Element("ProfileNameBox"))}', " +
            $"Statustext '{Statustext()}'): Edit-Lock nicht gewährt?");

    public string Statustext(string statusId = "ProfileStatusText")
    {
        try
        {
            return Element(statusId).Name;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return string.Empty;
        }
    }

    private async Task WarteAufSpeicherungAsync(string was, Func<SharedConfig, bool> gespeichert, string statusId)
    {
        await WarteBisAsync(() => ZweiGeraete.LiesConfig() is { } c && gespeichert(c), SpeicherTimeout,
            () => $"{was} ist nach {SpeicherTimeout.TotalSeconds:0} s nicht in shared-config.json (Statustext: '{Statustext(statusId)}').");
        await WarteBisAsync(() => Statustext(statusId) == Gespeichert, SpeicherTimeout,
            () => $"{was}: Statustext ist '{Statustext(statusId)}' statt '{Gespeichert}'.");
    }

    private AutomationElement? FindeListenEintrag(string listId, Func<string, bool> passt)
    {
        try
        {
            return Element(listId).FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem))
                .FirstOrDefault(e => passt(e.Properties.Name.ValueOrDefault ?? string.Empty));
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return null;
        }
    }

    private static HashSet<Guid> ProfilIds() => (ZweiGeraete.LiesConfig()?.AlarmProfiles ?? new()).Select(p => p.Id).ToHashSet();

    // Ein gerade nicht lesbarer Vorher-Stand ließe jedes vorhandene Profil als "neu" erscheinen.
    private static SharedConfig KonfigVorher()
    {
        for (var i = 0; i < 20; i++)
        {
            if (!File.Exists(AppPaths.SharedConfigFilePath))
            {
                return new SharedConfig();
            }

            if (ZweiGeraete.LiesConfig() is { } config)
            {
                return config;
            }

            Thread.Sleep(250);
        }

        throw new IOException($"{AppPaths.SharedConfigFilePath} ist nicht lesbar.");
    }

    private static List<string> Texte(AutomationElement eintrag) =>
        eintrag.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
            .Select(t => t.Properties.Name.ValueOrDefault ?? string.Empty)
            .Prepend(eintrag.Properties.Name.ValueOrDefault ?? string.Empty)
            .ToList();

    public static string Wert(AutomationElement feld) =>
        feld.Patterns.Value.PatternOrDefault?.Value.ValueOrDefault ?? feld.Properties.Name.ValueOrDefault ?? string.Empty;
}
