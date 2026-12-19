using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>
/// „Gerät verifizieren“ und „Gesperrten PC wieder verifizieren“ (Ticket 437). Beide Dialoge haben nur „Bestätigen“ und „Schließen“;
/// Bestätigen geht erst, wenn die Codes angezeigt werden, Schließen ändert nichts. <see cref="Window.DialogResult"/> ist <c>true</c>,
/// wenn der PC verifiziert wurde.
/// </summary>
public partial class ZulassenWindow : Window
{
    private readonly VergleichsDialog _dialog;
    private readonly Func<GeraeteZulassungAnfrage, Task> _ausfuehren;
    private readonly Action<PruefAnsicht> _speichereAnsicht;
    private readonly string? _kontakt;
    private readonly bool _istWiederZulassen;
    private bool _fehlgeschlagen;

    public ZulassenWindow(
        VergleichsDialog dialog,
        Func<GeraeteZulassungAnfrage, Task> ausfuehren,
        PruefAnsicht ansicht,
        Action<PruefAnsicht> speichereAnsicht,
        string? kontakt)
    {
        InitializeComponent();
        _dialog = dialog;
        _ausfuehren = ausfuehren;
        _speichereAnsicht = speichereAnsicht;
        _kontakt = kontakt;
        _istWiederZulassen = dialog is WiederZulassenDialog;

        Title = dialog switch
        {
            ZulassenDialog z => z.Titel,
            _ => FreigabeTexte.TitelWiederZulassen,
        };
        AutomationProperties.SetName(this, Title);

        Anzeige.Ansicht = ansicht;
        Anzeige.Fingerabdruck = dialog.Gemeldet;
        PruefnummerBox.Text = Pruefdarstellung.VollGruppiert(dialog.Gemeldet);
        PruefsummeUeberschrift.Text = FreigabeTexte.VollstaendigePruefsumme + ":";
        AutomationProperties.SetName(PruefnummerBox, FreigabeTexte.VollstaendigePruefsumme);
        AutomationProperties.SetName(KopierenKnopf, FreigabeTexte.VollstaendigePruefsumme + " kopieren");
        AmPcText.Text = FreigabeTexte.AmPcStehenDiePruefwoerter;
        Knopftext.Setze(SicherKnopf, FreigabeTexte.Schliessen);

        if (dialog is ZulassenDialog zulassen)
        {
            KopfText.Visibility = Visibility.Collapsed;
            FuelleDaten(zulassen.Geraet);
            Knopftext.Setze(ZulassenKnopf, FreigabeTexte.Bestaetigen);
        }
        else if (dialog is WiederZulassenDialog wieder)
        {
            KopfText.Text = wieder.Kopfzeile;
            FuelleDaten(wieder.Geraet);
            Knopftext.Setze(ZulassenKnopf, FreigabeTexte.Bestaetigen);
            if (wieder.AusweisGeaendert)
            {
                AusweisGeaendertBereich.Visibility = Visibility.Visible;
                if (wieder.BeimSperrenGemeldet is { } vorher)
                {
                    AltePruefwoerter.Text = $"Bei der Sperre: {Pruefdarstellung.Text(vorher, PruefAnsicht.Woerter)}";
                    AltePruefnummer.Text = Pruefdarstellung.VollGruppiert(vorher);
                }

                NeuePruefwoerter.Text = $"Jetzt gemeldet: {Pruefdarstellung.Text(wieder.Gemeldet, PruefAnsicht.Woerter)}";
                NeuePruefnummer.Text = Pruefdarstellung.VollGruppiert(wieder.Gemeldet);
                NeuAufgesetztText.Text = FreigabeTexte.NeuAufgesetztBestaetigung;
                AutomationProperties.SetName(NeuAufgesetztBox, FreigabeTexte.NeuAufgesetztBestaetigung);
            }
        }

        // Die Codes sind gesetzt, bevor das Fenster erscheinen kann; ohne sie bliebe „Bestätigen“ gesperrt.
        _dialog.CodesSichtbar = Anzeige.Visibility == Visibility.Visible && Anzeige.Fingerabdruck is not null;
        Aktualisiere();
        Closing += (_, e) => e.Cancel = _dialog.Laeuft;
        Loaded += (_, _) => SicherKnopf.Focus();
    }

