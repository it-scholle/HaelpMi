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

    // --- Info-Fenster und Fenster „Gerät verifizieren“ im Agent ---

    [Fact]
    public void InfoFenster_ZeigtNurPcNameUndVersion_KeineCodes() => StaThread.Run(() =>
    {
        var fenster = new InfoWindow("PC-0815", "1.2.3");

        Assert.Equal("PC-0815", Finde<TextBlock>(fenster, "PcText").Text);
        Assert.Equal("Version: 1.2.3", Finde<TextBlock>(fenster, "VersionText").Text);
        Assert.Null(fenster.FindName("Anzeige"));
        Assert.Null(fenster.FindName("PruefnummerBox"));
    });

    [Fact]
    public void VerifizierenFenster_ZeigtCodesUndVollstaendigePruefsummeUndMerktDieWahl() => StaThread.Run(() =>
    {
        PruefAnsicht? gespeichert = null;
        var fenster = new VerifizierenWindow("PC-0815", Fp('c'), PruefAnsicht.Woerter, a => gespeichert = a);

        Assert.Equal(FreigabeTexte.VollstaendigePruefsumme + ":", Finde<TextBlock>(fenster, "PruefsummeUeberschrift").Text);
        Assert.Equal(Pruefdarstellung.VollGruppiert(Fp('c')), Finde<TextBox>(fenster, "PruefnummerBox").Text);
        Assert.Equal(FreigabeTexte.Schliessen, Knopftext.Lies(Finde<Button>(fenster, "CloseButton")));

        Finde<RadioButton>(Finde<Pruefanzeige>(fenster, "Anzeige"), "ZeichenKnopf").IsChecked = true;

        Assert.Equal(PruefAnsicht.Zeichen, gespeichert);
    });

    [Fact]
    public void VerifizierenFenster_OhneAusweis_ZeigtHinweisMitLoesungswegStattLeererAnzeige() => StaThread.Run(() =>
    {
        var fenster = new VerifizierenWindow("PC-0815", null, PruefAnsicht.Woerter, _ => { });

        Assert.Equal(FreigabeTexte.VerifizierenOhneAusweis, Finde<TextBlock>(fenster, "ErklaerungText").Text);
        Assert.Equal(Visibility.Collapsed, Finde<Pruefanzeige>(fenster, "Anzeige").Visibility);
        Assert.Equal(Visibility.Collapsed, Finde<StackPanel>(fenster, "PruefsummeBereich").Visibility);
    });

    // --- Verifizieren ---

    [Fact]
    public void Verifizieren_HatNurBestaetigenUndSchliessen_SichererKnopfIstStandard_KeineAuswahl() => StaThread.Run(() =>
    {
        var dialog = new ZulassenDialog(Pc(), Fp('a'));
        var fenster = new ZulassenWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, kontakt: null);
        var bestaetigen = Finde<Button>(fenster, "ZulassenKnopf");
        var schliessen = Finde<Button>(fenster, "SicherKnopf");

        Assert.Equal(FreigabeTexte.Bestaetigen, Knopftext.Lies(bestaetigen));
        Assert.Equal(FreigabeTexte.Schliessen, Knopftext.Lies(schliessen));
        Assert.True(schliessen.IsDefault);
        Assert.True(schliessen.IsCancel);
        Assert.False(bestaetigen.IsDefault);
        Assert.True(bestaetigen.IsEnabled); // Codes sind angezeigt
        Assert.Null(fenster.FindName("JaKnopf"));
        Assert.Null(fenster.FindName("TechnikBereich"));
        Assert.Equal(Pruefdarstellung.VollGruppiert(Fp('a')), Finde<TextBox>(fenster, "PruefnummerBox").Text);
        Assert.Equal(FreigabeTexte.VollstaendigePruefsumme + ":", Finde<TextBlock>(fenster, "PruefsummeUeberschrift").Text);
        Assert.Equal(FreigabeTexte.AmPcStehenDiePruefwoerter, Finde<TextBlock>(fenster, "AmPcText").Text);
    });

    [Fact]
    public void WiederVerifizieren_BeiGeaendertemAusweis_NurMitHaken() => StaThread.Run(() =>
    {
        var dialog = new WiederZulassenDialog(Pc("PC-0311"), Fp('b'), Fp('a'), new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero), "a.leiter");
        var fenster = new ZulassenWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, null);
        var bestaetigen = Finde<Button>(fenster, "ZulassenKnopf");

        Assert.Equal(FreigabeTexte.Schliessen, Knopftext.Lies(Finde<Button>(fenster, "SicherKnopf")));
        Assert.Equal(Visibility.Visible, Finde<StackPanel>(fenster, "AusweisGeaendertBereich").Visibility);
        Assert.False(bestaetigen.IsEnabled);

        Finde<CheckBox>(fenster, "NeuAufgesetztBox").IsChecked = true;
        Assert.True(bestaetigen.IsEnabled);
    });

    [Fact]
    public void WiederVerifizieren_OhneGeaenderteAusweis_ZeigtKeinenHaken() => StaThread.Run(() =>
    {
        var dialog = new WiederZulassenDialog(Pc("PC-0311"), Fp('a'), Fp('a'), null, null);
        var fenster = new ZulassenWindow(dialog, Nichts, PruefAnsicht.Woerter, _ => { }, null);

        Assert.Equal(Visibility.Collapsed, Finde<StackPanel>(fenster, "AusweisGeaendertBereich").Visibility);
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

        Assert.Equal("2 PCs verifizieren", fenster.Title);
        Assert.Equal("Diese 2 PCs verifizieren", Knopftext.Lies(Finde<Button>(fenster, "ZulassenKnopf")));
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
