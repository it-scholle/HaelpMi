using System.IO;
using System.Windows;
using HaelpMi.InstallCreator.Kundendaten;
using MessageBox = System.Windows.MessageBox;
using UserControl = System.Windows.Controls.UserControl;

namespace HaelpMi.InstallCreator;

/// <summary>
/// Assistent „Alte Daten übernehmen“: Ordner → Vorschau → Übernehmen und prüfen → alte Dateien löschen.
/// Eigenes Control, damit es in einem Fenster oder direkt im Hauptfenster sitzen kann.
/// </summary>
public partial class ImportAnsicht : UserControl
{
    private enum Schritt
    {
        Ordner,
        Vorschau,
        Uebernehmen,
        AlteDateien,
    }

    private readonly KundenSpeicher _speicher;
    private Schritt _schritt;
    private Altdaten? _alt;

    internal ImportAnsicht(KundenSpeicher speicher)
    {
        _speicher = speicher;
        InitializeComponent();
        OrdnerBox.Text = Altdaten.StandardOrdner;
        SchrittZeigen(Schritt.Ordner);
        StatusText.Text = Altdaten.Vorhanden(Altdaten.StandardOrdner)
            ? "Auf diesem Rechner liegen alte Daten."
            : "Im Standardordner dieses Rechners liegen keine alten Daten.";
    }

    public event EventHandler? Fertig;

    public bool Beschaeftigt { get; private set; }

    private void SchrittZeigen(Schritt schritt)
    {
        _schritt = schritt;
        StatusText.Text = string.Empty;
        OrdnerPanel.Visibility = Sichtbar(schritt == Schritt.Ordner);
        VorschauPanel.Visibility = Sichtbar(schritt == Schritt.Vorschau);
        LoeschenPanel.Visibility = Sichtbar(schritt == Schritt.AlteDateien);
        ZurueckButton.Visibility = Sichtbar(schritt == Schritt.Vorschau);
        WeiterButton.Visibility = Sichtbar(schritt is Schritt.Ordner or Schritt.Vorschau);
        (SchrittText.Text, WeiterButton.Content) = schritt switch
        {
            Schritt.Ordner => ("Schritt 1 von 4: Ordner wählen", "Weiter"),
            Schritt.Vorschau => ("Schritt 2 von 4: Vorschau", "Jetzt übernehmen"),
            Schritt.Uebernehmen => ("Schritt 3 von 4: Übernehmen und prüfen", string.Empty),
            _ => ("Schritt 4 von 4: Alte Dateien", string.Empty),
        };
    }

    private static Visibility Sichtbar(bool sichtbar) => sichtbar ? Visibility.Visible : Visibility.Collapsed;

