using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml.Linq;
using HaelpMi.InstallCreator.Controls;
using HaelpMi.InstallCreator.Kundendaten;
using HaelpMi.InstallCreator.Licensing;

namespace HaelpMi.InstallCreator;

/// <summary>
/// Ruft ISCC.exe (Inno Setup 6) für HaelpMi-Admin.iss auf. Baut absichtlich AUSSCHLIESSLICH
/// den Admin-Installer (Nutzerwunsch) - der bringt einen Bausatz (Skripte + Nutzlast +
/// einen mitgelieferten Inno-Setup-Compiler) mit hinein, aus dem das Admin-Dashboard beim
/// Kunden später selbst, beliebig oft, einen passenden User-Installer exportiert (siehe
/// HaelpMiCommon.iss.inc [Files]/HaelpMiAdminInstall und AdminDashboardWindow "User-
/// Installer exportieren"). Ein separates "User-Installer erstellen" gibt es hier bewusst
/// nicht mehr - der Sysadmin bekommt vom Anbieter nur die eine Admin-Installer-Datei.
/// </summary>
public partial class MainWindow : Window
{
    private readonly KundenSpeicher _speicher;
    private readonly string _serverAdresse;
    private CustomerListItem? _selectedLicenseCustomer;
    private bool _installerWirdGebaut;
    private bool _schliessenNachAbbruch;
    private Process? _buildProzess;
    private string _vorgeschlageneNummer = string.Empty;

    internal MainWindow(KundenSpeicher speicher, string serverAdresse)
    {
        _speicher = speicher;
        _serverAdresse = serverAdresse;
        InitializeComponent();

        // Kein ProjectReference auf HaelpMi.Core (siehe .csproj), daher hier lokal statt
        // LiveIdentityFactory.CurrentProgramVersion.
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        VersionText.Text = $"v{version}";

        // Nutzerwunsch 20.08.2026: Standardname für Testinstallationen ist immer
        // "TG<Version>" (z. B. "TG0.16.3") - Test-Installer ist ohnehin der Standardzustand
        // (TestInstallerCheckBox.IsChecked="True" in der XAML), dieses Feld dient in diesem
        // Zustand als Test-Bezeichnung (siehe BuildAdminInstallerAsync). Bleibt ein normaler
        // Textvorschlag, der Nutzer kann ihn wie bisher jederzeit überschreiben.
        CustomerNameBox.Text = $"TG{version}";

        // Vorschlagswert, vom Nutzer bei Bedarf überschreibbar. Test- und Produktivinstaller
        // haben getrennte Nummernreihen.
        NummerVorschlagen();

        // Erst nach dem obigen Initialwert verdrahtet (nicht per XAML Checked=/Unchecked=) -
        // CheckBox.IsChecked="True" in der XAML würde das Event sonst schon während
        // InitializeComponent() auslösen, bevor CustomerNumberBox überhaupt existiert.
        TestInstallerCheckBox.Checked += TestInstallerCheckBox_Changed;
        TestInstallerCheckBox.Unchecked += TestInstallerCheckBox_Changed;

        KundendatenAnzeigen();
        AltdatenHinweisPanel.Visibility = Altdaten.Vorhanden(Altdaten.StandardOrdner) ? Visibility.Visible : Visibility.Collapsed;
        Closing += MainWindow_Closing;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_schliessenNachAbbruch && _installerWirdGebaut)
        {
            // Schon bestätigt; das Fenster schließt sich nach dem Aufräumen selbst.
            e.Cancel = true;
            return;
        }