    private void FuelleDaten(GeraeteAnzeige g)
    {
        var zeilen = new List<(string Name, string Wert)>
        {
            ("Gerät:", g.Name),
            ("Raum:", g.Raum),
            ("Angemeldeter Nutzer:", g.Nutzer),
        };

        for (var i = 0; i < zeilen.Count; i++)
        {
            Daten.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var name = new TextBlock { Text = zeilen[i].Name, Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"), Margin = new Thickness(0, 1, 8, 1) };
            var wert = new TextBlock { Text = zeilen[i].Wert, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) };
            AutomationProperties.SetName(wert, $"{zeilen[i].Name.TrimEnd(':')}: {zeilen[i].Wert}");
            Grid.SetRow(name, i);
            Grid.SetRow(wert, i);
            Grid.SetColumn(wert, 1);
            Daten.Children.Add(name);
            Daten.Children.Add(wert);
        }
    }

    private void Aktualisiere()
    {
        ZulassenKnopf.IsEnabled = _dialog.ZulassenErlaubt;
        AutomationProperties.SetHelpText(ZulassenKnopf, _dialog.ZulassenGrund ?? string.Empty);
        ZulassenKnopf.ToolTip = _dialog.ZulassenGrund;

        if (_fehlgeschlagen)
        {
            Knopftext.Setze(ZulassenKnopf, FreigabeTexte.ErneutVersuchen);
        }

        var fehler = _dialog.Fehler;
        FehlerRahmen.Visibility = fehler is null ? Visibility.Collapsed : Visibility.Visible;
        FehlerText.Text = fehler ?? string.Empty;
        AutomationProperties.SetLiveSetting(FehlerText, AutomationLiveSetting.Assertive);
    }

    private void NeuAufgesetzt_Changed(object sender, RoutedEventArgs e)
    {
        if (_dialog is WiederZulassenDialog wieder)
        {
            wieder.NeuAufgesetztBestaetigt = NeuAufgesetztBox.IsChecked == true;
            Aktualisiere();
        }
    }

    private void Anzeige_AnsichtGeaendert(object sender, PruefAnsicht e) => _speichereAnsicht(e);

    private async void KopierenKnopf_Click(object sender, RoutedEventArgs e)
    {
        var geschafft = await ClipboardCopier.TryCopyAsync(Pruefdarstellung.VollGruppiert(_dialog.Gemeldet));
        KopierenRueckmeldung.Text = geschafft ? "Kopiert." : "Kopieren hat nicht geklappt. Markieren Sie die Prüfsumme und kopieren Sie sie mit Strg+C.";
    }

    private void SicherKnopf_Click(object sender, RoutedEventArgs e) => DialogResult = false;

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
            var anfrage = _dialog switch
            {
                ZulassenDialog z => z.Anfrage(),
                WiederZulassenDialog w => w.Anfrage(),
                _ => throw new InvalidOperationException("Unbekannter Dialog."),
            };
            await _ausfuehren(anfrage);
            _dialog.Laeuft = false; // sonst bricht Closing das Schließen ab
            DialogResult = true;
        }
        catch (Exception ex)
        {
            _fehlgeschlagen = true;
            _dialog.Laeuft = false;
            _dialog.Fehler = _istWiederZulassen
                ? FreigabeTexte.WiederZulassenFehlgeschlagen(_dialog.Geraet.Name) + " Der Alarm funktioniert unverändert. Bitte versuchen Sie es noch einmal. " +
                  "Klappt es wieder nicht, wenden Sie sich an Ihre IT. " + FreigabeTexte.OhneEigeneIt(_kontakt)
                : FreigabeTexte.ZulassenFehlgeschlagen(_dialog.Geraet.Name, _kontakt);
            FehlerTechnik.Text = ex.Message;
            FehlerTechnik.Visibility = Visibility.Visible;
            Aktualisiere();
        }
        finally
        {
            _dialog.Laeuft = false;
        }
    }
}
