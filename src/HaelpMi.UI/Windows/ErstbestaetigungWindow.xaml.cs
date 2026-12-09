using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using HaelpMi.Core.Konfiguration;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>
/// Einmalige Bestätigung der vorhandenen Einstellungen (Mockup Abschnitt 1). <see cref="Window.DialogResult"/> ist <c>true</c>, wenn die
/// Person „Diese Einstellungen übernehmen“ gewählt hat; sonst wird nichts gespeichert.
/// </summary>
public partial class ErstbestaetigungWindow : Window
{
    private readonly ErstbestaetigungDialog _dialog;

    public ErstbestaetigungWindow(ErstbestaetigungDialog dialog, string? supportKontakt, bool einleitungAufgeklappt = true)
    {
        InitializeComponent();
        _dialog = dialog;

        EinleitungBereich.IsExpanded = einleitungAufgeklappt;
        EinleitungText.Text = FreigabeTexte.EinleitungBestaetigen;
        SorgfaltText.Text = FreigabeTexte.EinleitungSorgfalt;
        AblaufText.Text = FreigabeTexte.ErstbestaetigungAblauf;
        ListenHinweis.Text = FreigabeTexte.ErstbestaetigungListenHinweis;
        KennenSieText.Text = FreigabeTexte.ErstbestaetigungKennenSie + " " + FreigabeTexte.OhneEigeneIt(supportKontakt);
        TechnikText.Text =
            "Die Einstellungen werden mit dem Schlüssel dieses PCs digital signiert. Ab dann lehnen alle Geräte dieses Kunden unsignierte Einstellungen ab; " +
            "Geräte mit Version 0.46.1 behalten ihren Stand. Nur einmalig: Ist der PC mit Admin-Rechten bestätigt, signiert er künftig jede Änderung selbst. " +
            "Ein Dialog kommt nur wieder, wenn dieser PC gesperrt wird oder eine neue Epoche der Vertrauensliste beginnt. " +
            "Die Bestätigung gilt nur für diesen PC; geht er verloren oder wird er neu aufgesetzt, führt man den Admin-Installer erneut aus (Reparatur).";
        ProtokollText.Text = FreigabeTexte.Protokollzeile;
        Knopftext.Setze(NichtsKnopf, FreigabeTexte.NichtsAendern);
        Knopftext.Setze(UebernehmenKnopf, FreigabeTexte.EinstellungenUebernehmen);

        foreach (var liste in Enum.GetValues<ErstbestaetigungListe>())
        {
            Listen.Children.Add(BaueListe(liste));
        }

        if (dialog.AltePcsWarnung is { } warnung)
        {
            AltePcsRahmen.Visibility = Visibility.Visible;
            AltePcsText.Text = warnung;
            AltePcsNamen.Text = "Betroffene PCs: " + string.Join(", ", dialog.AltePcsMitAenderungen);
        }

        Aktualisiere();
        Loaded += (_, _) => NichtsKnopf.Focus();
    }

    private Expander BaueListe(ErstbestaetigungListe liste)
    {
        var eintraege = _dialog.Listen[liste];
        var inhalt = new StackPanel { Margin = new Thickness(18, 2, 0, 6) };
        if (eintraege.Count == 0)
        {
            inhalt.Children.Add(new TextBlock { Text = FreigabeTexte.KeineEintraege });
        }
        else
        {
            foreach (var eintrag in eintraege)
            {
                inhalt.Children.Add(new TextBlock { Text = eintrag, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 1, 0, 1) });
            }
        }

        var scroll = new ScrollViewer { MaxHeight = 180, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = inhalt };
        var expander = new Expander { Header = _dialog.Zeile(liste), Content = scroll };
        AutomationProperties.SetName(expander, _dialog.Zeile(liste));
        AutomationProperties.SetAutomationId(expander, "ErstbestaetigungListe_" + liste);
        expander.Expanded += (_, _) =>
        {
            _dialog.Oeffne(liste);
            Aktualisiere();
        };
        return expander;
    }

    private void Aktualisiere()
    {
        UebernehmenKnopf.IsEnabled = _dialog.UebernehmenErlaubt;
        var grund = _dialog.NochNichtGeoeffnet;
        NochNichtGeoeffnet.Text = grund ?? string.Empty;
        NochNichtGeoeffnet.Visibility = grund is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(UebernehmenKnopf, grund ?? string.Empty);
        UebernehmenKnopf.ToolTip = grund;
    }

    private void NichtsKnopf_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void UebernehmenKnopf_Click(object sender, RoutedEventArgs e)
    {
        if (_dialog.UebernehmenErlaubt)
        {
            DialogResult = true;
        }
    }
}