    private void OrdnerWaehlenButton_Click(object sender, RoutedEventArgs e)
    {
        // Nicht in „Zuletzt verwendet“: Der Ordner enthält private Schlüssel.
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Ordner mit den alten Dateien", AddToRecent = false };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            OrdnerBox.Text = dialog.FolderName;
        }
    }

    private void ZurueckButton_Click(object sender, RoutedEventArgs e) => SchrittZeigen(Schritt.Ordner);

    private void SchliessenButton_Click(object sender, RoutedEventArgs e) => Fertig?.Invoke(this, EventArgs.Empty);

    private async void WeiterButton_Click(object sender, RoutedEventArgs e) =>
        await AusfuehrenAsync(_schritt == Schritt.Ordner ? VorschauLadenAsync : UebernehmenAsync);

    private async Task VorschauLadenAsync()
    {
        StatusText.Text = "Alte Dateien werden gelesen und mit dem Tresor verglichen …";
        var ordner = OrdnerBox.Text.Trim();
        var alt = await Task.Run(() => Altdaten.Lesen(ordner));
        await _speicher.LadenAsync();
        var vorschau = AltdatenImport.Zusammenfuehren(alt, _speicher.Daten.Kopie());

        _alt = alt;
        ZahlenText.Text = ZahlenBeschreiben(alt, vorschau);
        WarnungenTitel.Text = vorschau.Warnungen.Count == 1 ? "1 Hinweis" : $"{vorschau.Warnungen.Count} Hinweise";
        WarnungenKopf.Visibility = WarnungenListe.Visibility = Sichtbar(vorschau.Warnungen.Count > 0);
        WarnungenListe.ItemsSource = vorschau.Warnungen;
        SchrittZeigen(Schritt.Vorschau);
    }

    private static string ZahlenBeschreiben(Altdaten alt, ImportErgebnis v) => string.Join(Environment.NewLine,
        $"Gefundene Dateien: {string.Join(", ", alt.Dateien.Select(d => Path.GetFileName(d.Pfad)))}",
        string.Empty,
        $"Neu übernommen werden: {v.NeueKunden} Kunden, {v.NeueTestKunden} Testkunden, {v.NeueLizenzen} Lizenzen, {v.NeueSchluesselpaare} Schlüsselpaare",
        $"Schon im Tresor und gleich: {v.SchonVorhanden} Einträge",
        $"Im Tresor anders und deshalb nicht übernommen: {v.Abweichend} Einträge",
        $"Nächste Kundennummer: {v.NaechsteKundennummer}");

    private async Task UebernehmenAsync()
    {
        if (_alt is not { } alt)
        {
            return;
        }
        ImportErgebnis ergebnis;
        ImportPruefung pruefung;
        SchrittZeigen(Schritt.Uebernehmen);
        try
        {
            StatusText.Text = "Wird in Vaultwarden gespeichert …";
            ergebnis = await _speicher.AendernAsync(d => AltdatenImport.Zusammenfuehren(alt, d));
            StatusText.Text = "Wird neu geladen und geprüft …";
            await _speicher.LadenAsync();
            pruefung = AltdatenImport.Pruefen(alt, _speicher.Daten);
        }
        catch
        {
            // Zurück zur Vorschau, damit sich das Übernehmen wiederholen lässt; die Meldung zeigt AusfuehrenAsync.
            SchrittZeigen(Schritt.Vorschau);
            throw;
        }

        SchrittZeigen(Schritt.AlteDateien);
        PruefungZeigen(pruefung, ergebnis);
    }

    private void PruefungZeigen(ImportPruefung pruefung, ImportErgebnis ergebnis)
    {
        LoeschenButton.Visibility = Sichtbar(pruefung.Ok);
        PruefungRahmen.SetResourceReference(BackgroundProperty, pruefung.Ok ? "SuccessLightBrush" : "CardBackgroundBrush");
        if (!pruefung.Ok)
        {
            PruefungText.Text = string.Join(Environment.NewLine,
                new[] { "Die Daten sind gespeichert, aber die Prüfung hat Fehler gefunden:" }.Concat(pruefung.Fehler));
            LoeschHinweisText.Text = "Die alten Dateien bleiben deshalb liegen. Bitte aufbewahren und den Fehler melden (ohne Kundendaten).";
            return;
        }

        PruefungText.Text = "Übernommen und geprüft: Die Daten wurden neu aus Vaultwarden geladen und verglichen. "
            + $"{pruefung.GepruefteSchluessel} Schlüssel haben die Testsignatur bestanden.";
        LoeschHinweisText.Text = "Die alten Dateien enthalten die privaten Schlüssel im Klartext und werden nicht mehr gebraucht. "
            + (ergebnis.Abweichend > 0
                ? $"Achtung: {ergebnis.Abweichend} abweichende Einträge stehen nur in den alten Dateien. Bitte vor dem Löschen prüfen. "
                : string.Empty)
            + "Mit „Schließen“ bleiben sie liegen.";
    }

    private async void LoeschenButton_Click(object sender, RoutedEventArgs e)
    {
        if (_alt is not { } alt)
        {
            return;
        }
        var frage = "Diese Dateien werden überschrieben und endgültig gelöscht:" + Environment.NewLine + Environment.NewLine
            + string.Join(Environment.NewLine, alt.Dateien.Select(d => d.Pfad)) + Environment.NewLine + Environment.NewLine
            + "Das lässt sich nicht rückgängig machen. Jetzt löschen?";
        if (MessageBox.Show(Window.GetWindow(this)!, frage, "Alte Dateien löschen", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        await AusfuehrenAsync(async () =>
        {
            StatusText.Text = "Alte Dateien werden gelöscht …";
            var fehler = await Task.Run(() => SicheresLoeschen.Loeschen(alt.Dateien));
            LoeschenButton.Visibility = Sichtbar(fehler.Count > 0);
            StatusText.Text = fehler.Count == 0
                ? "Fertig. Die alten Dateien sind gelöscht."
                : string.Join(Environment.NewLine, fehler);
        });
    }

    private async Task AusfuehrenAsync(Func<Task> aktion)
    {
        BeschaeftigtSetzen(true);
        try
        {
            await aktion();
        }
        catch (Exception ex) when (ex is TresorException or AltdatenException)
        {
            StatusText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            CrashLogger.Log("Alte Daten übernehmen", ex);
            StatusText.Text = $"Unerwarteter Fehler: {ex.Message}";
        }
        finally
        {
            BeschaeftigtSetzen(false);
        }
    }

    private void BeschaeftigtSetzen(bool beschaeftigt)
    {
        Beschaeftigt = beschaeftigt;
        Fortschritt.Visibility = Sichtbar(beschaeftigt);
        OrdnerPanel.IsEnabled = ZurueckButton.IsEnabled = WeiterButton.IsEnabled = !beschaeftigt;
        LoeschenButton.IsEnabled = SchliessenButton.IsEnabled = !beschaeftigt;
    }
}
