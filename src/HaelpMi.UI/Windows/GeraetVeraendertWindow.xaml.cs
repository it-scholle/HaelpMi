using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>Was die Person im Dialog „Gerät hat sich verändert“ entschieden hat.</summary>
public enum GeraetVeraendertErgebnis
{
    /// <summary>Später entscheiden: nichts wurde geändert, die Warnung bleibt.</summary>
    Spaeter,
    Gesperrt,
    NeuZugelassen,
}

/// <summary>„Gerät hat sich verändert“ (Mockup Abschnitt 4). Der sichere Standard ist „Gerät sperren“, der Fokus startet dort.</summary>
public partial class GeraetVeraendertWindow : Window
{
    private readonly GeraetVeraendertDialog _dialog;
    private readonly Func<GeraeteZulassungAnfrage, Task> _ausfuehren;
    private readonly Action<PruefAnsicht> _speichereAnsicht;
    private readonly PruefAnsicht _ansicht;
    private readonly string? _kontakt;

    public GeraetVeraendertWindow(
        GeraetVeraendertDialog dialog, Func<GeraeteZulassungAnfrage, Task> ausfuehren, PruefAnsicht ansicht, Action<PruefAnsicht> speichereAnsicht, string? kontakt)
    {
        InitializeComponent();
        _dialog = dialog;
        _ausfuehren = ausfuehren;
        _speichereAnsicht = speichereAnsicht;
        _ansicht = ansicht;
        _kontakt = kontakt;

        KopfText.Text = dialog.Kopfzeile;
        WasText.Text = GeraetVeraendertDialog.WasSichGeaendert;
        SeitWannText.Text = dialog.SeitWann;
        SolangeText.Text = GeraetVeraendertDialog.SolangeSieNichtsTun;
        WennSperrenText.Text = GeraetVeraendertDialog.WennSieSperren;
        ImZweifelText.Text = FreigabeTexte.ImZweifelSperren;
        ErklaerungText.Text = FreigabeTexte.IrgendwoVeraendertErklaerung + " " + FreigabeTexte.OhneEigeneIt(kontakt);
        ZugelassenWar.Text = $"Verifiziert war:  {Pruefdarstellung.Text(dialog.Zugelassen, ansicht)}";
        JetztGemeldet.Text = $"Jetzt gemeldet:  {Pruefdarstellung.Text(dialog.Gemeldet, ansicht)}";
        AutomationProperties.SetName(ZugelassenWar, $"Verifiziert war: {Pruefdarstellung.Sprechtext(dialog.Zugelassen, ansicht)}");
        AutomationProperties.SetName(JetztGemeldet, $"Jetzt gemeldet: {Pruefdarstellung.Sprechtext(dialog.Gemeldet, ansicht)}");
        AlteNummer.Text = Pruefdarstellung.VollGruppiert(dialog.Zugelassen);
        NeueNummer.Text = Pruefdarstellung.VollGruppiert(dialog.Gemeldet);
        TechnikText.Text = $"Gerät: {dialog.Geraet.Name}, PC-Adresse im Netz: {dialog.Geraet.Adresse}, Stand der Software: {dialog.Geraet.SoftwareStand}. " +
                           "Die Prüfwörter sind aus der vollständigen Prüfnummer abgeleitet (Version v1).";
        ProtokollText.Text = FreigabeTexte.Protokollzeile;
        RueckfrageText.Text = dialog.Rueckfrage;
        Closing += (_, e) => e.Cancel = _dialog.Laeuft;
        Loaded += (_, _) => SperrenKnopf.Focus();
    }

    /// <summary>Das Ergebnis, nachdem das Fenster geschlossen wurde.</summary>
    public GeraetVeraendertErgebnis Ergebnis { get; private set; } = GeraetVeraendertErgebnis.Spaeter;

    private void SperrenKnopf_Click(object sender, RoutedEventArgs e)
    {
        Knoepfe.Visibility = Visibility.Collapsed;
        RueckfrageRahmen.Visibility = Visibility.Visible;
        JetztSperrenKnopf.Focus();
    }

    private void Zurueck_Click(object sender, RoutedEventArgs e)
    {
        RueckfrageRahmen.Visibility = Visibility.Collapsed;
        Knoepfe.Visibility = Visibility.Visible;
        SperrenKnopf.Focus();
    }

    private async void JetztSperren_Click(object sender, RoutedEventArgs e)
    {
        _dialog.Laeuft = true;
        JetztSperrenKnopf.IsEnabled = false;
        try
        {
            await _ausfuehren(_dialog.SperrAnfrage());
            Ergebnis = GeraetVeraendertErgebnis.Gesperrt;
            _dialog.Laeuft = false; // sonst bricht Closing das Schließen ab
            DialogResult = true;
        }
        catch (Exception ex)
        {
            _dialog.Fehler = FreigabeTexte.SperrenFehlgeschlagen(_dialog.Geraet.Name, _kontakt);
            FehlerText.Text = _dialog.Fehler;
            FehlerRahmen.Visibility = Visibility.Visible;
            AutomationProperties.SetLiveSetting(FehlerText, AutomationLiveSetting.Assertive);
            TechnikText.Text += " Fehlerursache: " + ex.Message;
            Knopftext.Setze(JetztSperrenKnopf, FreigabeTexte.ErneutVersuchen);
            JetztSperrenKnopf.IsEnabled = true;
        }
        finally
        {
            _dialog.Laeuft = false;
        }
    }

    private void SpaeterKnopf_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void NeuesGeraetKnopf_Click(object sender, RoutedEventArgs e)
    {
        var fenster = new NeuesGeraetWindow(_dialog.NeuesGeraet(), _ausfuehren, _ansicht, _kontakt) { Owner = this };
        if (fenster.ShowDialog() == true)
        {
            Ergebnis = GeraetVeraendertErgebnis.NeuZugelassen;
            DialogResult = true;
        }
    }

    private async void KopierenAlt_Click(object sender, RoutedEventArgs e) => await KopiereAsync(AlteNummer.Text);

    private async void KopierenNeu_Click(object sender, RoutedEventArgs e) => await KopiereAsync(NeueNummer.Text);

    private async Task KopiereAsync(string text)
    {
        var geschafft = await ClipboardCopier.TryCopyAsync(text);
        KopierenRueckmeldung.Text = geschafft ? "Kopiert." : "Kopieren hat nicht geklappt. Markieren Sie die Prüfnummer und kopieren Sie sie mit Strg+C.";
    }
}
