using System.Windows;
using System.Windows.Automation;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>
/// „Gerät verifizieren“ im Menü des HälpMi-Symbols (Ticket 437): zeigt die Codes dieses PCs, die der Admin beim Verifizieren am PC abliest. Der Agent übergibt den
/// Fingerabdruck des Geräteausweises; ohne Ausweis (Installation ohne Kundenwurzel) steht ein Hinweis mit Lösungsweg im Fenster.
/// </summary>
public partial class VerifizierenWindow : Window
{
    private readonly Action<PruefAnsicht> _speichereAnsicht;
    private readonly Fingerabdruck? _fingerabdruck;

    /// <param name="pcName">Rechnername zur Orientierung.</param>
    /// <param name="fingerabdruck">Fingerabdruck des Geräteausweises; <c>null</c>, wenn der PC keinen hat.</param>
    /// <param name="ansicht">Zuletzt gewählte Darstellung dieses PCs.</param>
    /// <param name="speichereAnsicht">Merkt die Wahl auf diesem PC (gilt für alle Fenster).</param>
    public VerifizierenWindow(string pcName, Fingerabdruck? fingerabdruck, PruefAnsicht ansicht, Action<PruefAnsicht> speichereAnsicht)
    {
        InitializeComponent();
        _speichereAnsicht = speichereAnsicht;
        _fingerabdruck = fingerabdruck;
        PcText.Text = pcName;
        Anzeige.Ansicht = ansicht;
        Anzeige.Fingerabdruck = fingerabdruck;

        if (fingerabdruck is { } f)
        {
            ErklaerungText.Text = FreigabeTexte.VerifizierenHinweisAmPc;
            PruefsummeUeberschrift.Text = FreigabeTexte.VollstaendigePruefsumme + ":";
            AutomationProperties.SetName(PruefnummerBox, FreigabeTexte.VollstaendigePruefsumme);
            AutomationProperties.SetName(KopierenKnopf, FreigabeTexte.VollstaendigePruefsumme + " kopieren");
            PruefnummerBox.Text = Pruefdarstellung.VollGruppiert(f);
        }
        else
        {
            ErklaerungText.Text = FreigabeTexte.VerifizierenOhneAusweis;
            Anzeige.Visibility = Visibility.Collapsed;
            PruefsummeBereich.Visibility = Visibility.Collapsed;
        }

        Knopftext.Setze(CloseButton, FreigabeTexte.Schliessen);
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
            : "Kopieren hat nicht geklappt. Markieren Sie die Prüfsumme und kopieren Sie sie mit Strg+C.";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
