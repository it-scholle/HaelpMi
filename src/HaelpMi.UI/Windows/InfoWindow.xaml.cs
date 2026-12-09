using System.Windows;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>
/// „Info“ im Menü des HälpMi-Symbols: zeigt die Prüfwörter dieses PCs, die ein Admin beim Zulassen vorliest. Der Agent übergibt den
/// Fingerabdruck des Geräteausweises; ohne Ausweis (Installation ohne Kundenwurzel) steht ein Hinweis mit Lösungsweg im Fenster.
/// </summary>
public partial class InfoWindow : Window
{
    private readonly Action<PruefAnsicht> _speichereAnsicht;
    private readonly Fingerabdruck? _fingerabdruck;

    /// <param name="pcName">Rechnername zur Orientierung.</param>
    /// <param name="fingerabdruck">Prüfnummer des Geräteausweises; <c>null</c>, wenn der PC keinen hat.</param>
    /// <param name="ansicht">Zuletzt gewählte Darstellung dieses PCs.</param>
    /// <param name="speichereAnsicht">Merkt die Wahl auf diesem PC (gilt für alle Fenster).</param>
    public InfoWindow(string pcName, Fingerabdruck? fingerabdruck, PruefAnsicht ansicht, Action<PruefAnsicht> speichereAnsicht)
    {
        InitializeComponent();
        _speichereAnsicht = speichereAnsicht;
        _fingerabdruck = fingerabdruck;
        PcText.Text = pcName;
        Anzeige.Ansicht = ansicht;
        Anzeige.Fingerabdruck = fingerabdruck;

        if (fingerabdruck is { } f)
        {
            ErklaerungText.Text = PruefanzeigeTexte.InfoErklaerung;
            PruefnummerBox.Text = Pruefdarstellung.VollGruppiert(f);
        }
        else
        {
            ErklaerungText.Text = PruefanzeigeTexte.InfoOhneAusweis;
            Anzeige.Visibility = Visibility.Collapsed;
            TechnikBereich.Visibility = Visibility.Collapsed;
        }

        Loaded += (_, _) => CloseButton.Focus();
    }

    private void Anzeige_AnsichtGeaendert(object sender, PruefAnsicht e) => _speichereAnsicht(e);

    private async void KopierenKnopf_Click(object sender, RoutedEventArgs e)
    {
        if (_fingerabdruck is not { } f)
        {
            return;
        }

        var geschafft = await ClipboardCopier.TryCopyAsync(Pruefdarstellung.VollGruppiert(f));
        KopierenRueckmeldung.Text = geschafft
            ? "Kopiert."
            : "Kopieren hat nicht geklappt. Markieren Sie die Prüfnummer und kopieren Sie sie mit Strg+C.";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
