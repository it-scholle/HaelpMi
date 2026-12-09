using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>
/// „PC zulassen“ und „Gesperrten PC wieder zulassen“ (Mockup Abschnitt 3 und 4a). Beide Dialoge teilen sich dieselbe Prüfung:
/// Zugelassen wird nur nach „Ja, sie stimmt überein.“; „Nein“ und „Ich kann den PC gerade nicht ansehen“ führen nur zu „Später
/// entscheiden“ bzw. „PC gesperrt lassen“. <see cref="Window.DialogResult"/> ist <c>true</c>, wenn der PC zugelassen wurde.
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
        ProtokollText.Text = FreigabeTexte.Protokollzeile;
        KennenSieText.Text = FreigabeTexte.KennenSieDiesenPc;
        AmPcText.Text = FreigabeTexte.AmPcStehenDiePruefwoerter;
        Knopftext.Setze(JaKnopf, FreigabeTexte.VergleichJa);
        Knopftext.Setze(NeinKnopf, FreigabeTexte.VergleichNein);
        Knopftext.Setze(NichtSehenKnopf, FreigabeTexte.VergleichNichtSehen);
        AdresseHilfeText.Text = FreigabeTexte.PcAdresseHilfe;
        SorgfaltText.Text = FreigabeTexte.Sorgfalt;

        if (dialog is ZulassenDialog zulassen)
        {
            KopfText.Visibility = Visibility.Collapsed;
            ErklaerungText.Text =
                "Zulassen heißt: „Diesen PC kenne ich, er gehört zu uns.“ Der Alarm funktioniert auf diesem PC auch ohne Zulassung. " +
                "Mit der Zulassung zählt er bei Updates mit und kann sich bei der Deinstallation selbst abmelden.";
            LesenSieVorText.Text = FreigabeTexte.LesenSieVor;
            FuelleDaten(zulassen.Geraet, vollstaendig: true);
            Knopftext.Setze(SicherKnopf, FreigabeTexte.SpaeterEntscheiden);
            Knopftext.Setze(ZulassenKnopf, zulassen.ZulassenKnopf);
        }
        else if (dialog is WiederZulassenDialog wieder)
        {
            KopfText.Text = wieder.Kopfzeile;
            ErklaerungText.Text =
                "Solange der PC gesperrt ist, bekommt er keine Alarme und keine Einstellungen. Wenn Sie ihn wieder zulassen, bekommt er beides wieder.";
            LesenSieVorText.Text = FreigabeTexte.LesenSieVorWiederZulassen;
            FuelleDaten(wieder.Geraet, vollstaendig: false);
            Knopftext.Setze(SicherKnopf, FreigabeTexte.PcGesperrtLassen);
            Knopftext.Setze(ZulassenKnopf, wieder.ZulassenKnopf);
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

        Aktualisiere();
        Closing += (_, e) => e.Cancel = _dialog.Laeuft;
        Loaded += (_, _) => SicherKnopf.Focus();
    }

    private void FuelleDaten(GeraeteAnzeige g, bool vollstaendig)
    {
        var zeilen = new List<(string Name, string Wert)>();
        if (vollstaendig)
        {
            zeilen.Add(("Gerät:", g.Name));
        }

        zeilen.Add(("Raum:", g.Raum));
        zeilen.Add(("Angemeldeter Nutzer:", g.Nutzer));
        zeilen.Add(("PC-Adresse im Netz:", g.Adresse));
        if (vollstaendig)
        {
            zeilen.Add(("Erster Kontakt:", g.ErsterKontakt is { } e ? e.ToLocalTime().ToString("dd.MM.yyyy") : "unbekannt"));
            zeilen.Add(("Zuletzt gesehen:", g.ZuletztGesehen is { } z ? z.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "unbekannt"));
            zeilen.Add(("Stand der Software:", g.SoftwareStand));
        }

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
        VergleichHinweisText.Text = _dialog.VergleichHinweis ?? string.Empty;
        VergleichHinweisText.Visibility = _dialog.VergleichHinweis is null ? Visibility.Collapsed : Visibility.Visible;

        if (_fehlgeschlagen)
        {
            Knopftext.Setze(ZulassenKnopf, FreigabeTexte.ErneutVersuchen);
        }

        var fehler = _dialog.Fehler;
        FehlerRahmen.Visibility = fehler is null ? Visibility.Collapsed : Visibility.Visible;
        FehlerText.Text = fehler ?? string.Empty;
        AutomationProperties.SetLiveSetting(FehlerText, AutomationLiveSetting.Assertive);
    }

    private void Vergleich_Checked(object sender, RoutedEventArgs e)
    {
        _dialog.Vergleich = sender == JaKnopf ? PruefVergleich.Ja : sender == NeinKnopf ? PruefVergleich.Nein : PruefVergleich.NichtSehen;
        Aktualisiere();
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

    private void AdresseHilfe_Click(object sender, RoutedEventArgs e) =>
        AdresseHilfeText.Visibility = AdresseHilfeText.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private async void KopierenKnopf_Click(object sender, RoutedEventArgs e)
    {
        var geschafft = await ClipboardCopier.TryCopyAsync(Pruefdarstellung.VollGruppiert(_dialog.Gemeldet));
        KopierenRueckmeldung.Text = geschafft ? "Kopiert." : "Kopieren hat nicht geklappt. Markieren Sie die Prüfnummer und kopieren Sie sie mit Strg+C.";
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
