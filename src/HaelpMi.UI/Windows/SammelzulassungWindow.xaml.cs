using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using HaelpMi.Core.Konfiguration;
using HaelpMi.UI.Helpers;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.UI.Windows;

/// <summary>Sammelzulassung von höchstens fünf PCs (Mockup Abschnitt 3). <see cref="Window.DialogResult"/> ist <c>true</c>, wenn alle zugelassen wurden.</summary>
public partial class SammelzulassungWindow : Window
{
    private sealed record Zeile(string Name, string Kopf, string Anzeige, string Lesename);

    private readonly SammelzulassungDialog _dialog;
    private readonly Func<GeraeteZulassungAnfrage, Task> _ausfuehren;
    private readonly Action<PruefAnsicht> _speichereAnsicht;
    private readonly string? _kontakt;
    private readonly List<GeraeteZulassungAnfrage> _offen;
    private readonly List<string> _zugelassen = [];
    private PruefAnsicht _ansicht;

    public SammelzulassungWindow(
        SammelzulassungDialog dialog, Func<GeraeteZulassungAnfrage, Task> ausfuehren, PruefAnsicht ansicht, Action<PruefAnsicht> speichereAnsicht, string? kontakt)
    {
        InitializeComponent();
        _dialog = dialog;
        _ausfuehren = ausfuehren;
        _speichereAnsicht = speichereAnsicht;
        _kontakt = kontakt;
        _ansicht = ansicht;
        _offen = dialog.Anfragen().ToList();

        Title = dialog.Titel;
        AutomationProperties.SetName(this, dialog.Titel);
        SorgfaltText.Text = FreigabeTexte.Sorgfalt;
        KennenSieText.Text = FreigabeTexte.KennenSieDiesePcs;
        ProtokollText.Text = FreigabeTexte.Protokollzeile;
        Knopftext.Setze(SpaeterKnopf, FreigabeTexte.SpaeterEntscheiden);
        Umschalter.Ansicht = ansicht;
        Umschalter.NurUmschalter = true;

        ZeigeListe();
        Nummern.ItemsSource = dialog.Geraete.Select(g => new { g.Geraet.Name, Nummer = Pruefdarstellung.VollGruppiert(g.Gemeldet) }).ToList();
        Aktualisiere();
        Closing += (_, e) => e.Cancel = _dialog.Laeuft;
        Loaded += (_, _) =>
        {
            SpaeterKnopf.Focus();
            PruefeListeGesehen();
        };
    }

    private void ZeigeListe()
    {
        Liste.ItemsSource = _dialog.Geraete
            .Where(g => _offen.Any(o => o.GeraeteId == g.Geraet.GeraeteId))
            .Select(g => new Zeile(
                g.Geraet.Name,
                $"{g.Geraet.Raum} · {g.Geraet.Nutzer} · {g.Geraet.Adresse}",
                $"{PruefanzeigeTexte.Pruefwoerter}: {Pruefdarstellung.Text(g.Gemeldet, _ansicht)}",
                $"{g.Geraet.Name}: {PruefanzeigeTexte.Lesename(g.Gemeldet, _ansicht)}"))
            .ToList();
    }

    private void Umschalter_AnsichtGeaendert(object sender, PruefAnsicht e)
    {
        _ansicht = e;
        _speichereAnsicht(e);
        ZeigeListe();
    }

    private void ListeScroll_ScrollChanged(object sender, ScrollChangedEventArgs e) => PruefeListeGesehen();

    private void PruefeListeGesehen()
    {
        if (ListeScroll.ScrollableHeight <= 0 || ListeScroll.VerticalOffset >= ListeScroll.ScrollableHeight - 1)
        {
            if (!_dialog.ListeVollstaendigGesehen)
            {
                _dialog.ListeVollstaendigGesehen = true;
                Aktualisiere();
            }
        }
    }

    private void Aktualisiere()
    {
        ZulassenKnopf.IsEnabled = _dialog.ZulassenErlaubt;
        ZulassenKnopf.ToolTip = _dialog.ZulassenGrund;
        AutomationProperties.SetHelpText(ZulassenKnopf, _dialog.ZulassenGrund ?? string.Empty);
        GrundText.Text = _dialog.ZulassenGrund ?? string.Empty;
        GrundText.Visibility = _dialog.ZulassenGrund is null ? Visibility.Collapsed : Visibility.Visible;
        Knopftext.Setze(ZulassenKnopf, _dialog.Fehler is null ? _dialog.ZulassenKnopf : FreigabeTexte.SammelErneutKnopf(_offen.Select(o => o.Geraetename).ToList()));
        FehlerRahmen.Visibility = _dialog.Fehler is null ? Visibility.Collapsed : Visibility.Visible;
        FehlerText.Text = _dialog.Fehler ?? string.Empty;
        AutomationProperties.SetLiveSetting(FehlerText, AutomationLiveSetting.Assertive);
    }

    private void SpaeterKnopf_Click(object sender, RoutedEventArgs e) => DialogResult = _offen.Count == 0;

    private async void ZulassenKnopf_Click(object sender, RoutedEventArgs e)
    {
        if (!_dialog.ZulassenErlaubt)
        {
            return;
        }

        _dialog.Laeuft = true;
        Aktualisiere();
        var fehlgeschlagen = new List<GeraeteZulassungAnfrage>();
        foreach (var anfrage in _offen.ToList())
        {
            try
            {
                await _ausfuehren(anfrage);
                _zugelassen.Add(anfrage.Geraetename);
                _offen.Remove(anfrage);
            }
            catch (Exception ex)
            {
                fehlgeschlagen.Add(anfrage);
            }
        }

        _dialog.Laeuft = false;
        if (fehlgeschlagen.Count == 0)
        {
            DialogResult = true;
            return;
        }

        _dialog.Fehler = FreigabeTexte.SammelFehlgeschlagen(fehlgeschlagen.Select(a => a.Geraetename).ToList(), _zugelassen)
            + " Bitte versuchen Sie es noch einmal. Klappt es wieder nicht, wenden Sie sich an Ihre IT. " + FreigabeTexte.OhneEigeneIt(_kontakt);
        ZeigeListe();
        Aktualisiere();
    }
}
