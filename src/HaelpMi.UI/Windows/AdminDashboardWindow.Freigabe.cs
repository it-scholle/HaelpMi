using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Runtime;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>Zulassen, Sperren und die Spalte „Zulassung“ im Geräte-Tab (#321, Mockup Abschnitt 2 bis 5).</summary>
public partial class AdminDashboardWindow
{
    private sealed record FreigabeSpalte(System.Windows.Media.Geometry? Symbol, string SymbolName, string Text, FontWeight Gewicht, string AktionText, bool HatAktion, string AktionKurz = "");

    private sealed record AenderungsAnzeige(string Zeit, string Wer, string Was, string Details, bool HatDetails)
    {
        public string Lesename => $"{Zeit}, {Wer}: {Was}";
    }


    private SharedConfig _freigabeKonfiguration = new();
    private readonly Dictionary<Guid, FreigabeZustand> _freigabeZustaende = new();
    private readonly Dictionary<Guid, Fingerabdruck> _gemeldet = new();
    private readonly Dictionary<Guid, DateTimeOffset> _erstBemerkt = new();
    private bool _gemeldeteLaeuft;

    private System.Windows.Media.Geometry? Symbolform(string name) => FindResource("Icon." + name) as System.Windows.Media.Geometry;

    private FreigabeSpalte FreigabeSpalteFuer(DeviceEntry geraet, bool istEigenerPc)
    {
        if (geraet.Removed)
        {
            _freigabeZustaende.Remove(geraet.DeviceId);
            return new FreigabeSpalte(Symbolform("Minus"), "deinstalliert", "deinstalliert", FontWeights.Normal, string.Empty, false);
        }

        var zustand = GeraeteFreigabe.Ermittle(_freigabeKonfiguration, geraet, _gemeldet.TryGetValue(geraet.DeviceId, out var f) ? f : null, istEigenerPc);
        _freigabeZustaende[geraet.DeviceId] = zustand;
        if (zustand == FreigabeZustand.GeraetVeraendert)
        {
            _erstBemerkt.TryAdd(geraet.DeviceId, DateTimeOffset.UtcNow);
        }
        else
        {
            _erstBemerkt.Remove(geraet.DeviceId);
        }

        var symbol = zustand switch
        {
            FreigabeZustand.Zugelassen or FreigabeZustand.AdminGeraet => Symbolform("CircleCheck"),
            FreigabeZustand.NochNichtZugelassen => Symbolform("CircleAlert"),
            _ => Symbolform("X"),
        };
        var knopf = _context.KannZulassen() ? FreigabeTexte.Aktionsknopf(zustand, geraet.ComputerName) : string.Empty;
        return new FreigabeSpalte(
            symbol, FreigabeTexte.Symbolname(zustand), FreigabeTexte.Anzeigename(zustand),
            zustand is FreigabeZustand.GeraetVeraendert or FreigabeZustand.Gesperrt ? FontWeights.Bold : FontWeights.Normal,
            knopf, knopf.Length > 0, knopf.Length > 0 ? FreigabeTexte.AktionsknopfKurz(zustand) : string.Empty);
    }

    private void VerifiziertHilfeKnopf_Click(object sender, RoutedEventArgs e) =>
        VerifiziertHilfePopup.IsOpen = !VerifiziertHilfePopup.IsOpen;

    private void SetzeVerifiziertKopf()
    {
        VerifiziertSpaltenkopf.Text = FreigabeTexte.SpalteVerifiziert;
        VerifiziertHilfeText.Text = FreigabeTexte.SpalteVerifiziertErklaerung;
        System.Windows.Automation.AutomationProperties.SetName(VerifiziertHilfeKnopf, $"Was bedeutet „{FreigabeTexte.SpalteVerifiziert}“?");
        System.Windows.Automation.AutomationProperties.SetHelpText(VerifiziertHilfeKnopf, FreigabeTexte.SpalteVerifiziertErklaerung);
    }

    private void RefreshFreigabeHinweise(List<DeviceEntry> geraete, DeviceEntry eigenerPc)
    {
        SetzeVerifiziertKopf();
        var kannZulassen = _context.KannZulassen();
        var zaehlbar = geraete.Where(g => g.DeviceId != eigenerPc.DeviceId && !g.Removed).Select(g => _freigabeZustaende.GetValueOrDefault(g.DeviceId)).ToList();
        var offen = zaehlbar.Count(z => z == FreigabeZustand.NochNichtZugelassen);
        var veraendert = zaehlbar.Count(z => z == FreigabeZustand.GeraetVeraendert);

        if (FreigabeTexte.Hinweis(offen, veraendert) is { } hinweis)
        {
            FreigabeHinweisRahmen.Visibility = Visibility.Visible;
            FreigabeHinweisRahmen.BorderBrush = (System.Windows.Media.Brush)FindResource(hinweis.Achtung ? "DangerBrush" : "HairlineBrush");
            FreigabeHinweisSymbol.Tag = FindResource(hinweis.Achtung ? "Icon.CircleAlert" : "Icon.Info");
            System.Windows.Automation.AutomationProperties.SetName(FreigabeHinweisSymbol, hinweis.Achtung ? "Achtung" : "Hinweis");
            FreigabeHinweisText.Text = hinweis.Text;
        }
        else
        {
            FreigabeHinweisRahmen.Visibility = Visibility.Collapsed;
        }

        NurAdminHinweis.Text = FreigabeTexte.NurMitAdminRechten;
        NurAdminHinweis.Visibility = kannZulassen ? Visibility.Collapsed : Visibility.Visible;

        var sammel = kannZulassen && GeraeteFreigabe.SammelzulassungAngeboten(offen);
        SammelzulassungKnopf.Visibility = sammel ? Visibility.Visible : Visibility.Collapsed;
        Knopftext.Setze(SammelzulassungKnopf, FreigabeTexte.SammelKnopf(offen));
        var sammelHinweis = kannZulassen ? GeraeteFreigabe.SammelHinweis(offen) : null;
        SammelHinweisText.Text = sammelHinweis ?? string.Empty;
        SammelHinweisText.Visibility = sammelHinweis is null ? Visibility.Collapsed : Visibility.Visible;

        var gesperrt = _context.LadeGesperrtenUnterzeichner();
        GesperrterUnterzeichnerRahmen.Visibility = gesperrt is null ? Visibility.Collapsed : Visibility.Visible;
        if (gesperrt is not null)
        {
            GesperrterUnterzeichnerText.Text = FreigabeTexte.VonGesperrtemPc(gesperrt.PcName, gesperrt.Zeitpunkt) + " " + FreigabeTexte.OhneEigeneIt(_context.SupportKontakt);
            GesperrterUnterzeichnerTechnik.Text = FreigabeTexte.VonGesperrtemPcTechnik;
        }

        var eigenerStand = LiveIdentityFactory.CurrentProgramVersion;
        var betroffene = AltgeraeteGroesse.ZuGross(_freigabeKonfiguration) ? AltgeraeteGroesse.Betroffene(geraete.Where(g => g.DeviceId != eigenerPc.DeviceId), eigenerStand) : [];
        NochNichtAktualisiertRahmen.Visibility = betroffene.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (betroffene.Count > 0)
        {
            NochNichtAktualisiertText.Text = FreigabeTexte.NochNichtAktualisiert(betroffene.Count);
            NochNichtAktualisiertListe.Text = string.Join("\n", betroffene.Select(g => $"{g.ComputerName} – {(string.IsNullOrWhiteSpace(g.RoomName) ? "kein Raum" : g.RoomName)}"));
            NochNichtAktualisiertTechnik.Text = FreigabeTexte.NochNichtAktualisiertTechnik;
        }

        RefreshAenderungen(geraete);
    }

    private void RefreshAenderungen(List<DeviceEntry>? geraete = null)
    {
        geraete ??= _context.LoadDevices().Append(_context.LoadOwnDevice()).ToList();
        var zeilen = AenderungsListe.Baue(_context.LoadConfig(), _context.LadeVerlauf(), geraete);
        AenderungenListe.ItemsSource = zeilen
            .Select(z => new AenderungsAnzeige($"{z.ZeitpunktUtc.ToLocalTime():dd.MM.yyyy HH:mm}", z.Wer, z.Was, z.Details, z.Details.Length > 0))
            .ToList();
    }

    private void AenderungenAnsehenKnopf_Click(object sender, RoutedEventArgs e) => MainTabControl.SelectedItem = AenderungenTabItem;

    /// <summary>
    /// Fragt die bereits zugelassenen PCs nach ihrem aktuellen Ausweis, damit eine Veränderung auffällt. Läuft nur, wenn die Person den
    /// Geräte-Tab öffnet (kein Hintergrund-Abfragen im Leerlauf, AGENTS.md Teil B).
    /// </summary>
    private async Task AktualisiereGemeldeteAsync()
    {
        if (_gemeldeteLaeuft || _freigabeKonfiguration.DeviceDirectory.Count == 0)
        {
            return;
        }

        _gemeldeteLaeuft = true;
        try
        {
            var eigeneId = _context.LoadOwnDevice().DeviceId;
            var ziele = _context.LoadDevices()
                .Where(d => d.DeviceId != eigeneId && !d.Removed && _freigabeKonfiguration.DeviceDirectory.ContainsKey(d.DeviceId))
                .ToList();
            var antworten = await Task.WhenAll(ziele.Select(async d => (d.DeviceId, Fingerabdruck: await _context.HoleGeraeteschluessel(d))));
            foreach (var (id, fingerabdruck) in antworten)
            {
                if (fingerabdruck is { } f)
                {
                    _gemeldet[id] = f;
                }
                else
                {
                    _gemeldet.Remove(id);
                }
            }
        }
        finally
        {
            _gemeldeteLaeuft = false;
        }

        RefreshDevicesTab();
    }

    private bool _freigabeLaeuft;

    private async void FreigabeAktion_Click(object sender, RoutedEventArgs e)
    {
        if (_freigabeLaeuft)
        {
            return;
        }

        if (sender is not Button { Tag: Guid geraeteId } || _context.LoadDevices().FirstOrDefault(d => d.DeviceId == geraeteId) is not { } geraet)
        {
            return;
        }

        _freigabeLaeuft = true;
        try
        {
            switch (_freigabeZustaende.GetValueOrDefault(geraeteId))
            {
                case FreigabeZustand.NochNichtZugelassen:
                    await ZulassenAsync(geraet);
                    break;
                case FreigabeZustand.GeraetVeraendert:
                    await WarnungAnsehenAsync(geraet);
                    break;
                case FreigabeZustand.Gesperrt:
                    await WiederZulassenAsync(geraet);
                    break;
            }
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(this, "Verifizieren und Sperren", ex);
        }
        finally
        {
            Mouse.OverrideCursor = null;
            _freigabeLaeuft = false;
        }

        RefreshDevicesTab();
    }

    private async Task<Fingerabdruck?> HoleOderMeldeAsync(DeviceEntry geraet)
    {
        Mouse.OverrideCursor = Cursors.Wait;
        var f = await _context.HoleGeraeteschluessel(geraet);
        Mouse.OverrideCursor = null;
        if (f is null)
        {
            MessageBox.Show(this, FreigabeTexte.PcAntwortetNicht, $"{geraet.ComputerName} antwortet nicht", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        return f;
    }

    private async Task ZulassenAsync(DeviceEntry geraet)
    {
        if (await HoleOderMeldeAsync(geraet) is not { } gemeldet)
        {
            return;
        }

        var dialog = new ZulassenDialog(GeraeteAnzeige.Aus(geraet), gemeldet);
        if (new ZulassenWindow(dialog, _context.FuehreZulassungAus, _context.LadeAnsicht(), _context.SpeichereAnsicht, _context.SupportKontakt) { Owner = this }.ShowDialog() == true)
        {
            _gemeldet[geraet.DeviceId] = gemeldet;
        }
    }

    private async Task WiederZulassenAsync(DeviceEntry geraet)
    {
        if (await HoleOderMeldeAsync(geraet) is not { } gemeldet)
        {
            return;
        }

        var status = _freigabeKonfiguration.DeviceStatus.GetValueOrDefault(geraet.DeviceId);
        Fingerabdruck? beimSperren = Fingerabdruck.TryParse(status?.BlockedFingerprint, out var f) ? f : null;
        var sperre = _freigabeKonfiguration.DeviceApprovalLog.Entries
            .LastOrDefault(e => e.DeviceId == geraet.DeviceId && e.Action == DeviceApprovalAction.Block);
        var von = sperre is null ? null : string.IsNullOrWhiteSpace(sperre.ActorUser) ? sperre.ActorDeviceName : sperre.ActorUser;
        var dialog = new WiederZulassenDialog(GeraeteAnzeige.Aus(geraet), gemeldet, beimSperren, status?.BlockedSetAtUtc, von);
        if (new ZulassenWindow(dialog, _context.FuehreZulassungAus, _context.LadeAnsicht(), _context.SpeichereAnsicht, _context.SupportKontakt) { Owner = this }.ShowDialog() == true)
        {
            _gemeldet[geraet.DeviceId] = gemeldet;
        }
    }

    private async Task WarnungAnsehenAsync(DeviceEntry geraet)
    {
        if (await HoleOderMeldeAsync(geraet) is not { } gemeldet
            || !_freigabeKonfiguration.DeviceDirectory.TryGetValue(geraet.DeviceId, out var zugelassenText)
            || !Fingerabdruck.TryParse(zugelassenText, out var zugelassen))
        {
            return;
        }

        _gemeldet[geraet.DeviceId] = gemeldet;
        var dialog = new GeraetVeraendertDialog(GeraeteAnzeige.Aus(geraet), zugelassen, gemeldet, _erstBemerkt.TryGetValue(geraet.DeviceId, out var seit) ? seit : null);
        new GeraetVeraendertWindow(dialog, _context.FuehreZulassungAus, _context.LadeAnsicht(), _context.SpeichereAnsicht, _context.SupportKontakt) { Owner = this }.ShowDialog();
    }

    private async void SammelzulassungKnopf_Click(object sender, RoutedEventArgs e)
    {
        if (_freigabeLaeuft)
        {
            return;
        }

        _freigabeLaeuft = true;
        try
        {
            var offene = _context.LoadDevices()
                .Where(d => _freigabeZustaende.GetValueOrDefault(d.DeviceId) == FreigabeZustand.NochNichtZugelassen)
                .ToList();
            if (!GeraeteFreigabe.SammelzulassungAngeboten(offene.Count))
            {
                return;
            }

            Mouse.OverrideCursor = Cursors.Wait;
            var antworten = await Task.WhenAll(offene.Select(async d => (Geraet: d, Fingerabdruck: await _context.HoleGeraeteschluessel(d))));
            Mouse.OverrideCursor = null;
            var erreicht = antworten.Where(a => a.Fingerabdruck is not null).Select(a => (GeraeteAnzeige.Aus(a.Geraet), a.Fingerabdruck!.Value)).ToList();
            var stumm = antworten.Where(a => a.Fingerabdruck is null).Select(a => a.Geraet.ComputerName).ToList();
            if (stumm.Count > 0)
            {
                MessageBox.Show(this, $"{string.Join(", ", stumm)}: {FreigabeTexte.PcAntwortetNicht}", "Ein PC antwortet nicht", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            if (erreicht.Count > 0)
            {
                new SammelzulassungWindow(new SammelzulassungDialog(erreicht), _context.FuehreZulassungAus, _context.LadeAnsicht(), _context.SpeichereAnsicht, _context.SupportKontakt) { Owner = this }.ShowDialog();
            }
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(this, "Alle angezeigten verifizieren", ex);
        }
        finally
        {
            Mouse.OverrideCursor = null;
            _freigabeLaeuft = false;
        }

        RefreshDevicesTab();
    }
}
