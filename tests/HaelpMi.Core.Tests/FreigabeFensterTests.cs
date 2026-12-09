using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Controls;
using HaelpMi.UI.Helpers;
using HaelpMi.UI.Windows;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// #321: Die Fenster zu Zulassen, Sperren und Erstbestätigung lassen sich aufbauen (Fehler in XAML zeigen sich erst beim Laden) und
/// halten die Regeln des Mockups ein: sicherer Standardknopf, kein Zulassen ohne Vergleich, Screenreader-Namen.
/// </summary>
public sealed class FreigabeFensterTests
{
    private static Fingerabdruck Fp(char c)
    {
        Assert.True(Fingerabdruck.TryParse(new string(c, 64), out var fp));
        return fp;
    }

    private static GeraeteAnzeige Pc(string name = "PC-0922") => GeraeteAnzeige.Aus(new DeviceEntry
    {
        DeviceId = Guid.NewGuid(), ComputerName = name, RoomName = "Büro", RoomNumber = "12", User = "m.muster", IpAddress = "192.168.10.42", ProgramVersion = "1.0.0",
    });

    private static T Finde<T>(FrameworkElement fenster, string name) where T : class =>
        fenster.FindName(name) as T ?? throw new InvalidOperationException($"{name} fehlt im Fenster.");

    private static void Klicke(ButtonBase knopf) => knopf.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static Task Nichts(GeraeteZulassungAnfrage _) => Task.CompletedTask;

    // --- Prüfanzeige ---

    [Fact]
    public void Pruefanzeige_ZeigtWoerterStandardmaessig_SchaltetUmUndMeldetDieWahl() => StaThread.Run(() =>
    {
        var anzeige = new Pruefanzeige { Fingerabdruck = Fp('a') };
        PruefAnsicht? gemeldet = null;
        anzeige.AnsichtGeaendert += (_, a) => gemeldet = a;

        Assert.Equal(PruefAnsicht.Woerter, anzeige.Ansicht);
        Assert.Equal(string.Join(" · ", Pruefdarstellung.Woerter(Fp('a'))), anzeige.AktuellerText);
        Assert.Contains("Prüfwörter: ", AutomationProperties.GetName(Finde<Border>(anzeige, "Rahmen")));

        Finde<RadioButton>(anzeige, "EmojisKnopf").IsChecked = true;

        Assert.Equal(PruefAnsicht.Emojis, gemeldet);
        Assert.Equal(PruefAnsicht.Emojis, anzeige.Ansicht);
        Assert.Equal(Visibility.Visible, Finde<ItemsControl>(anzeige, "EmojiListe").Visibility);
        Assert.Equal(Visibility.Collapsed, Finde<TextBlock>(anzeige, "WoerterText").Visibility);
        Assert.Contains(Pruefdarstellung.Emojis(Fp('a'))[0].Name, AutomationProperties.GetName(Finde<Border>(anzeige, "Rahmen")));
    });

    [Fact]
    public void Pruefanzeige_GesetzteAnsichtLoestKeinEreignisAus() => StaThread.Run(() =>
    {
        var anzeige = new Pruefanzeige { Fingerabdruck = Fp('a') };
        var ausgeloest = false;
        anzeige.AnsichtGeaendert += (_, _) => ausgeloest = true;

        anzeige.Ansicht = PruefAnsicht.Zeichen;

        Assert.False(ausgeloest);
        Assert.True(Finde<RadioButton>(anzeige, "ZeichenKnopf").IsChecked);
        Assert.Equal(Pruefdarstellung.Zeichen(Fp('a')), anzeige.AktuellerText);
    });

    // --- Info-Fenster im Agent ---

