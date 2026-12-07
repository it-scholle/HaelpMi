using System.IO;
using System.Windows;
using HaelpMi.InstallCreator.Kundendaten;
using UserControl = System.Windows.Controls.UserControl;

namespace HaelpMi.InstallCreator;

/// <summary>
/// Anmeldung am Tresor samt erstem Laden der Kundendaten. Eigenes Control, damit es ohne Änderung am
/// Ablauf in einem Fenster oder direkt im Hauptfenster sitzen kann.
/// </summary>
public partial class AnmeldeAnsicht : UserControl
{
    private static readonly TimeSpan BwZeitlimit = TimeSpan.FromSeconds(90);

    // Reihenfolge wie die Einträge in FaktorBox.
    private static readonly ZweiterFaktor[] Faktoren = [ZweiterFaktor.AuthenticatorApp, ZweiterFaktor.EMail, ZweiterFaktor.YubiKey];

    private Einstellungen _einstellungen;
    private string? _programm;

    public AnmeldeAnsicht()
    {
        InitializeComponent();
        _einstellungen = Einstellungen.Laden(Einstellungen.StandardOrdner);
        ServerBox.Text = _einstellungen.ServerAdresse;
        CliPruefen();
        Loaded += (_, _) => (ServerBox.Text.Length == 0 ? ServerBox : EmailBox).Focus();
    }

    public event EventHandler? Angemeldet;
    public event EventHandler? Abgebrochen;

    public bool Beschaeftigt { get; private set; }
    public string ServerAdresse { get; private set; } = string.Empty;

    /// <summary>Gesetzt ab dem ersten Anmeldeversuch, damit beim Beenden immer abgemeldet wird.</summary>
    internal BwTresor? Tresor { get; private set; }
    internal KundenSpeicher? Speicher { get; private set; }

    private string? CliPruefen()
    {
        var programm = BwProzess.Finden(
            Environment.GetEnvironmentVariable("PATH"), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        CliFehltPanel.Visibility = programm is null ? Visibility.Visible : Visibility.Collapsed;
        AnmeldenButton.IsEnabled = programm is not null;
        return programm;
    }

    private void ErneutPruefenButton_Click(object sender, RoutedEventArgs e) =>
        StatusText.Text = CliPruefen() is null ? "Die Bitwarden-CLI wurde noch nicht gefunden." : "Bitwarden-CLI gefunden.";

    private void BeendenButton_Click(object sender, RoutedEventArgs e)
    {
        if (Beschaeftigt)
        {
            AnmeldungAbbrechen();
        }
        else
        {
            Abgebrochen?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void AnmeldungAbbrechen() => Tresor?.Abbrechen();

    private async void AnmeldenButton_Click(object sender, RoutedEventArgs e)
    {
        if (CliPruefen() is not { } programm)
        {
            return;
        }

        BeschaeftigtSetzen(true, "Anmeldung läuft. Das dauert einige Sekunden …");
        var erfolgreich = false;
        try
        {
            await AnmeldenAsync(programm);
            erfolgreich = true;
        }
        catch (ZweiterFaktorException ex)
        {
            FaktorPanel.Visibility = Visibility.Visible;
            StatusText.Text = ex.Message;
        }
        catch (TresorException ex)
        {
            StatusText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            CrashLogger.Log("Anmeldung", ex);
            StatusText.Text = $"Unerwarteter Fehler bei der Anmeldung: {ex.Message}";
        }
        finally
        {
            CodeBox.Clear();
            BeschaeftigtSetzen(false, StatusText.Text);
        }

        if (erfolgreich)
        {
            PasswortBox.Clear();
            Angemeldet?.Invoke(this, EventArgs.Empty);
        }
        else if (FaktorPanel.Visibility == Visibility.Visible)
        {
            CodeBox.Focus();
        }
    }

    private async Task AnmeldenAsync(string programm)
    {
        if (Tresor is not { } tresor || _programm != programm)
        {
            tresor = new BwTresor(new BwProzess(programm, Path.GetTempPath(), _einstellungen.GeraeteId, BwZeitlimit));
            (Tresor, _programm) = (tresor, programm);
        }
        ZweiterFaktor? faktor = FaktorPanel.Visibility == Visibility.Visible ? Faktoren[FaktorBox.SelectedIndex] : null;
        await tresor.AnmeldenAsync(ServerBox.Text, EmailBox.Text, PasswortBox.Password, faktor, CodeBox.Text);
        ServerAdresse = BwTresor.AdresseNormalisieren(ServerBox.Text)!;
        AdresseMerken();

        StatusText.Text = "Angemeldet. Kundendaten werden geladen …";
        var speicher = new KundenSpeicher(tresor);
        await speicher.LadenAsync();
        if (!speicher.EintragVorhanden)
        {
            if (!NeuanlageBestaetigen())
            {
                throw new TresorException("In diesem Konto liegen keine Kundendaten. Bitte Adresse und E-Mail prüfen.");
            }
            speicher.NeuanlageErlauben();
        }
        Speicher = speicher;
    }

    private bool NeuanlageBestaetigen() => System.Windows.MessageBox.Show(Window.GetWindow(this)!,
        $"In diesem Konto liegen noch keine Kundendaten ({EmailBox.Text.Trim()}, {ServerAdresse}).{Environment.NewLine}{Environment.NewLine}"
        + "Beim allerersten Start ist das richtig. Übernimm dann zuerst die alten Daten (Reiter „Kundendaten“), bevor du Installer für Bestandskunden erstellst. Hast du hier schon mit dem Install-Creator gearbeitet, wähle „Nein“ und prüfe in Vaultwarden, "
        + $"ob der Eintrag „{BwTresor.EintragName}“ umbenannt wurde. Sonst bekämen deine Kunden neue Schlüssel, und ihre Lizenzen würden ungültig."
        + $"{Environment.NewLine}{Environment.NewLine}Neu beginnen?",
        "Keine Kundendaten gefunden", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void AdresseMerken()
    {
        try
        {
            _einstellungen = _einstellungen with { ServerAdresse = ServerAdresse };
            _einstellungen.Speichern(Einstellungen.StandardOrdner);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Kein Grund, die Anmeldung abzubrechen: Beim nächsten Start ist die Adresse neu einzugeben.
            CrashLogger.Log("Server-Adresse merken", ex);
        }
    }

    private void BeschaeftigtSetzen(bool beschaeftigt, string status)
    {
        Beschaeftigt = beschaeftigt;
        EingabePanel.IsEnabled = !beschaeftigt;
        AnmeldenButton.IsEnabled = !beschaeftigt;
        BeendenButton.Content = beschaeftigt ? "Abbrechen" : "Beenden";
        Fortschritt.Visibility = beschaeftigt ? Visibility.Visible : Visibility.Collapsed;
        StatusText.Text = status;
    }
}
