using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.UI.Windows;

/// <summary>„Neues Gerät zulassen …“ (Mockup Abschnitt 4): nur mit dem Haken „Ich habe geprüft, dass dieser PC neu aufgesetzt wurde.“</summary>
public partial class NeuesGeraetWindow : Window
{
    private readonly NeuesGeraetDialog _dialog;
    private readonly Func<GeraeteZulassungAnfrage, Task> _ausfuehren;
    private readonly string? _kontakt;

    public NeuesGeraetWindow(NeuesGeraetDialog dialog, Func<GeraeteZulassungAnfrage, Task> ausfuehren, PruefAnsicht ansicht, string? kontakt)
    {
        InitializeComponent();
        _dialog = dialog;
        _ausfuehren = ausfuehren;
        _kontakt = kontakt;

        KopfText.Text = $"{dialog.Geraet.Name} ({dialog.Geraet.Raum}) als neues Gerät zulassen";
        SorgfaltText.Text = FreigabeTexte.Sorgfalt;
        AltWoerter.Text = $"Bisher zugelassen:  {Pruefdarstellung.Text(dialog.Bisher, ansicht)}";
        AltNummer.Text = Pruefdarstellung.VollGruppiert(dialog.Bisher);
        NeuWoerter.Text = $"Jetzt gemeldet:  {Pruefdarstellung.Text(dialog.Neu, ansicht)}";
        NeuNummer.Text = Pruefdarstellung.VollGruppiert(dialog.Neu);
        AutomationProperties.SetName(AltWoerter, $"Bisher zugelassen: {Pruefdarstellung.Sprechtext(dialog.Bisher, ansicht)}");
        AutomationProperties.SetName(NeuWoerter, $"Jetzt gemeldet: {Pruefdarstellung.Sprechtext(dialog.Neu, ansicht)}");
        HakenText.Text = FreigabeTexte.NeuAufgesetztBestaetigung;
        AutomationProperties.SetName(Haken, FreigabeTexte.NeuAufgesetztBestaetigung);
        TechnikText.Text = "Der Eintrag im Geräteverzeichnis wird durch die neue Prüfnummer ersetzt. Beide Prüfnummern stehen im Protokoll.";
        ProtokollText.Text = FreigabeTexte.Protokollzeile;
        SpaeterKnopf.Content = FreigabeTexte.SpaeterEntscheiden;
        ZulassenKnopf.Content = "Neues Gerät zulassen";
        Aktualisiere();
        Loaded += (_, _) => SpaeterKnopf.Focus();
    }

    private void Aktualisiere()
    {
        ZulassenKnopf.IsEnabled = _dialog.ZulassenErlaubt;
        var grund = _dialog.NeuAufgesetztBestaetigt ? null : "Setzen Sie zuerst den Haken, wenn Sie geprüft haben, dass der PC neu aufgesetzt wurde.";
        GrundText.Text = grund ?? string.Empty;
        GrundText.Visibility = grund is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(ZulassenKnopf, grund ?? string.Empty);
        FehlerRahmen.Visibility = _dialog.Fehler is null ? Visibility.Collapsed : Visibility.Visible;
        FehlerText.Text = _dialog.Fehler ?? string.Empty;
        AutomationProperties.SetLiveSetting(FehlerText, AutomationLiveSetting.Assertive);
    }

    private void Haken_Changed(object sender, RoutedEventArgs e)
    {
        _dialog.NeuAufgesetztBestaetigt = Haken.IsChecked == true;
        Aktualisiere();
    }

    private void SpaeterKnopf_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private async void ZulassenKnopf_Click(object sender, RoutedEventArgs e)
    {
        if (!_dialog.ZulassenErlaubt)
        {
            return;
        }

        _dialog.Laeuft = true;
        Aktualisiere();
        try
        {
            await _ausfuehren(_dialog.Anfrage());
            DialogResult = true;
        }
        catch (Exception ex) when (ex is GeraeteZulassungException or CryptographicException)
        {
            _dialog.Fehler = FreigabeTexte.ZulassenFehlgeschlagen(_dialog.Geraet.Name, _kontakt);
            TechnikText.Text += " Fehlerursache: " + ex.Message;
            ZulassenKnopf.Content = FreigabeTexte.ErneutVersuchen;
        }
        finally
        {
            _dialog.Laeuft = false;
            Aktualisiere();
        }
    }
}