    [Fact]
    public void InfoFenster_ZeigtPruefwoerterUndMerktDieWahl() => StaThread.Run(() =>
    {
        PruefAnsicht? gespeichert = null;
        var fenster = new InfoWindow("PC-0815", Fp('c'), PruefAnsicht.Woerter, a => gespeichert = a);

        Assert.Equal(PruefanzeigeTexte.InfoErklaerung, Finde<TextBlock>(fenster, "ErklaerungText").Text);
        Assert.Equal(Pruefdarstellung.VollGruppiert(Fp('c')), Finde<TextBox>(fenster, "PruefnummerBox").Text);

        Finde<RadioButton>(Finde<Pruefanzeige>(fenster, "Anzeige"), "ZeichenKnopf").IsChecked = true;

        Assert.Equal(PruefAnsicht.Zeichen, gespeichert);
    });

    [Fact]
    public void InfoFenster_OhneAusweis_ZeigtHinweisMitLoesungswegStattLeererAnzeige() => StaThread.Run(() =>
    {
        var fenster = new InfoWindow("PC-0815", null, PruefAnsicht.Woerter, _ => { });

        Assert.Equal(PruefanzeigeTexte.InfoOhneAusweis, Finde<TextBlock>(fenster, "ErklaerungText").Text);
        Assert.Equal(Visibility.Collapsed, Finde<Pruefanzeige>(fenster, "Anzeige").Visibility);
    });

    // --- Zulassen ---