        if (_installerWirdGebaut && System.Windows.MessageBox.Show(
                "Es wird gerade ein Installer erstellt. Beim Schließen wird das abgebrochen. Trotzdem schließen?",
                "HälpMi Install-Creator", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }

        // Erst aufräumen lassen: BuildAdminButton_Click schließt das Fenster, sobald der Zwischenstand gelöscht ist.
        // Erneut prüfen, weil der Build während der Rückfrage fertig geworden sein kann.
        if (_installerWirdGebaut)
        {
            e.Cancel = true;
            _schliessenNachAbbruch = true;
            Log("Wird abgebrochen. Das Fenster schließt sich gleich ...");
            BuildProzessBeenden();
        }
        else if (_speicher.Beschaeftigt)
        {
            e.Cancel = true;
            System.Windows.MessageBox.Show("Die Kundendaten werden gerade mit Vaultwarden abgeglichen. Bitte einen Moment warten und dann schließen.",
                "HälpMi Install-Creator", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void BuildProzessBeenden()
    {
        try
        {
            _buildProzess?.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException)
        {
            // Bereits beendet; der nächste Schritt startet wegen _schliessenNachAbbruch nicht mehr.
        }
    }

    // Issue #43: beim Umschalten Test-/Produktivinstaller neu vorschlagen, da beide Reihen
    // getrennt nummeriert sind (T0001+ bzw. 10001+) - überschreibt einen manuell eingetragenen
    // Wert, ist aber genau der Moment, in dem der bisherige Vorschlag ohnehin nicht mehr passt.
    private void TestInstallerCheckBox_Changed(object sender, RoutedEventArgs e) => NummerVorschlagen();

    private void NummerVorschlagen()
    {
        var isTestInstaller = TestInstallerCheckBox.IsChecked == true;
        _vorgeschlageneNummer = KundenDaten.NummerAnzeigen(_speicher.Daten.Bereich(isTestInstaller).NaechsteNummer(), isTestInstaller);
        CustomerNumberBox.Text = _vorgeschlageneNummer;
    }

    /// <summary>Lässt eine selbst eingetragene Nummer stehen.</summary>
    private void NummernvorschlagAktualisieren()
    {
        if (CustomerNumberBox.Text == _vorgeschlageneNummer)
        {
            NummerVorschlagen();
        }
    }

    // Feld zeigt/akzeptiert bei Test-Installern das T-Präfix (reine Anzeige-/Eingabekonvention,
    // siehe KundenDaten.NummerAnzeigen) - die intern/in deployment.json verwendete Kundennummer bleibt numerisch.
    private static bool TryParseCustomerNumberText(string text, out int customerNumber)
    {
        var trimmed = text.Trim();
        if (trimmed.Length > 0 && (trimmed[0] == 'T' || trimmed[0] == 't'))
        {
            trimmed = trimmed[1..];
        }
        return int.TryParse(trimmed, out customerNumber);
    }

    private void GeneratePasswordButton_Click(object sender, RoutedEventArgs e) =>
        PasswordBox.Password = GenerateRandomPassword();

    // Keine 0/O/1/l/I - vermeidet Verwechslungen, wenn das Passwort per Telefon/Zettel an
    // den Kunden weitergegeben wird.
    private static string GenerateRandomPassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        const int length = 20;

        var builder = new StringBuilder(length);
        foreach (var b in RandomNumberGenerator.GetBytes(length))
        {
            builder.Append(alphabet[b % alphabet.Length]);
        }
        return builder.ToString();
    }

    private async void CopyPasswordButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(PasswordBox.Password))
        {
            return;
        }

        // Siehe ClipboardCopier-Klassenkommentar: TryCopyAsync blockiert das UI nicht mehr,
        // Knopf während des Wartens deaktivieren, damit kein Doppelklick zwei Versuche
        // gegeneinander laufen lässt.
        var password = PasswordBox.Password;
        CopyPasswordButton.IsEnabled = false;
        var (success, errorCode) = await ClipboardCopier.TryCopyAsync(password);
        CopyPasswordButton.IsEnabled = true;

        if (success)
        {
            Log("Passwort in die Zwischenablage kopiert.");
            return;
        }

        // "Anzeigen"-Knopf ist der Fallback - WPFs PasswordBox blockt Strg+C absichtlich
        // (Schutz gegen Mitlesen), "manuell markieren/kopieren" war daher vorher nie
        // umsetzbar. Nutzer soll wissen, dass das Passwort NICHT sicher kopiert wurde.
        var message = $"Kopieren in die Zwischenablage fehlgeschlagen (HRESULT 0x{errorCode:X8}) - die Zwischenablage bleibt von einem anderen Prozess blockiert (z. B. VM-Zwischenablage-Synchronisation). Über den \"Anzeigen\"-Knopf lässt sich das Passwort anzeigen und stattdessen von Hand markieren/kopieren.";
        Log(message);
        System.Windows.MessageBox.Show(message, "HälpMi Install-Creator", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    // Bugfix 06.08.2026 (zweite Runde desselben Fehlerberichts): echter manueller Fallback,
    // falls die automatische Zwischenablage-Kopie (wieder) an Fremd-Blockierung scheitert -
    // WPFs PasswordBox verweigert Strg+C grundsätzlich, "einfach markieren und kopieren" war
    // also nie eine tatsächlich befolgbare Anweisung. PasswordBox und PasswordRevealBox
    // liegen in der XAML übereinander in derselben Grid-Zelle, nur eine ist je sichtbar.
    private bool _isSyncingPasswordControls;
    private bool _passwordRevealed;

    private void RevealPasswordToggle_Click(object sender, RoutedEventArgs e)
    {
        _passwordRevealed = !_passwordRevealed;
        if (_passwordRevealed)
        {
            PasswordRevealBox.Text = PasswordBox.Password;
            PasswordBox.Visibility = Visibility.Collapsed;
            PasswordRevealBox.Visibility = Visibility.Visible;
            EyeOpenIcon.Visibility = Visibility.Collapsed;
            EyeClosedIcon.Visibility = Visibility.Visible;
            RevealPasswordToggle.ToolTip = "Passwort wieder verbergen";
            PasswordRevealBox.Focus();
            PasswordRevealBox.SelectAll();
        }
        else
        {
            PasswordBox.Password = PasswordRevealBox.Text;
            PasswordRevealBox.Visibility = Visibility.Collapsed;
            PasswordBox.Visibility = Visibility.Visible;
            EyeClosedIcon.Visibility = Visibility.Collapsed;
            EyeOpenIcon.Visibility = Visibility.Visible;
            RevealPasswordToggle.ToolTip = "Passwort anzeigen (zum manuellen Markieren/Kopieren, falls die Zwischenablage nicht mitmacht)";
        }
    }

    // Beide Felder bleiben synchron, unabhängig davon, welches gerade sichtbar ist - alle
    // anderen Stellen (TryValidate, BuildAdminButton_Click, CopyPasswordButton_Click) lesen
    // weiterhin ausschließlich PasswordBox.Password, das muss also immer aktuell sein, auch
    // wenn der Nutzer im "anzeigen"-Modus tippt. _isSyncingPasswordControls verhindert eine
    // Endlosschleife zwischen den beiden Changed-Handlern.
    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_isSyncingPasswordControls)
        {
            return;
        }

        _isSyncingPasswordControls = true;
        try
        {
            PasswordRevealBox.Text = PasswordBox.Password;
        }
        finally
        {
            _isSyncingPasswordControls = false;
        }
    }

