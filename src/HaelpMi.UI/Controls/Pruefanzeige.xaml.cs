using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.UI.Controls;

/// <summary>
/// Zeigt die Prüfdarstellung eines PCs (Wörter, Emojis oder Zeichen) mit Umschalter. Die gewählte Ansicht gilt für alle Fenster
/// dieses PCs; wer die Anzeige hostet, speichert sie über <see cref="AnsichtGeaendert"/>.
/// </summary>
public partial class Pruefanzeige : UserControl
{
    private Fingerabdruck? _fingerabdruck;
    private PruefAnsicht _ansicht = PruefAnsicht.Woerter;
    private bool _aufbau;

    public Pruefanzeige()
    {
        InitializeComponent();
        var gruppe = Guid.NewGuid().ToString("N");
        WoerterKnopf.GroupName = EmojisKnopf.GroupName = ZeichenKnopf.GroupName = gruppe;
        Zeige();
    }

    /// <summary>Wird ausgelöst, wenn die Person eine andere Ansicht wählt.</summary>
    public event EventHandler<PruefAnsicht>? AnsichtGeaendert;

    public PruefAnsicht Ansicht
    {
        get => _ansicht;
        set
        {
            _ansicht = value;
            Zeige();
        }
    }

    /// <summary>Zeigt nur den Umschalter (Sammelzulassung: die Wörter stehen dort je Gerät in der Liste).</summary>
    public bool NurUmschalter
    {
        get => Rahmen.Visibility != Visibility.Visible;
        set => Rahmen.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
    }

    public Fingerabdruck? Fingerabdruck
    {
        get => _fingerabdruck;
        set
        {
            _fingerabdruck = value;
            Zeige();
        }
    }

    /// <summary>Der Text, den die Anzeige für Wörter/Zeichen gerade trägt; für Tests und Zwischenablage.</summary>
    public string AktuellerText => _fingerabdruck is { } f ? Pruefdarstellung.Text(f, _ansicht) : string.Empty;

    private void Zeige()
    {
        if (WoerterKnopf is null)
        {
            return;
        }

        _aufbau = true;
        try
        {
            WoerterKnopf.IsChecked = _ansicht == PruefAnsicht.Woerter;
            EmojisKnopf.IsChecked = _ansicht == PruefAnsicht.Emojis;
            ZeichenKnopf.IsChecked = _ansicht == PruefAnsicht.Zeichen;
            WoerterText.Visibility = _ansicht == PruefAnsicht.Woerter ? Visibility.Visible : Visibility.Collapsed;
            EmojiListe.Visibility = _ansicht == PruefAnsicht.Emojis ? Visibility.Visible : Visibility.Collapsed;
            ZeichenText.Visibility = _ansicht == PruefAnsicht.Zeichen ? Visibility.Visible : Visibility.Collapsed;

            if (_fingerabdruck is { } f)
            {
                WoerterText.Text = string.Join(" · ", Pruefdarstellung.Woerter(f));
                ZeichenText.Text = Pruefdarstellung.Zeichen(f);
                EmojiListe.ItemsSource = Pruefdarstellung.Emojis(f);
                AutomationProperties.SetName(Rahmen, PruefanzeigeTexte.Lesename(f, _ansicht));
            }
            else
            {
                WoerterText.Text = ZeichenText.Text = string.Empty;
                EmojiListe.ItemsSource = null;
                AutomationProperties.SetName(Rahmen, PruefanzeigeTexte.Pruefwoerter + ": nicht verfügbar");
            }
        }
        finally
        {
            _aufbau = false;
        }
    }

    private void Ansicht_Checked(object sender, RoutedEventArgs e)
    {
        if (_aufbau)
        {
            return;
        }

        var neu = sender == EmojisKnopf ? PruefAnsicht.Emojis : sender == ZeichenKnopf ? PruefAnsicht.Zeichen : PruefAnsicht.Woerter;
        if (neu == _ansicht)
        {
            return;
        }

        _ansicht = neu;
        Zeige();
        AnsichtGeaendert?.Invoke(this, neu);
    }
}