    [Fact]
    public void Zulassen_IstOhneVergleichUndBeiNeinGesperrt_NurBeiJaBedienbar_SichererKnopfIstStandard() => StaThread.Run(() =>
    {
        var dialog = new ZulassenDialog(Pc(), Fp('a'));
        var fenster = new ZulassenWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, kontakt: null);
        var zulassen = Finde<Button>(fenster, "ZulassenKnopf");
        var spaeter = Finde<Button>(fenster, "SicherKnopf");

        Assert.Equal("PC-0922 zulassen", Knopftext.Lies(zulassen));
        Assert.Equal(FreigabeTexte.SpaeterEntscheiden, Knopftext.Lies(spaeter));
        Assert.True(spaeter.IsDefault);
        Assert.False(zulassen.IsDefault);
        Assert.False(zulassen.IsEnabled);
        Assert.False(Finde<RadioButton>(fenster, "JaKnopf").IsChecked ?? false);

        Finde<RadioButton>(fenster, "NeinKnopf").IsChecked = true;
        Assert.False(zulassen.IsEnabled);
        Assert.Equal(FreigabeTexte.VergleichFolgeHinweis, Finde<TextBlock>(fenster, "VergleichHinweisText").Text);

        Finde<RadioButton>(fenster, "NichtSehenKnopf").IsChecked = true;
        Assert.False(zulassen.IsEnabled);

        Finde<RadioButton>(fenster, "JaKnopf").IsChecked = true;
        Assert.True(zulassen.IsEnabled);
        Assert.Equal(Visibility.Collapsed, Finde<TextBlock>(fenster, "VergleichHinweisText").Visibility);
    });

    [Fact]
    public void Zulassen_ZeigtProtokollzeileTechnikNurEingeklapptUndKeinFachwort() => StaThread.Run(() =>
    {
        var fenster = new ZulassenWindow(new ZulassenDialog(Pc(), Fp('a')), Nichts, PruefAnsicht.Woerter, _ => { }, null);

        Assert.Equal(FreigabeTexte.Protokollzeile, Finde<TextBlock>(fenster, "ProtokollText").Text);
        Assert.False(Finde<Expander>(fenster, "TechnikBereich").IsExpanded);
        Assert.Equal(Pruefdarstellung.VollGruppiert(Fp('a')), Finde<TextBox>(fenster, "PruefnummerBox").Text);
        Assert.Equal(FreigabeTexte.KennenSieDiesenPc, Finde<TextBlock>(fenster, "KennenSieText").Text);
    });

    [Fact]
    public void WiederZulassen_SicherKnopfHeisstPcGesperrtLassen_BeiGeaendertemAusweisNurMitHaken() => StaThread.Run(() =>
    {
        var dialog = new WiederZulassenDialog(Pc("PC-0311"), Fp('b'), Fp('a'), new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero), "a.leiter");
        var fenster = new ZulassenWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, null);
        var zulassen = Finde<Button>(fenster, "ZulassenKnopf");

        Assert.Equal(FreigabeTexte.PcGesperrtLassen, Knopftext.Lies(Finde<Button>(fenster, "SicherKnopf")));
        Assert.Equal("PC-0311 wieder zulassen", Knopftext.Lies(zulassen));
        Assert.Equal(Visibility.Visible, Finde<StackPanel>(fenster, "AusweisGeaendertBereich").Visibility);

        Finde<RadioButton>(fenster, "JaKnopf").IsChecked = true;
        Assert.False(zulassen.IsEnabled);

        Finde<CheckBox>(fenster, "NeuAufgesetztBox").IsChecked = true;
        Assert.True(zulassen.IsEnabled);
    });

    [Fact]
    public void WiederZulassen_OhneGeaenderteAusweis_ZeigtKeinenHaken() => StaThread.Run(() =>
    {
        var dialog = new WiederZulassenDialog(Pc("PC-0311"), Fp('a'), Fp('a'), null, null);
        var fenster = new ZulassenWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, null);

        Assert.Equal(Visibility.Collapsed, Finde<StackPanel>(fenster, "AusweisGeaendertBereich").Visibility);
        Finde<RadioButton>(fenster, "JaKnopf").IsChecked = true;
        Assert.True(Finde<Button>(fenster, "ZulassenKnopf").IsEnabled);
    });

    // --- Gerät hat sich verändert ---

    [Fact]
    public void GeraetVeraendert_StandardIstGeraetSperren_RueckfrageNenntDieFolge_ZurueckKehrtUm() => StaThread.Run(() =>
    {
        var dialog = new GeraetVeraendertDialog(Pc("PC-0107"), Fp('a'), Fp('b'), null);
        var fenster = new GeraetVeraendertWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, null);
        var sperren = Finde<Button>(fenster, "SperrenKnopf");

        Assert.Equal(FreigabeTexte.GeraetSperren, Knopftext.Lies(sperren));
        Assert.True(sperren.IsDefault);
        Assert.False(Finde<Button>(fenster, "SpaeterKnopf").IsDefault);
        Assert.Equal(FreigabeTexte.NeuesGeraetZulassen, Knopftext.Lies(Finde<Button>(fenster, "NeuesGeraetKnopf")));
        Assert.Equal(Pruefdarstellung.VollGruppiert(Fp('a')), Finde<TextBox>(fenster, "AlteNummer").Text);
        Assert.Equal(Pruefdarstellung.VollGruppiert(Fp('b')), Finde<TextBox>(fenster, "NeueNummer").Text);
        Assert.Contains(Pruefdarstellung.Woerter(Fp('a'))[0], Finde<TextBlock>(fenster, "ZugelassenWar").Text);

        Klicke(sperren);
        Assert.Equal(Visibility.Visible, Finde<Border>(fenster, "RueckfrageRahmen").Visibility);
        Assert.Equal(FreigabeTexte.SperrRueckfrage, Finde<TextBlock>(fenster, "RueckfrageText").Text);
        Assert.Equal(Visibility.Collapsed, Finde<StackPanel>(fenster, "Knoepfe").Visibility);

        Klicke(Finde<Button>(fenster, "ZurueckKnopf"));
        Assert.Equal(Visibility.Collapsed, Finde<Border>(fenster, "RueckfrageRahmen").Visibility);
        Assert.Equal(Visibility.Visible, Finde<StackPanel>(fenster, "Knoepfe").Visibility);
        Assert.Equal(GeraetVeraendertErgebnis.Spaeter, fenster.Ergebnis);
    });

    [Fact]
    public void NeuesGeraet_VerlangtDenHaken_OhneVorauswahl() => StaThread.Run(() =>
    {
        var dialog = new NeuesGeraetDialog(Pc("PC-0107"), Fp('a'), Fp('b'));
        var fenster = new NeuesGeraetWindow(dialog, Nichts, PruefAnsicht.Woerter, null);
        var haken = Finde<CheckBox>(fenster, "Haken");
        var zulassen = Finde<Button>(fenster, "ZulassenKnopf");

        Assert.False(haken.IsChecked ?? false);
        Assert.False(zulassen.IsEnabled);
        Assert.Equal(FreigabeTexte.NeuAufgesetztBestaetigung, Finde<TextBlock>(fenster, "HakenText").Text);

        haken.IsChecked = true;
        Assert.True(zulassen.IsEnabled);
    });

    // --- Sammelzulassung ---

    [Fact]
    public void Sammelzulassung_IstErstNachDerVollstaendigenListeBedienbar_FokusStartetBeiSpaeterEntscheiden() => StaThread.Run(() =>
    {
        var dialog = new SammelzulassungDialog([(Pc("PC-0922"), Fp('a')), (Pc("PC-0933"), Fp('b'))]);
        var fenster = new SammelzulassungWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, null);

        Assert.Equal("2 PCs zulassen", fenster.Title);
        Assert.Equal("Diese 2 PCs zulassen", Knopftext.Lies(Finde<Button>(fenster, "ZulassenKnopf")));
        Assert.True(Finde<Button>(fenster, "SpaeterKnopf").IsDefault);
        Assert.False(Finde<Button>(fenster, "ZulassenKnopf").IsEnabled);
        Assert.Equal(2, ((System.Collections.IEnumerable)Finde<ItemsControl>(fenster, "Liste").ItemsSource).Cast<object>().Count());

        dialog.ListeVollstaendigGesehen = true;
        Assert.True(dialog.ZulassenErlaubt);
    });

    // --- Erstbestätigung ---

    [Fact]
    public void Erstbestaetigung_UebernehmenErstNachJederGeoeffnetenListe_NichtsAendernIstStandard() => StaThread.Run(() =>
    {
        var config = new SharedConfig();
        config.AlarmProfiles.Add(new AlarmProfile { Name = "Feuer" });
        var dialog = ErstbestaetigungDialog.Aus(config, [], [], DateTimeOffset.UtcNow, "1.0.0");
        var fenster = new ErstbestaetigungWindow(dialog, supportKontakt: null);
        var uebernehmen = Finde<Button>(fenster, "UebernehmenKnopf");
        var listen = Finde<StackPanel>(fenster, "Listen").Children.OfType<Expander>().ToList();

        Assert.Equal(5, listen.Count);
        Assert.True(Finde<Button>(fenster, "NichtsKnopf").IsDefault);
        Assert.False(uebernehmen.IsEnabled);
        Assert.StartsWith("Noch nicht geöffnet:", Finde<TextBlock>(fenster, "NochNichtGeoeffnet").Text);

        foreach (var liste in listen.Take(4))
        {
            liste.IsExpanded = true;
        }

        Assert.False(uebernehmen.IsEnabled);

        listen[4].IsExpanded = true;
        Assert.True(uebernehmen.IsEnabled);
        Assert.Equal(Visibility.Collapsed, Finde<TextBlock>(fenster, "NochNichtGeoeffnet").Visibility);
    });

    [Fact]
    public void Erstbestaetigung_WarntVorAenderungenVonNichtAktualisiertenPcs() => StaThread.Run(() =>
    {
        var altId = Guid.NewGuid();
        var verlauf = new[]
        {
            new ConfigHistoryEntry
            {
                ScopeKind = EditScopeKind.Group, ScopeId = Guid.NewGuid(), ChangedAtUtc = DateTimeOffset.UtcNow.AddDays(-1), ChangedByDeviceId = altId, FieldPath = "Gruppe.Name", PreviousConfigSnapshotJson = "{}",
            },
        };
        var pcs = new[] { new DeviceEntry { DeviceId = altId, ComputerName = "PC-ALT", ProgramVersion = "0.46.1" } };
        var dialog = ErstbestaetigungDialog.Aus(new SharedConfig(), verlauf, pcs, DateTimeOffset.UtcNow, "1.0.0");
        var fenster = new ErstbestaetigungWindow(dialog, null);

        Assert.Equal(Visibility.Visible, Finde<Border>(fenster, "AltePcsRahmen").Visibility);
        Assert.Contains("PC-ALT", Finde<TextBlock>(fenster, "AltePcsNamen").Text);
    });
}