    private void PasswordRevealBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isSyncingPasswordControls)
        {
            return;
        }

        _isSyncingPasswordControls = true;
        try
        {
            PasswordBox.Password = PasswordRevealBox.Text;
        }
        finally
        {
            _isSyncingPasswordControls = false;
        }
    }

    private async void BuildAdminButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryValidate(out var error))
        {
            System.Windows.MessageBox.Show(error, "HälpMi Install-Creator", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        TryParseCustomerNumberText(CustomerNumberBox.Text, out var customerNumber); // von TryValidate oben bereits geprüft
        var isTestInstaller = TestInstallerCheckBox.IsChecked == true;
        var password = PasswordBox.Password;
        var customerNameOrTestLabel = CustomerNameBox.Text.Trim();
        if (!TryVorhandenenKundenBestaetigen(isTestInstaller, customerNumber, customerNameOrTestLabel, out var bekannterKreis))
        {
            return;
        }

        SetBusy(true);
        try
        {
            await BuildAdminInstallerAsync(bekannterKreis, customerNumber, isTestInstaller, password, customerNameOrTestLabel);
        }
        catch (TresorException ex)
        {
            var message = $"Es wurde kein Installer erstellt, weil die Kundendaten nicht gesichert werden konnten:{Environment.NewLine}{ex.Message}";
            Log(message);
            System.Windows.MessageBox.Show(message, "HälpMi Install-Creator", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception ex)
        {
            // Bisher landete eine Ausnahme hier nur im (seit heute vorhandenen) globalen
            // Crash-Log, ohne dass im Protokollfenster selbst irgendetwas zu sehen war -
            // derselbe "Button tut scheinbar nichts"-Effekt wie beim Admin-Dashboard.
            Log($"Unerwarteter Fehler: {ex.Message}");
            CrashLogger.Log("BuildAdminButton_Click", ex);
            System.Windows.MessageBox.Show($"Admin-Installer-Erstellung fehlgeschlagen:{Environment.NewLine}{ex.Message}",
                "HälpMi Install-Creator", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
            if (_schliessenNachAbbruch)
            {
                // Läuft noch ein Abgleich mit Vaultwarden, bleibt das Fenster offen und der nächste Build muss wieder gehen.
                _schliessenNachAbbruch = false;
                Close();
            }
        }
    }

    /// <summary>Eine vergebene Nummer verwendet den vorhandenen Kundenkreis weiter; bei Abweichungen fragt das Programm nach.</summary>
    private bool TryVorhandenenKundenBestaetigen(bool isTestInstaller, int customerNumber, string name, out Guid? bekannterKreis)
    {
        var vorhandene = _speicher.Daten.Bereich(isTestInstaller).KundenMitNummer(customerNumber);
        // Bei mehreren Kundenkreisen entscheidet die Auswahl im Reiter „Lizenzen“, sonst der älteste.
        var kunde = vorhandene.FirstOrDefault(k => k.CustomerGroupId == _selectedLicenseCustomer?.Entry.CustomerGroupId) ?? vorhandene.FirstOrDefault();
        bekannterKreis = kunde?.CustomerGroupId;
        var nummer = KundenDaten.NummerAnzeigen(customerNumber, isTestInstaller);

        string? frage = null;
        if (vorhandene.Count > 1)
        {
            frage = $"Die Kundennummer {nummer} gehört zu {vorhandene.Count} Kundenkreisen. Verwendet wird: "
                + $"„{kunde!.Kundenname}“, erstellt am {kunde.ErstelltAm:d}, Kundengruppen-ID {kunde.CustomerGroupId}. "
                + "Für einen anderen Kundenkreis bitte abbrechen und ihn zuerst im Reiter „Lizenzen“ auswählen.";
        }
        else if (vorhandene.Count == 0 && !isTestInstaller && Altdaten.Vorhanden(Altdaten.StandardOrdner))
        {
            frage = $"Die Kundennummer {nummer} gibt es in Vaultwarden noch nicht, auf diesem Rechner liegen aber alte Kundendaten. "
                + "Bei einem Bestandskunden bitte abbrechen und im Reiter „Kundendaten“ zuerst „Alte Daten übernehmen …“ wählen, "
                + "sonst bekommt er einen neuen Schlüssel und seine Lizenzen passen nicht mehr. Bei einem neuen Kunden ist alles richtig.";
        }
        else if (vorhandene.Count == 1 && !isTestInstaller && vorhandene[0].Kundenname != name)
        {
            frage = $"Die Kundennummer {nummer} gehört schon zu „{vorhandene[0].Kundenname}“. Der Installer wird für diesen Kunden erstellt, der Name bleibt unverändert.";
        }

        return frage is null || System.Windows.MessageBox.Show(
            $"{frage}{Environment.NewLine}{Environment.NewLine}Fortfahren?", "HälpMi Install-Creator",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private bool TryValidate(out string error)
    {
        // Kundennummer ist immer Pflicht (unabhängig vom Test-Installer-Häkchen) - sie
        // landet ungequotet als Zahl in deployment.json (siehe HaelpMiCommon.iss.inc), ein
        // leeres oder nicht-numerisches Feld würde dort ungültiges JSON erzeugen.
        if (!TryParseCustomerNumberText(CustomerNumberBox.Text, out var customerNumber) || customerNumber <= 0)
        {
            error = "Kundennummer muss eine positive Zahl sein.";
            return false;
        }

        var isTest = TestInstallerCheckBox.IsChecked == true;
        if (!isTest)
        {
            if (string.IsNullOrWhiteSpace(CustomerNameBox.Text))
            {
                error = "Kundenname ist bei einem Produktiv-Installer Pflicht.";
                return false;
            }

            if (string.IsNullOrEmpty(PasswordBox.Password))
            {
                error = "Installer-Passwort ist bei einem Produktiv-Installer Pflicht.";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    private void SetBusy(bool busy)
    {
        _installerWirdGebaut = busy;
        BuildAdminButton.IsEnabled = !busy;
        TestInstallerCheckBox.IsEnabled = !busy;
        CustomerNameBox.IsEnabled = !busy;
        CustomerNumberBox.IsEnabled = !busy;
    }

    private async Task BuildAdminInstallerAsync(Guid? bekannterKreis, int customerNumber, bool isTestInstaller, string password, string customerNameOrTestLabel)
    {
        Log("--- Installer werden erstellt ---");
        Log($"Kundennummer: {KundenDaten.NummerAnzeigen(customerNumber, isTestInstaller)}");
        Log($"Test-Installer: {(isTestInstaller ? "ja" : "nein")}");
        if (isTestInstaller && customerNameOrTestLabel.Length > 0)
        {
            Log($"Test-Bezeichnung: {customerNameOrTestLabel}");
        }
        // Das Passwort selbst landet absichtlich nie im Protokoll - "keine zentrale
        // Passwort-Speicherung" gilt auch fürs Protokollfenster, nicht nur für Dateien.

        var installerDir = FindInstallerDirectory();

        var isccPath = FindIscc();
        if (isccPath is null)
        {
            Log("Fehler: ISCC.exe (Inno Setup 6 Compiler) wurde nicht gefunden. " +
                "Bitte Inno Setup installieren oder ISCC.exe zum PATH hinzufügen.");
            return;
        }

        var userScriptPath = Path.Combine(installerDir, "HaelpMi.iss");
        var adminScriptPath = Path.Combine(installerDir, "HaelpMi-Admin.iss");
        if (!File.Exists(userScriptPath) || !File.Exists(adminScriptPath))
        {
            Log($"Fehler: {userScriptPath} oder {adminScriptPath} wurde nicht gefunden.");
            return;
        }

        Log("Kundendaten werden in Vaultwarden gesichert ...");
        var outputDir = Path.Combine(installerDir, "Output");
        var auftrag = new InstallerAuftrag(isTestInstaller, customerNumber, customerNameOrTestLabel, bekannterKreis, ProgrammVersionLesen(installerDir));
        var installerPath = await InstallerAblauf.ErstellenAsync(_speicher, auftrag, outputDir,
            (kreis, zwischenordner) =>
            {
                KundendatenAnzeigen(kreis.CustomerGroupId);
                return KompilierenAsync(kreis, auftrag, password, isccPath, installerDir, zwischenordner);
            });
        KundendatenAnzeigen();
        if (installerPath is null)
        {
            return;
        }

        Log($"Admin-Installer erfolgreich erstellt (siehe {outputDir}) und in Vaultwarden eingetragen. " +
            "Das ist die einzige Datei, die an den Sysadmin geht.");
        ShowSuccessToast(installerPath);
    }

    // Dieselbe Quelle wie HaelpMiVersion.iss.inc, nicht die Version dieses Programms: Die kann älter sein.
    private static string ProgrammVersionLesen(string installerDir) =>
        XDocument.Load(Path.Combine(installerDir, "..", "Directory.Build.props")).Descendants("Version").First().Value.Trim();

    private async Task<bool> KompilierenAsync(
        Kundenkreis kreis, InstallerAuftrag auftrag, string password, string isccPath, string installerDir, string zwischenordner)
    {
        Log($"Kunden-Gruppen-ID: {kreis.CustomerGroupId}");
        Log(kreis.SchluesselNeu ? "Neues Lizenz-Schlüsselpaar erzeugt und gesichert." : "Bestehendes Lizenz-Schlüsselpaar wird wiederverwendet.");

        // Bugfix 11.08.2026 (Fehlerbericht "Fix war im Installer nicht drin, obwohl main
        // längst korrekt war"): installer/payload/ ist ein reiner Datei-Cache, den bisher
        // niemand automatisch aktuell hielt - Install-Creator hat ISCC bis hierhin klaglos
        // auf einen tagealten Payload losgelassen, ohne das zu bemerken (ISCC kompiliert
        // keinen C#-Code, es kopiert nur, was im Ordner liegt). Jetzt läuft der Publish
        // IMMER zuerst mit, garantiert aktuellen Code statt sich auf "vorher dran gedacht"
        // zu verlassen.
        if (!await RefreshPayloadAsync(installerDir))
        {
            Log("Payload-Aktualisierung fehlgeschlagen - Installer wird nicht gebaut.");
            return false;
        }

        // Nutzer-Wunsch 04.08.2026: der User-Installer wird nicht mehr auf dem
        // Kundenrechner live nachgebaut (siehe HaelpMiCommon.iss.inc-Kommentar), sondern
        // hier EINMALIG fertig kompiliert und danach als bereits fertige Datei in den
        // Admin-Installer eingebettet - Reihenfolge ist deshalb zwingend User vor Admin.
        var userPayloadDir = Path.Combine(installerDir, "UserInstallerPayload");
        if (Directory.Exists(userPayloadDir))
        {
            Directory.Delete(userPayloadDir, recursive: true);
        }
        Directory.CreateDirectory(userPayloadDir);
        try
        {
            return await InstallerPaarKompilierenAsync(kreis, auftrag, password, isccPath, installerDir, userPayloadDir, zwischenordner);
        }
        finally
        {
            // Enthält Kundennummer und Kundengruppen-ID und steckt fertig im Admin-Installer.
            if (!await KurzlebigerOrdner.LoeschenAsync(userPayloadDir))
            {
                Log($"Hinweis: Der Zwischenstand ließ sich nicht löschen. Bitte von Hand löschen: {userPayloadDir}");
            }
        }
    }

    private async Task<bool> InstallerPaarKompilierenAsync(
        Kundenkreis kreis, InstallerAuftrag auftrag, string password, string isccPath, string installerDir, string userPayloadDir, string zwischenordner)
    {
        var userScriptPath = Path.Combine(installerDir, "HaelpMi.iss");
        var adminScriptPath = Path.Combine(installerDir, "HaelpMi-Admin.iss");
        Log("Schritt 2/3: User-Installer wird kompiliert (für die Einbettung in den Admin-Installer)...");
        // Nutzerfrage 06.08.2026 ("braucht der User-Installer wirklich ein Passwort?"): nein -
        // das Passwort gilt bewusst nur für den Admin-Installer (siehe XAML-Kommentar beim
        // PasswordBox). Bewusst KEIN /DInstallerPassword hier, auch wenn eines gesetzt ist.
        var userExitCode = await RunIsccAsync(isccPath, installerDir, userScriptPath, args =>
        {
            args.Add($"/DCustomerGroupId={kreis.CustomerGroupId}");
            args.Add($"/DCustomerNumber={auftrag.Kundennummer}");
            args.Add($"/DIsTestInstaller={(auftrag.IstTest ? "true" : "false")}");
            args.Add($"/DLicensePublicKeyHex={kreis.PublicKeyHex}");
            args.Add($"/O{userPayloadDir}");
            args.Add("/FHaelpMi-User-Setup");
        });
        if (userExitCode != 0)
        {
            Log($"User-Installer-Kompilierung fehlgeschlagen (ISCC-Exitcode {userExitCode}) - Admin-Installer wird nicht gebaut.");
            return false;
        }
        if (!File.Exists(Path.Combine(userPayloadDir, "HaelpMi-User-Setup.exe")))
        {
            Log($"Fehler: User-Installer-Kompilierung meldete Erfolg, aber {Path.Combine(userPayloadDir, "HaelpMi-User-Setup.exe")} fehlt.");
            return false;
        }

        Log("Schritt 3/3: Admin-Installer wird kompiliert (bettet den eben gebauten User-Installer ein)...");
        var adminExitCode = await RunIsccAsync(isccPath, installerDir, adminScriptPath, args =>
        {
            args.Add($"/DCustomerGroupId={kreis.CustomerGroupId}");
            args.Add($"/DCustomerNumber={auftrag.Kundennummer}");
            args.Add($"/DIsTestInstaller={(auftrag.IstTest ? "true" : "false")}");
            args.Add($"/DLicensePublicKeyHex={kreis.PublicKeyHex}");
            if (!string.IsNullOrEmpty(password))
            {
                args.Add($"/DInstallerPassword={password}");
            }
            args.Add($"/O{zwischenordner}");
            // Bei mehreren Test-Installern nacheinander sonst immer derselbe Dateiname
            // ("...-Admin-<Version>.exe") - mit Test-Bezeichnung bleiben sie im Output-
            // Ordner unterscheidbar, ohne dass man sie manuell umbenennen müsste.
            if (auftrag.IstTest && auftrag.Kundenname.Length > 0)
            {
                args.Add($"/FHaelpMi-Setup-Admin-Test-{SanitizeForFileName(auftrag.Kundenname)}");
            }
        });

        if (adminExitCode != 0)
        {
            Log($"Admin-Installer-Erstellung fehlgeschlagen (ISCC-Exitcode {adminExitCode}).");
            return false;
        }
        Log("Build wird in Vaultwarden eingetragen ...");
        return true;
    }

    // installer/HaelpMi.iss (Kopfkommentar) dokumentiert dieselben Befehle als manuellen
    // Schritt für alle, die ohne Install-Creator direkt per ISCC bauen (z. B. schnelles
    // lokales Testen, siehe docs/handbuch/entwickler-bauen-und-installieren.md) - hier laufen sie automatisch vor
    // jedem Install-Creator-Build mit.
    //
    // Nutzerwunsch 20.08.2026 ("die 16 soll das Update-Ei und die Update-Pipeline komplett
    // ignorieren, nur manueller Installer und manuelle Updates"): HaelpMi.UpdateService
    // wird auf diesem Vorstellungsversion-Branch bewusst nicht mehr publiziert/eingebettet
    // - kein Windows-Dienst, keine automatische Update-Verteilung (siehe auch
    // HaelpMiCommon.iss.inc [Run] und HaelpMi.Agent/App.xaml.cs StartBackgroundServices).
    private static readonly string[] PayloadProjects =
    {
        Path.Combine("src", "HaelpMi.Agent", "HaelpMi.Agent.csproj"),
        Path.Combine("src", "HaelpMi.Config", "HaelpMi.Config.csproj"),
        Path.Combine("src", "HaelpMi.Notify", "HaelpMi.Notify.csproj"),
    };

    private async Task<bool> RefreshPayloadAsync(string installerDir)
    {
        var repoRoot = Directory.GetParent(installerDir)?.FullName;
        if (repoRoot is null)
        {
            Log("Fehler: Repo-Wurzel (oberhalb von installer/) konnte nicht bestimmt werden.");
            return false;
        }

        var payloadDir = Path.Combine(installerDir, "payload");
        // Bugfix (Fehlerbericht "Installer 900MB statt ~120MB"): CreateDirectory allein leert
        // einen bereits existierenden Ordner nicht - Reste aus früheren/fremden Läufen (z. B.
        // ein hier abgelegtes, längst veraltetes update-seed-Paket) blieben liegen und wurden
        // vom Inno-Skript ungefiltert mitgenommen (payload\* recursesubdirs). Ab jetzt kann nur
        // noch im Payload landen, was dieser Lauf tatsächlich selbst erzeugt.
        if (Directory.Exists(payloadDir))
        {
            Directory.Delete(payloadDir, recursive: true);
        }
        Directory.CreateDirectory(payloadDir);

        for (var i = 0; i < PayloadProjects.Length; i++)
        {
            var project = Path.Combine(repoRoot, PayloadProjects[i]);
            if (!File.Exists(project))
            {
                Log($"Fehler: {project} nicht gefunden.");
                return false;
            }

            Log($"Schritt 1/3: Payload wird aktualisiert ({i + 1}/{PayloadProjects.Length}: {Path.GetFileNameWithoutExtension(project)})...");
            var exitCode = await RunProcessAsync("dotnet", repoRoot, args =>
            {
                args.Add("publish");
                args.Add(project);
                args.Add("-c");
                args.Add("Release");
                args.Add("-r");
                args.Add("win-x64");
                args.Add("-p:Platform=x64");
                args.Add("--self-contained");
                args.Add("true");
                args.Add("-p:PublishReadyToRun=true");
                args.Add("-o");
                args.Add(payloadDir);
            }, "[dotnet publish] ");

            if (exitCode != 0)
            {
                Log($"Fehler: dotnet publish für {Path.GetFileName(project)} fehlgeschlagen (Exitcode {exitCode}).");
                return false;
            }
        }

        return true;
    }

    private Task<int> RunIsccAsync(string isccPath, string workingDirectory, string scriptPath, Action<System.Collections.Generic.IList<string>> addArgs) =>
        RunProcessAsync(isccPath, workingDirectory, args =>
        {
            // ArgumentList statt eines zusammengesetzten Kommandozeilen-Strings - vermeidet
            // Escaping-Fehler/Injection, falls Kundenname oder Passwort Sonderzeichen enthalten.
            addArgs(args);
            args.Add(scriptPath);
        }, "[ISCC] ");

    private const int AbgebrochenExitCode = -1;

    private async Task<int> RunProcessAsync(string exePath, string workingDirectory, Action<System.Collections.Generic.IList<string>> addArgs, string errorLogPrefix)
    {
        if (_schliessenNachAbbruch)
        {
            return AbgebrochenExitCode;
        }
        var startInfo = new ProcessStartInfo(exePath)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        addArgs(startInfo.ArgumentList);

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                Dispatcher.Invoke(() => Log(args.Data));
            }
        };
        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                Dispatcher.Invoke(() => Log(errorLogPrefix + args.Data));
            }
        };

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        _buildProzess = process;
        try
        {
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        finally
        {
            _buildProzess = null;
        }
    }

    private string? _lastBuiltInstallerPath;

    private void ShowSuccessToast(string installerPath)
    {
        try
        {
            var fileName = Path.GetFileName(installerPath);
            // Nutzerwunsch 06.08.2026: der Toast schließt nach 8s von selbst - dieses Panel
            // bleibt zusätzlich im Hauptfenster stehen, falls der Toast übersehen wurde
            // (siehe MainWindow.xaml, LastBuildPanel).
            _lastBuiltInstallerPath = installerPath;
            LastBuildFileText.Text = fileName + " liegt bereit für den Sysadmin.";
            LastBuildPanel.Visibility = Visibility.Visible;

            var toast = new BuildSuccessToastWindow(
                "Admin-Installer erstellt",
                fileName + " liegt bereit für den Sysadmin.",
                installerPath);
            toast.Show();
        }
        catch (Exception)
        {
            // best-effort - das Protokoll oben hat die Erfolgsmeldung bereits geloggt
        }
    }

    private void LastBuildShowButton_Click(object sender, RoutedEventArgs e)
    {
        if (_lastBuiltInstallerPath is null)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastBuiltInstallerPath}\"") { UseShellExecute = true });
        }
        catch (Exception)
        {
            // best-effort - gleiches Muster wie BuildSuccessToastWindow.ShowInExplorerButton_Click
        }
    }

    private async void LastBuildMoveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_lastBuiltInstallerPath is null)
        {
            return;
        }

        LastBuildMoveButton.IsEnabled = false;
        LastBuildFileText.Text = "Wird nach Z:\\HaelpMi-Installer\\ verschoben …";

        try
        {
            _lastBuiltInstallerPath = await InstallerMountMover.MoveToMountAsync(_lastBuiltInstallerPath);
            LastBuildFileText.Text = Path.GetFileName(_lastBuiltInstallerPath) + " liegt auf Z:\\HaelpMi-Installer\\.";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Verschieben nach Z: fehlgeschlagen:{Environment.NewLine}{ex.Message}",
                "HälpMi Install-Creator", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            LastBuildMoveButton.IsEnabled = true;
        }
    }

    // Sucht sowohl Inno Setup 7 (aktuell) als auch 6 (falls das schon vorhanden ist -
    // laut Hersteller weitgehend abwärtskompatibel, unsere Skripte brauchen keine der
    // beiden Versionen zwingend). Deckt sowohl die "für alle Nutzer" (Program Files) als
    // auch die "nur für mich" Installationsoption ab (%LOCALAPPDATA%\Programs\...).
    private static string? FindIscc()
    {
        var versionFolderNames = new[] { "Inno Setup 7", "Inno Setup 6" };
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        };

        foreach (var root in roots)
        {
            foreach (var versionFolderName in versionFolderNames)
            {
                var candidate = Path.Combine(root, versionFolderName, "ISCC.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator))
        {
            var candidate = Path.Combine(dir, "ISCC.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    // Install-Creator läuft sowohl per "dotnet run" aus dem Repo als auch als eigenständig
    // gebautes exe irgendwo daneben - deshalb ausgehend vom Ausführungsverzeichnis nach
    // oben zum "installer"-Ordner suchen, statt einen festen relativen Pfad anzunehmen.
    private static string FindInstallerDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "installer");
            if (File.Exists(Path.Combine(candidate, "HaelpMi.iss")))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "installer");
    }

    private static string SanitizeForFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            builder.Append(invalid.Contains(c) || c == ' ' ? '-' : c);
        }
        return builder.ToString();
    }

    private void Log(string message)
    {
        LogBox.AppendText($"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
        LogBox.ScrollToEnd(); // Nutzerwunsch: Protokoll immer "live" am Ende, kein manuelles Nachscrollen
    }

    // Issue #18 - Reiter "Lizenzen". Zeigt Test- und Produktivkunden zusammen an: für die
    // Lizenzerstellung ist die getrennte Nummernreihe (#43) irrelevant, beide brauchen eine
    // eigene Lizenz.
    private sealed record CustomerListItem(CustomerRegistryEntry Entry, bool IsTestInstaller)
    {
        public override string ToString() =>
            $"{Entry.Kundenname} ({KundenDaten.NummerAnzeigen(Entry.Kundennummer, IsTestInstaller)})";
    }

    /// <summary>Nach jeder Änderung an den Kundendaten aufrufen; die Auswahl im Lizenzen-Reiter bleibt erhalten.</summary>
    private void KundendatenAnzeigen(Guid? auszuwaehlen = null)
    {
        var daten = _speicher.Daten;
        PopulateLicenseCustomers(auszuwaehlen ?? _selectedLicenseCustomer?.Entry.CustomerGroupId);
        TresorServerText.Text = $"Verbunden mit {_serverAdresse}";
        TresorStandText.Text = daten.Revision == 0
            ? "Im Tresor liegen noch keine Kundendaten."
            : $"{daten.Produktiv.Kunden.Count} Kunden, {daten.Test.Kunden.Count} Testkunden, "
              + $"{daten.Produktiv.Lizenzen.Count + daten.Test.Lizenzen.Count} Lizenzen, Stand {daten.Revision}";
    }

    private async void NeuLadenButton_Click(object sender, RoutedEventArgs e)
    {
        NeuLadenButton.IsEnabled = ImportButton.IsEnabled = false;
        TresorStatusText.Text = "Kundendaten werden geladen …";
        try
        {
            await _speicher.LadenAsync();
            KundendatenAnzeigen();
            NummernvorschlagAktualisieren();
            TresorStatusText.Text = "Die Kundendaten sind aktuell.";
        }
        catch (TresorException ex)
        {
            TresorStatusText.Text = $"Angezeigt wird weiter der zuletzt geladene Stand. {ex.Message}";
        }
        finally
        {
            NeuLadenButton.IsEnabled = ImportButton.IsEnabled = true;
        }
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        new ImportFenster(_speicher) { Owner = this }.ShowDialog();
        KundendatenAnzeigen();
        NummernvorschlagAktualisieren();
        AltdatenHinweisPanel.Visibility = Altdaten.Vorhanden(Altdaten.StandardOrdner) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PopulateLicenseCustomers(Guid? selectCustomerGroupId = null)
    {
        var items = _speicher.Daten.Produktiv.Kunden.Select(e => new CustomerListItem(e, false))
            .Concat(_speicher.Daten.Test.Kunden.Select(e => new CustomerListItem(e, true)))
            .OrderByDescending(i => i.Entry.ErstelltAm)
            .ToList();
        LicenseCustomerListBox.ItemsSource = items;

        if (selectCustomerGroupId is { } groupId)
        {
            LicenseCustomerListBox.SelectedItem = items.FirstOrDefault(i => i.Entry.CustomerGroupId == groupId);
        }
    }

    private void LicenseCustomerListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedLicenseCustomer = LicenseCustomerListBox.SelectedItem as CustomerListItem;
        LicenseSelectedCustomerText.Text = _selectedLicenseCustomer is null
            ? "Kein Kunde ausgewählt"
            : $"Kundengruppen-ID: {_selectedLicenseCustomer.Entry.CustomerGroupId}";
        RefreshLicenseHistory();
    }

    // Nutzerwunsch 01.09.2026: Historie zeigt den Schlüssel selbst (Bezeichnung + Datum +
    // Paketgröße) statt nur einer Zusammenfassung, mit eigenem Kopieren-Button pro Zeile -
    // erneutes Versenden einer bereits ausgestellten Lizenz braucht damit keinen neuen
    // Signiervorgang mehr.
    private sealed record LicenseHistoryItem(string Label, string KeyText);

    private void RefreshLicenseHistory()
    {
        var history = _selectedLicenseCustomer is null
            ? new List<LicenseRegistryEntry>()
            : _speicher.Daten.Bereich(_selectedLicenseCustomer.IsTestInstaller).Lizenzen
                .Where(entry => entry.CustomerGroupId == _selectedLicenseCustomer.Entry.CustomerGroupId)
                .OrderByDescending(entry => entry.ErstelltAm)
                .ToList();
        LicenseHistoryListBox.ItemsSource = history.Select(entry => new LicenseHistoryItem(
            $"{LicenseTierLimits.GetDisplayLabel(entry.Tier, entry.UserLimit)} - erstellt {entry.ErstelltAm:d}, gültig bis {entry.Ablaufdatum:d}",
            entry.KeyText));

        BuildHistoryListBox.ItemsSource = _selectedLicenseCustomer is null
            ? []
            : _speicher.Daten.Bereich(_selectedLicenseCustomer.IsTestInstaller).Builds
                .Where(b => b.CustomerGroupId == _selectedLicenseCustomer.Entry.CustomerGroupId)
                .OrderByDescending(b => b.Datum)
                .Select(b => $"Version {b.Version}, gebaut {b.Datum:g}, {(_selectedLicenseCustomer.IsTestInstaller ? "Test" : "Produktiv")}, "
                    + (b.LizenzId is { } id ? $"Lizenz {id}" : "noch ohne Lizenz"))
                .ToList();

        // Nutzerwunsch 08.09.2026: beim Kundenwechsel automatisch die neueste Lizenz vorauswählen
        // (history steht bereits absteigend nach ErstelltAm, [0] ist also die neueste) - löst
        // über SelectedIndex dieselbe SelectionChanged-Anzeige wie ein manueller Klick aus. Ist
        // diese neueste bereits abgelaufen (oder existiert gar keine), bleibt das Feld
        // ausgeblendet statt eine irreführend alte/ungültige Lizenz stehen zu lassen - gleicher
        // Ablauf-Vergleich wie in LicenseReader.Classify (ExpiryDateUtc < DateTime.UtcNow).
        var newest = history.FirstOrDefault();
        if (newest is not null && newest.Ablaufdatum >= DateTime.Now)
        {
            LicenseHistoryListBox.SelectedIndex = 0;
        }
        else
        {
            LicenseHistoryListBox.SelectedIndex = -1;
            LicenseKeyResultPanel.Visibility = Visibility.Collapsed;
        }
    }

    // Nutzerwunsch 08.09.2026: die Auswahl in der Historie zeigt ihren Schlüssel oben im
    // selben Textfeld wie eine gerade neu erstellte Lizenz - beim Durchklicken bleibt so immer
    // sichtbar, welcher Schlüssel gerade angeklickt ist, statt ihn nur über den Kopieren-Knopf
    // blind in die Zwischenablage zu legen.
    private void LicenseHistoryListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LicenseHistoryListBox.SelectedItem is not LicenseHistoryItem item) return;

        LicenseKeyResultTextBox.Text = item.KeyText;
        LicenseKeyResultPanel.Visibility = Visibility.Visible;
    }

    private async void CreateLicenseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedLicenseCustomer is null)
        {
            LicenseStatusText.Text = "Bitte zuerst einen Kunden auswählen.";
            return;
        }

        var isTestInstaller = _selectedLicenseCustomer.IsTestInstaller;
        var keyPair = _speicher.Daten.Bereich(isTestInstaller).Schluesselpaar(_selectedLicenseCustomer.Entry.CustomerGroupId);
        if (keyPair is null)
        {
            LicenseStatusText.Text = "Für diesen Kunden gibt es keinen Signaturschlüssel. Bitte im Reiter „Installer erstellen“ mit derselben Kundennummer einen neuen Installer bauen; dabei entsteht der Schlüssel.";
            return;
        }

        if (LicenseExpiryDatePicker.SelectedDate is not { } expiryDate)
        {
            LicenseStatusText.Text = "Bitte ein Ablaufdatum wählen.";
            return;
        }
        if (TierPicker.SelectedTier is not { } tier)
        {
            LicenseStatusText.Text = "Bitte eine Paketgröße wählen.";
            return;
        }
        if (tier == LicenseTier.Custom && TierPicker.UserLimit is null)
        {
            LicenseStatusText.Text = "Bitte bei Custom eine gültige Geräteanzahl eingeben.";
            return;
        }

        var customer = _selectedLicenseCustomer.Entry;
        var issuedAtUtc = DateTime.UtcNow;
        var unsigned = new License(customer.CustomerGroupId, tier, TierPicker.UserLimit, issuedAtUtc, expiryDate, SignatureBase64: string.Empty);

        CreateLicenseButton.IsEnabled = false;
        LicenseStatusText.Text = "Lizenz wird erstellt und in Vaultwarden gesichert …";
        string licenseKeyText;
        try
        {
            var signed = LicenseFileSigner.CreateSigned(unsigned, Convert.FromBase64String(keyPair.PrivateKeyBase64));
            licenseKeyText = LicenseKeyText.Encode(signed);
            var entry = new LicenseRegistryEntry(
                Guid.NewGuid(), customer.CustomerGroupId, tier, unsigned.UserLimit, issuedAtUtc, expiryDate, licenseKeyText);
            await _speicher.AendernAsync(d =>
            {
                d.LizenzEintragen(isTestInstaller, entry);
                return true;
            });
        }
        catch (TresorException ex)
        {
            LicenseStatusText.Text = $"Es wurde keine Lizenz ausgestellt, weil sie nicht gesichert werden konnte. {ex.Message}";
            return;
        }
        catch (Exception ex)
        {
            LicenseStatusText.Text = $"Lizenz erstellen fehlgeschlagen: {ex.Message}";
            CrashLogger.Log("CreateLicenseButton_Click", ex);
            return;
        }
        finally
        {
            CreateLicenseButton.IsEnabled = true;
        }

        LicenseKeyResultTextBox.Text = licenseKeyText;
        LicenseKeyResultPanel.Visibility = Visibility.Visible;
        LicenseStatusText.Text = "Lizenz erstellt.";
        Log($"Lizenz für {customer.Kundenname} erstellt (Tier {tier}, gültig bis {expiryDate:d}).");
        KundendatenAnzeigen();
        // Die soeben erstellte Lizenz hat per ErstelltAm immer den neuesten Zeitstempel, steht in
        // der (absteigend sortierten) Historie also auf Index 0 - explizit erneut auswählen, falls
        // RefreshLicenseHistory sie oben gerade wegen des Aktiv-Checks ausgeblendet hat (der gilt
        // nur für den automatischen Vorschlag beim Kundenwechsel, eine gerade erstellte Lizenz
        // soll immer sichtbar bleiben, auch mit einem versehentlich schon abgelaufenen Datum).
        LicenseHistoryListBox.SelectedIndex = 0;
    }

    private async void CopyLicenseKeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(LicenseKeyResultTextBox.Text))
        {
            await CopyLicenseKeyTextWithFeedback(LicenseKeyResultTextBox.Text, CopyLicenseKeyButton);
        }
    }

    // Nutzerwunsch 08.09.2026: ein Klick in das Ergebnisfeld selbst kopiert den ganzen
    // Schlüssel direkt mit, ohne den Knopf darunter treffen zu müssen - eigenes manuelles
    // Markieren bleibt trotzdem möglich (Event wird nicht abgefangen). Kein Knopf zum
    // Deaktivieren während des Wartens - das Textfeld selbst bleibt bewusst bedienbar.
    private async void LicenseKeyResultTextBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!string.IsNullOrEmpty(LicenseKeyResultTextBox.Text))
        {
            await CopyLicenseKeyTextWithFeedback(LicenseKeyResultTextBox.Text);
        }
    }

    // Nutzerwunsch 01.09.2026: Kopieren-Knopf pro Historien-Zeile (siehe LicenseHistoryItem)
    // nutzt denselben Ablauf wie der Haupt-Kopieren-Knopf oben - ein bereits ausgestellter
    // Schlüssel lässt sich damit erneut kopieren/versenden, ohne ihn neu zu signieren.
    private async void HistoryCopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (((System.Windows.FrameworkElement)sender).DataContext is LicenseHistoryItem item)
        {
            await CopyLicenseKeyTextWithFeedback(item.KeyText, sender as System.Windows.Controls.Primitives.ButtonBase);
        }
    }

    // Siehe ClipboardCopier-Klassenkommentar: TryCopyAsync blockiert das UI nicht mehr,
    // auslösenden Knopf (falls vorhanden) während des Wartens deaktivieren, damit kein
    // Doppelklick zwei Versuche gegeneinander laufen lässt.
    private async Task CopyLicenseKeyTextWithFeedback(string keyText, System.Windows.Controls.Primitives.ButtonBase? triggerButton = null)
    {
        if (triggerButton is not null)
        {
            triggerButton.IsEnabled = false;
        }

        var (success, errorCode) = await ClipboardCopier.TryCopyAsync(keyText);

        if (triggerButton is not null)
        {
            triggerButton.IsEnabled = true;
        }

        if (success)
        {
            Log("Lizenzschlüssel in die Zwischenablage kopiert.");
            return;
        }

        var message = $"Kopieren in die Zwischenablage fehlgeschlagen (HRESULT 0x{errorCode:X8}) - bitte den Text manuell markieren und kopieren.";
        Log(message);
        System.Windows.MessageBox.Show(message, "HälpMi Install-Creator", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
