using System.Diagnostics;
using System.IO;
using System.Windows;
using HaelpMi.InstallCreator.Kundendaten;
using HaelpMi.InstallCreator.Updates;

namespace HaelpMi.InstallCreator;

/// <summary>Reiter „Update-Paket“: baut und signiert das kundenneutrale Update-Paket einer Version.</summary>
public partial class MainWindow
{
    private string? _letzterPaketOrdner;

    private void UpdatePaketVorbelegen()
    {
        try
        {
            VersionBox.Text = ProgrammVersionLesen(FindInstallerDirectory());
        }
        catch (Exception ex) when (ex is IOException or System.Xml.XmlException or InvalidOperationException or UnauthorizedAccessException)
        {
            VersionBox.Text = string.Empty;
            VersionFehlerText.Text = "Die Version steht in Directory.Build.props und ließ sich nicht lesen. Bitte sie hier eintragen.";
            VersionFehlerText.Visibility = Visibility.Visible;
        }
        AusgangsversionBox.Text = string.Empty;
    }

    private async void UpdatePaketButton_Click(object sender, RoutedEventArgs e)
    {
        if (!UpdatePaketEingabenPruefen(out var version, out var ausgang))
        {
            return;
        }
        if (_updateQuelle is null)
        {
            ZeigeUpdatePaketFehler("Der Tresor ist in diesem Fenster nicht angemeldet. Bitte den Creator neu starten und bei Vaultwarden anmelden.");
            return;
        }

        UpdatePaketErgebnisPanel.Visibility = Visibility.Collapsed;
        UpdatePaketFehlerText.Visibility = Visibility.Collapsed;
        SetBusy(true);
        try
        {
            var fertig = await UpdatePaketErstellenAsync(new UpdatePaketAuftrag(version, ausgang, UpdateTestkanalCheckBox.IsChecked == true));
            if (fertig is not null)
            {
                _letzterPaketOrdner = Path.GetDirectoryName(fertig.InstallerPfad);
                UpdatePaketDateienText.Text = $"{Path.GetFileName(fertig.InstallerPfad)}{Environment.NewLine}{Path.GetFileName(fertig.ManifestPfad)}";
                UpdatePaketErgebnisPanel.Visibility = Visibility.Visible;
                UpdatePaketOrdnerButton.Focus();
            }
            else if (!_schliessenNachAbbruch)
            {
                ZeigeUpdatePaketFehler("Es wurde kein Update-Paket erstellt. Die Ursache und der nächste Schritt stehen im Protokoll rechts.");
            }
        }
        catch (TresorException ex)
        {
            ZeigeUpdatePaketFehler($"Es wurde kein Update-Paket erstellt: {ex.Message}");
        }
        catch (Exception ex)
        {
            CrashLogger.Log("UpdatePaketButton_Click", ex);
            ZeigeUpdatePaketFehler($"Update-Paket-Erstellung fehlgeschlagen: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
            if (_schliessenNachAbbruch)
            {
                _schliessenNachAbbruch = false;
                Close();
            }
        }
    }

    private bool UpdatePaketEingabenPruefen(out string version, out string ausgang)
    {
        version = VersionBox.Text.Trim();
        ausgang = AusgangsversionBox.Text.Trim();
        string? programmFehler = null;
        var versionFehler = UpdatePaketEingaben.VersionPruefen(version);
        if (versionFehler is null)
        {
            try
            {
                programmFehler = UpdatePaketEingaben.MitProgrammversionPruefen(version, ProgrammVersionLesen(FindInstallerDirectory()));
            }
            catch (Exception ex) when (ex is IOException or System.Xml.XmlException or InvalidOperationException or UnauthorizedAccessException)
            {
                programmFehler = "Directory.Build.props ließ sich nicht lesen. Bitte den Creator aus dem Repo-Ordner starten.";
            }
        }
        versionFehler ??= programmFehler;
        var ausgangFehler = UpdatePaketEingaben.AusgangsversionPruefen(ausgang)
            ?? UpdatePaketEingaben.AusgangsversionGroesserAlsVersion(version, ausgang);
        FeldFehlerZeigen(VersionFehlerText, VersionBox, versionFehler);
        FeldFehlerZeigen(AusgangsversionFehlerText, AusgangsversionBox, ausgangFehler);
        if (versionFehler is not null)
        {
            VersionBox.Focus();
        }
        else if (ausgangFehler is not null)
        {
            AusgangsversionBox.Focus();
        }
        return versionFehler is null && ausgangFehler is null;
    }

    private static void FeldFehlerZeigen(System.Windows.Controls.TextBlock fehlerText, System.Windows.Controls.TextBox feld, string? fehler)
    {
        fehlerText.Text = fehler ?? string.Empty;
        fehlerText.Visibility = fehler is null ? Visibility.Collapsed : Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetHelpText(feld, fehler ?? string.Empty);
    }

    private void ZeigeUpdatePaketFehler(string meldung)
    {
        Log(meldung);
        UpdatePaketFehlerText.Text = meldung;
        UpdatePaketFehlerText.Visibility = Visibility.Visible;
    }

    private async Task<FertigesUpdatePaket?> UpdatePaketErstellenAsync(UpdatePaketAuftrag auftrag)
    {
        Log("--- Update-Paket wird erstellt ---");
        Log($"Version: {auftrag.ProgrammVersion}, kleinste Ausgangsversion: {auftrag.KleinsteAusgangsversion}, Kanal: {(auftrag.IstTest ? "Test" : "produktiv")}");

        var installerDir = FindInstallerDirectory();
        var updateScript = Path.Combine(installerDir, "HaelpMi-Update.iss");
        if (!File.Exists(updateScript))
        {
            Log($"Fehler: {updateScript} wurde nicht gefunden. Bitte den Creator aus dem Repo-Ordner starten.");
            return null;
        }
        var isccPath = await InnoBereitstellenAsync();
        if (isccPath is null)
        {
            return null;
        }

        var ausgabe = Path.Combine(installerDir, "Output");
        var fertig = await UpdatePaketAblauf.ErstellenAsync(auftrag, ausgabe, _updateQuelle!, async zwischen =>
        {
            Log("Schritt 1/2: Payload wird aktualisiert ...");
            if (!await RefreshPayloadAsync(installerDir, auftrag.IstTest))
            {
                Log("Payload-Aktualisierung fehlgeschlagen - Update-Paket wird nicht gebaut.");
                return false;
            }
            Log("Schritt 2/2: Update-Installer wird kompiliert ...");
            var exitCode = await RunIsccAsync(isccPath, installerDir, updateScript, IsccArgumente.Update(zwischen));
            if (exitCode != 0)
            {
                Log($"Update-Installer-Kompilierung fehlgeschlagen (ISCC-Exitcode {exitCode}).");
                return false;
            }
            Log("Manifest wird signiert (Schlüssel kommt aus Vaultwarden) ...");
            return !_schliessenNachAbbruch;
        });
        if (fertig is null)
        {
            return null;
        }

        Log($"Update-Paket erstellt (Schlüsselkennung {fertig.SchluesselKennung}): {fertig.InstallerPfad} und {fertig.ManifestPfad}");
        return fertig;
    }

    private void UpdatePaketOrdnerButton_Click(object sender, RoutedEventArgs e)
    {
        if (_letzterPaketOrdner is not null && Directory.Exists(_letzterPaketOrdner))
        {
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { _letzterPaketOrdner }, UseShellExecute = true });
        }
    }
}
