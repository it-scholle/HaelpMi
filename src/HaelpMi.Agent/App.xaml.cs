using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows;
using HaelpMi.Core.Autostart;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Interop;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Ipc;
using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Runtime;
using HaelpMi.Core.Sending;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;
using HaelpMi.UI.Windows;

namespace HaelpMi.Agent;

/// <summary>
/// The always-running background piece (5.2 "Listener-Dienst"), kept alive as an
/// ordinary per-user process (not a Windows service) specifically so it can show UI on
/// the interactive desktop (5.3, avoiding Session-0 isolation). No MainWindow - this
/// process just pops transient windows (alarm popup, sender status) as needed.
///
/// Tray-Icon (Nutzerwunsch 05.08.2026): weicht bewusst von FR-4 ab - das Pflichtenheft sah
/// ursprünglich nur den Start-Menü-Weg vor, und ein Tray-Icon war laut Pflichtenheft 8a-3
/// vom Auftraggeber erst "für nach Abschluss des Alpha-Tests" angekündigt. Auf direkten
/// Wunsch schon jetzt umgesetzt statt erst danach - siehe InitializeTrayIcon().
///
/// Teil 2: Raum/Raumnummer/Geräte-ID/Rolle kommen ausschließlich vom Installer (FR-36 bis
/// FR-39) - es gibt keine App-eigene Ersteinrichtung mehr. Fehlt settings.json oder
/// deployment.json, ist das eine unvollständige Installation, kein normaler Startzustand
/// (siehe SettingsStore/DeploymentInfoStore) - der Prozess bricht dann mit einer klaren
/// Meldung ab, statt mit leeren/erfundenen Werten weiterzulaufen.
/// </summary>
public partial class App : System.Windows.Application
{
    // Einzelinstanz-Sperre (Bugfix 11.08.2026, Fehlerbericht "Autostart nicht abgeschlossen -
    // Auto Task Registrierung fehlgeschlagen"): Crash-Log-Fund auf einem Testgerät
    // (PERSONALBÜRO, unmittelbar nach einem Swap-Update) zeigte eine SocketException "Only
    // one usage of each socket address" beim Binden von UpdatePackageDistributionService -
    // zwei HaelpMi.Agent.exe liefen gleichzeitig. Der Update-Dienst startet die neue Version
    // nach ConfirmSwapAsync per Process.Start, ohne zu prüfen, ob eine Alt-Instanz ihre
    // Sockets/den Autostart-Task schon vollständig freigegeben hat (UpdateServiceWorker.cs);
    // fällt das zeitlich zusammen mit einem Logon-Trigger-Start, laufen zwei Instanzen parallel
    // und konkurrieren dabei auch um denselben schtasks.exe-Aufruf für den Autostart-Task
    // (AutostartRegistrar.EnsureRegistered) - genau das erklärt die gemeldete Fehlermeldung.
    // "Local\" statt "Global\" wie beim analogen Schutz in HaelpMi.Config/App.xaml.cs: jede
    // angemeldete Sitzung bekommt weiterhin ihre eigene Instanz (AutostartRegistrar-Kommentar
    // "läuft in der jeweils eigenen Sitzung"), nur doppelte Starts INNERHALB derselben Sitzung
    // werden verhindert - das deckt den hier beobachteten Fall ab, ohne das Mehrbenutzer-Design
    // einzuschränken.
    private const string SingleInstanceMutexName = "Local\\HaelpMi.Agent.SingleInstance";

    private readonly SettingsStore _settingsStore = new();
    private readonly SharedConfigStore _sharedConfigStore = new();
    private readonly DeviceStore _deviceStore = new();
    private readonly AuditLog _auditLog = new();

    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;

    private OwnSettings _settings = null!;
    private DeploymentInfo _deployment = null!;

    /// <summary>
    /// Beim Start gelesen und neu geladen bei Lizenz-Import, Peer-Übernahme und zu den Zeitpunkten
    /// aus <see cref="LicenseRecheckSchedule"/> (Ablauf im laufenden Betrieb). Soft-Expiry/Invalid/Missing
    /// blockieren den Start nicht.
    /// </summary>
    private LicenseCheckResult _license = null!;

    /// <summary>Nur gesetzt, während der Lizenz-Hinweis (Start oder ReloadLicense) offen ist.</summary>
    private LicenseReminderToastWindow? _licenseReminderToast;

    /// <summary>Zuletzt ausgewertete Warnstufe, nur auf dem UI-Thread; <c>null</c> bis zur ersten Auswertung beim Start.</summary>
    private LicenseWarningLevel? _lastLicenseWarningLevel;

    private System.Threading.Timer? _licenseRecheckTimer;

    /// <summary>Issue #59/#60: nur gesetzt, während dieses Gerät als lizenzüberschritten gilt - siehe RefreshLicenseLimitState.</summary>
    private LicenseLimitToastWindow? _licenseLimitToast;

    /// <summary>Issue #61-Nachtrag: nur gesetzt, während der "Gerät entfernt"-Hinweis offen ist - siehe ShowDeviceRemovedToastIfNeeded.</summary>
    private DeviceRemovedToastWindow? _deviceRemovedToast;

    private DiscoveryService? _discovery;
    private AlarmChannel? _listener;
    private AlarmFeedbackChannel? _feedbackChannel;
    private ConfigSyncService? _configSync;
    private GlobalHotkey? _hotkey;
    private IpcServer? _ipcServer;
    private AlarmFlowCoordinator? _coordinator;
    private UpdateDistributionHost? _updateHost;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private bool _autostartRegistered = true; // true = kein Registrierungsversuch nötig (unerwarteter leerer executablePath) oder erfolgreich
    private string? _autostartError;

    private static readonly string StartSpurOrdner = AppPaths.RootFolder;
    private bool _startSpurAktiv;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Vor jedem Log: Diese Aufrufe laufen mit Administratorrechten und sollen den für Nutzer beschreibbaren Datenordner nicht beschreiben.
        if (Ausweisbefehle.FuehreAus(e.Args) is { } exitCode)
        {
            Shutdown(exitCode);
            return;
        }

        CrashLogger.InstallProcessWideHooks(nameof(HaelpMi.Agent));
        BetriebsLog.StarteFuerProzess("agent");
        BetriebsLog.Info("Start", $"Agent {typeof(App).Assembly.GetName().Version?.ToString(3)} gestartet, Parameter: [{string.Join(' ', e.Args)}], Update-Einmalwert: {(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(HaelpMi.Core.UpdateService.Windows.UpdateEnvironmentVariables.ReadyToken)) ? "nein" : "ja")}, Sitzung {System.Diagnostics.Process.GetCurrentProcess().SessionId}");
        FremdeKundengruppeMelder.Prozess = new(FremdeKundengruppeMelder.LeseIntervall(AppPaths.BetriebsLogEinstellungenPath, out var drosselHinweis));
        if (drosselHinweis is not null)
        {
            BetriebsLog.Warnung(FremdeKundengruppeMelder.Modul, drosselHinweis);
        }
        DispatcherUnhandledException += (_, args) =>
        {
            CrashLogger.Log(nameof(HaelpMi.Agent), "DispatcherUnhandledException", args.Exception);
            // The Agent has no window of its own to lose - keep the background services
            // (listener, hotkey, IPC) alive rather than let one bad event handler kill the
            // whole 24/7 process (NFR-1).
            args.Handled = true;
        };

        var testPort = ParseUpdateTestPort(e.Args);
        if (testPort is not null)
        {
            // Testinstanz (siehe Klassenkommentar bei RunUpdateSelfTestAndExit): läuft
            // absichtlich PARALLEL zu einer echten Produktivinstanz auf eigenen Ports -
            // die Einzelinstanz-Sperre unten gilt nur für den normalen Produktivpfad.
            RunUpdateSelfTestAndExit(testPort.Value);
            return;
        }

        if (ShouldNotifyUninstallOnly(e.Args))
        {
            // Issue #61-Nachtrag (Nutzerwunsch 08.09.2026 "der Admin sollte im besten Fall
            // auch gar nicht händisch deaktivieren müssen"): vom Uninstaller selbst
            // aufgerufen (installer/HaelpMiCommon.iss.inc [UninstallRun]), BEVOR die
            // Programmdateien entfernt werden - meldet die eigene Deinstallation aktiv ans
            // Netz statt tatenlos zu verschwinden. Läuft ohne Fenster/Hintergrunddienste
            // wie die anderen Sondermodi oben, die Einzelinstanz-Sperre unten gilt nicht
            // (eine echte Produktivinstanz kann parallel weiterlaufen, bis der Uninstaller
            // sie gleich danach selbst beendet).
            RunNotifyUninstallAndExit();
            return;
        }

        if (ShouldRegisterAutostartOnly(e.Args))
        {
            // Root-Cause-Fix 11.08.2026 (Fehlerbericht "Autostart nicht eingerichtet" auf
            // einem normalen Win11-Rechner, Installation mit Admin-Rechten): [Run] startet
            // den eigentlichen Agent bewusst mit "runasoriginaluser" (siehe
            // installer/HaelpMiCommon.iss.inc-Kommentar dort) - der Prozess, der bisher als
            // EINZIGER AutostartRegistrar.EnsureRegistered aufrief, lief also NIE elevated,
            // selbst direkt nach einem Admin-Setup nicht. Ein Task mit Principal-GroupId
            // (BUILTIN\Users, siehe AutostartRegistrar.BuildTaskXml) lässt sich aber nur mit
            // Administratorrechten anlegen - das erklärt "Access is denied" unabhängig von
            // jeder Gruppenrichtlinie, auf jedem Rechner, auf dem der angemeldete Nutzer kein
            // lokaler Admin ist (der Normalfall laut CLAUDE.md: "ein Windows-Standardnutzer
            // kann App-Admin sein"). Dieser Modus wird stattdessen VOM INSTALLER selbst
            // aufgerufen, noch bevor er den echten Agent de-elevated startet (siehe [Run]) -
            // exakt derselbe AutostartRegistrar-Code, nur diesmal tatsächlich elevated.
            // Läuft ohne Fenster/Hintergrunddienste, meldet Erfolg/Fehlschlag nur per Exit-Code.
            RunRegisterAutostartOnlyAndExit();
            return;
        }

        // Erst hier: Die Sondermodi oben laufen teils mit Administratorrechten und dürfen den für Nutzer beschreibbaren Datenordner nicht beschreiben.
        StartSpur.Schreibe(StartSpurOrdner, StartSpur.Zeile("start", $"einmalwert={(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(HaelpMi.Core.UpdateService.Windows.UpdateEnvironmentVariables.ReadyToken)) ? "nein" : "ja")}; eltern={ElternProzess.Beschreibe()}; args={string.Join(' ', e.Args)}"));
        _startSpurAktiv = true;
        _singleInstanceMutex = new Mutex(initiallyOwned: true, name: SingleInstanceMutexName, out var createdNew);
        _ownsSingleInstanceMutex = createdNew;
        if (!createdNew)
        {
            // Schon eine Produktivinstanz in dieser Sitzung aktiv (siehe Feldkommentar oben) -
            // beenden statt um TCP-Ports und den Autostart-Task-Eintrag zu konkurrieren.
            BetriebsLog.Info("Start", "In dieser Sitzung läuft schon ein Agent, diese Instanz beendet sich.");
            StartSpur.Schreibe(StartSpurOrdner, StartSpur.Zeile("zweite-instanz", $"beende mich; andere Agents: {AndereAgentProzesse()}"));
            Shutdown();
            return;
        }

        try
        {
            _deployment = DeploymentInfoStore.Load();
            _settings = _settingsStore.Load();
            _license = LicenseRuntime.LoadCurrent(_deployment.CustomerGroupId, Convert.FromHexString(_deployment.LicensePublicKeyHex));
        }
        // FormatException: LicensePublicKeyHex (Issue #56) ist kein gültiger Hex-String -
        // dieselbe Fehlerklasse wie ein beschädigtes deployment.json, nicht separat zu werten.
        catch (Exception ex) when (ex is InvalidOperationException or System.Text.Json.JsonException or IOException or FormatException)
        {
            // Vorher nur InvalidOperationException (fehlende Datei) abgefangen - eine
            // BESCHÄDIGTE settings.json/deployment.json (z. B. JsonException) flog bis zum
            // DispatcherUnhandledException-Handler durch, der zwar loggt und den Prozess am
            // Leben hält, aber OnStartup an dieser Stelle abbricht - ohne Meldung, ohne
            // Fenster, für den Nutzer nicht von einem echten Absturz zu unterscheiden.
            BetriebsLog.Fehler("Start", "settings.json, deployment.json oder Lizenzschlüssel fehlt oder ist ungültig, Agent beendet sich.", ex);
            System.Windows.MessageBox.Show(
                $"Die Konfigurationsdatei ist beschädigt oder unvollständig:{Environment.NewLine}{ex.Message}{Environment.NewLine}{Environment.NewLine}Bitte HälpMi neu installieren/reparieren.",
                "HälpMi - Installation unvollständig", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        var isPostInstallStart = IsPostInstallStart(e.Args);
        if (isPostInstallStart)
        {
            // Issue #61-Nachtrag (Nutzerwunsch 08.09.2026 "wird das Gerät neu installiert,
            // wird der Delete-Tag einfach entfernt"): [Run] löst --post-install bei JEDEM
            // abgeschlossenen Installer-Lauf aus, auch Reparatur/Update über eine schon
            // bestehende settings.json (anders als FirstSeenUtc, siehe dortiger Kommentar) -
            // genau das macht diesen Zeitpunkt zum richtigen Signal "gerade (neu)
            // installiert". Hebt eine evtl. vorhandene eigene Removed-Markierung UNBEDINGT
            // auf (keine Zeitstempel-Prüfung nötig - ein tatsächlicher Installer-Lauf ist
            // immer die stärkere, aktuellere Auskunft) und verbreitet den frischen
            // Zeitstempel gleich beim ersten eigenen Announce weiter (siehe
            // LiveIdentityFactory/DiscoveryService.BuildMessage), damit auch andere Geräte
            // eine für diese DeviceId gespeicherte Markierung automatisch aufheben (siehe
            // DeviceStore.Upsert).
            _settings.LastInstalledAtUtc = DateTimeOffset.UtcNow;
            if (_settings.Removed)
            {
                _settings.Removed = false;
                _settings.RemovedSetAtUtc = null;
                _auditLog.Append("Eigene Deinstalliert-Markierung durch Installer-Lauf aufgehoben");
            }

            _settingsStore.Save(_settings);
        }

        StartBackgroundServices();
        ShowLicenseReminderToastIfNeeded(isPostInstallStart, "Start");
        _licenseRecheckTimer = new System.Threading.Timer(_ => Dispatcher.BeginInvoke(() => ReloadLicense("Timer")));
        ScheduleLicenseRecheck();
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.TimeChanged += OnSystemTimeChanged;
        // Issue #61-Nachtrag: bewusst unconditional (kein isPostInstallStart-Filter wie
        // oben) - eine frische Installation hat nie Removed=true (neue DeviceId, siehe
        // OwnSettings.DeviceId), ein reparierter/aktualisierter Bestand hat die Markierung
        // gerade eben oben aufgehoben bekommen, ein Neustart eines tatsächlich noch
        // gelöschten Geräts dagegen nicht - und genau der soll den Hinweis unverändert
        // wieder zeigen.
        ShowDeviceRemovedToastIfNeeded();
        // Issue #68-Nacharbeit: eine frische Installation hat noch keine Lizenzdatei
        // (LicenseStatus.Missing -> effektives Nutzerlimit 0, siehe
        // LicenseLimitGuard.EffectiveUserLimit) - ohne diesen Filter poppte der
        // Lizenzlimit-Toast unten ebenfalls schon beim Installer-Start auf, obwohl noch gar
        // keine Lizenz eingespielt sein kann. Spätere echte Auslöser (Boot-Call/DeviceUpdated,
        // PeerLicenseObserved, Lizenz-Import) rufen RefreshLicenseLimitState() unabhängig
        // davon ganz normal weiter auf.
        if (!isPostInstallStart)
        {
            RefreshLicenseLimitState();
        }
    }

    // Issue #20-Nacharbeit (Nutzerfrage 02.09.2026, "das Popup beim Systemstart - ist das
    // schon implementiert?"): war es nicht - #20 deckte bisher nur den Dashboard-Banner ab
    // (nur sichtbar, wenn der Admin das Dashboard ohnehin öffnet), nicht die von Anfang an
    // im Ticket beschriebene proaktive Erinnerung. Nur wenn der Agent-Prozess dieser
    // Windows-Sitzung das Dashboard überhaupt öffnen dürfte (Issue #10 - das Popup verweist
    // aufs Dashboard, sonst irreführend für einen anderen Nutzer nach Fast User Switching)
    // und nur, wenn "Später erinnern" nicht noch aktiv ist.
    //
    // Issue #68: der Installer startet den Agent selbst einmalig direkt nach der
    // Installation (HaelpMiCommon.iss.inc [Run], mit --post-install) - ohne diesen Filter
    // poppte das Popup schon während der Nutzer noch im Installationsfenster war, obwohl
    // eine frische Lizenz zu diesem Zeitpunkt ohnehin meist noch gar nicht eingespielt ist.
    // Dieser eine installer-getriggerte Start wird deshalb übersprungen; jeder spätere
    // (echte) Agent-Start - ob per Autostart-Task beim nächsten Neustart/Login oder manuell -
    // prüft wie gehabt.
    //
    // Im laufenden Betrieb (ReloadLicense) erscheint der Hinweis nur bei einer neuen Warnstufe,
    // dann auch trotz "Später erinnern". Sitzungen ohne Dashboard-Recht (User-Geräte) bekommen
    // nur bei abgelaufener Lizenz einen eigenen Text ohne "Dashboard öffnen".
    /// <param name="anlass">Für das Betriebs-Log, z. B. „Start“ oder „Timer“.</param>
    private void ShowLicenseReminderToastIfNeeded(bool isPostInstallStart, string anlass)
    {
        var now = DateTime.UtcNow;
        var warning = LicenseWarningEvaluator.Evaluate(_license, now);
        var previous = _lastLicenseWarningLevel;
        _lastLicenseWarningLevel = warning.Level;
        var nextCheck = LicenseRecheckSchedule.NextCheckUtc(_license, now);
        if (isPostInstallStart)
        {
            BetriebsLog.Info(LicenseCheckLog.Modul, LicenseCheckLog.Pruefung(
                anlass, _license, previous, warning.Level, hinweisFaellig: false, "Start durch den Installer", nextCheck, now));
            return;
        }

        var mayOpenDashboard = DashboardAccessGuard.CurrentUserMayOpenDashboard(_deployment);
        var due = LicenseReminderTrigger.ShouldShow(previous, warning.Level, isUserDevice: !mayOpenDashboard, LicenseReminderStateStore.IsSnoozed(now));
        BetriebsLog.Info(LicenseCheckLog.Modul, LicenseCheckLog.Pruefung(anlass, _license, previous, warning.Level, due, null, nextCheck, now));
        if (!due)
        {
            if (previous is not null && previous != warning.Level && _licenseReminderToast is { } offen)
            {
                BetriebsLog.Info(LicenseCheckLog.Modul, LicenseCheckLog.HinweisGeschlossen(previous.Value, warning.Level));
                offen.Close();
            }

            return;
        }

        _licenseReminderToast?.Close();
        LicenseReminderToastWindow toast;
        try
        {
            toast = new LicenseReminderToastWindow(warning, mayOpenDashboard ? OpenDashboardDirectly : null);
            // Ein älterer, gerade ausblendender Toast darf beim Schließen nicht den Verweis auf diesen löschen.
            toast.Closed += (sender, _) =>
            {
                if (ReferenceEquals(_licenseReminderToast, sender))
                {
                    _licenseReminderToast = null;
                }
            };
            _licenseReminderToast = toast;
            toast.Show();
        }
        // Der Agent soll weiterlaufen; der Hinweis kommt bei der nächsten neuen Warnstufe oder beim nächsten Start wieder.
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException)
        {
            _licenseReminderToast = null;
            BetriebsLog.Warnung(LicenseCheckLog.Modul, LicenseCheckLog.HinweisNichtAngezeigt(warning.Level, $"Fenster ließ sich nicht öffnen ({ex.GetType().Name})"), ex);
            return;
        }

        if (toast.IsVisible)
        {
            BetriebsLog.Info(LicenseCheckLog.Modul, LicenseCheckLog.HinweisAngezeigt(warning.Level, mayOpenDashboard));
        }
        else
        {
            BetriebsLog.Warnung(LicenseCheckLog.Modul, LicenseCheckLog.HinweisNichtAngezeigt(warning.Level, "Fenster ist nach dem Öffnen nicht sichtbar"));
        }
    }

    /// <summary>Lizenz neu lesen und wie beim Start bewerten (Sperre, Hinweis); nur auf dem UI-Thread.</summary>
    /// <param name="anlass">Für das Betriebs-Log, z. B. „Timer“ oder „Lizenz eingespielt“.</param>
    private void ReloadLicense(string anlass)
    {
        try
        {
            _license = LicenseRuntime.LoadCurrent(_deployment.CustomerGroupId, Convert.FromHexString(_deployment.LicensePublicKeyHex), _license);
            RefreshLicenseLimitState();
            ShowLicenseReminderToastIfNeeded(isPostInstallStart: false, anlass);
        }
        catch (Exception ex)
        {
            CrashLogger.Log(nameof(HaelpMi.Agent), "Lizenz neu prüfen", ex);
        }
        finally
        {
            // Auch nach einem Fehler weiter planen, sonst prüft der Agent bis zum nächsten Import nie wieder.
            ScheduleLicenseRecheck();
        }
    }

    // Der Timer zählt verstrichene Laufzeit, nicht die Uhrzeit: Nach Standby oder einer Uhrumstellung käme die Prüfung zu spät.
    private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Resume)
        {
            Dispatcher.BeginInvoke(() => ReloadLicense("Standby beendet"));
        }
    }

    private void OnSystemTimeChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => ReloadLicense("Uhrzeit geändert"));

    private void ScheduleLicenseRecheck()
    {
        var now = DateTime.UtcNow;
        var due = LicenseRecheckSchedule.NextCheckUtc(_license, now) - now;
        _licenseRecheckTimer?.Change(due < TimeSpan.Zero ? TimeSpan.Zero : due, Timeout.InfiniteTimeSpan);
    }

    // Nutzerbericht 03.09.2026: nach erfolgreichem "Lizenz einspielen" im Admin-Dashboard
    // (separater Prozess, siehe HaelpMi.Config) blieb ein noch offenes Erinnerungs-Popup
    // veraltet stehen - "sobald eine aktive Lizenz erscheint, müssen die veralteten
    // Meldungen automatisch verschwinden". Config schickt dafür IpcCommandType.LicenseRenewed.
    private Task<IpcResponse> HandleLicenseRenewedRequestAsync()
    {
        // Issue #59/#60: ohne Neuladen bliebe eine gerade erst hochgesetzte UserLimit-Grenze
        // bis zum nächsten Programmneustart wirkungslos - "Aktivierung ... durch neue
        // Lizenz" (Issue #59) braucht den frischen Stand sofort, nicht erst danach.
        // Sofort lesen, damit der Announce unten schon die neue Lizenz trägt; Hinweis und Timer auf dem UI-Thread.
        _license = LicenseRuntime.LoadCurrent(_deployment.CustomerGroupId, Convert.FromHexString(_deployment.LicensePublicKeyHex), _license);
        Dispatcher.BeginInvoke(() =>
        {
            _licenseReminderToast?.Close();
            ReloadLicense("Lizenz eingespielt");
        });

        // Nutzerwunsch 07.09.2026 ("Update soll sofort an alle Geräte verteilt werden"): der
        // nächste Announce führt die frisch importierte Lizenz jetzt schon mit (siehe
        // BuildIdentity-Verdrahtung von DiscoveryService unten) - nicht erst beim nächsten
        // natürlichen Boot-Call warten, sondern sofort selbst einen anstoßen.
        _ = _discovery?.AnnounceAsync();
        return Task.FromResult(new IpcResponse(true));
    }

    /// <summary>
    /// Issue #113: Config hat gerade OwnSettings.LicenseOverride direkt auf der Platte
    /// geschrieben (Admin hat sich im Geräte-Tab selbst (de-)aktiviert) - hier neu von der
    /// Platte laden, damit die eigene Sende-/Empfangssperre (AlarmFlowCoordinator, über
    /// RefreshLicenseLimitState) sofort greift, statt erst beim nächsten Programmstart.
    /// Anschließend sofort per Broadcast/Unicast ans Netz weitergeben, statt auf den
    /// nächsten natürlichen Boot-Call zu warten - gleiches Sofort-Muster wie
    /// HandleLicenseRenewedRequestAsync oben.
    /// </summary>
    private async Task<IpcResponse> HandleOwnLicenseOverrideChangedRequestAsync()
    {
        _settings = _settingsStore.Load();
        RefreshLicenseLimitState();

        if (_settings.LicenseOverrideSetAtUtc is { } setAtUtc)
        {
            await (_discovery?.AnnounceSelfLicenseOverrideAsync(_settings.LicenseOverride, setAtUtc) ?? Task.CompletedTask);
        }

        return new IpcResponse(true);
    }

    /// <summary>
    /// Issue #59/#60-Nachtrag "Lizenz sofort verteilen": ein Peer hat in seinem Boot-Call
    /// eine Lizenz mitgeteilt - eigenständig nachprüfen (Signatur + Kundengruppe, siehe
    /// LicenseImporter.TryAdoptFromPeer) und nur bei echtem Zugewinn übernehmen: keine eigene
    /// Lizenz, oder die mitgeteilte ist gültig und die eigene abgelaufen, oder bei gleichem
    /// Status ist die mitgeteilte neuer. Betrifft typischerweise ein Gerät, das
    /// bisher als lizenzlos/lizenzüberschritten galt und jetzt durch die frisch importierte
    /// Lizenz des Admins wieder ins Kontingent passt.
    /// </summary>
    private void OnPeerLicenseObserved(object? sender, PeerLicenseInfo info)
    {
        var adopted = LicenseImporter.TryAdoptFromPeer(
            info.LicenseKeyText, _deployment.CustomerGroupId, Convert.FromHexString(_deployment.LicensePublicKeyHex), _license.License);
        if (!adopted)
        {
            return;
        }

        // Lesen gleich hier für die Audit-Zeile; Hinweis und Timer auf dem UI-Thread (wir sind im Discovery-Empfang).
        _license = LicenseRuntime.LoadCurrent(_deployment.CustomerGroupId, Convert.FromHexString(_deployment.LicensePublicKeyHex), _license);
        Dispatcher.BeginInvoke(() => ReloadLicense("Lizenz von Peer übernommen"));
        _auditLog.Append($"Lizenz von Peer deviceId={info.DeviceId} übernommen (IssuedAtUtc={_license.License?.IssuedAtUtc:O})");

        // Weiterverbreiten (Gossip-Welle, wie Config-Sync): Peers, die diesen direkten
        // Kontakt verpasst haben, lernen die Lizenz beim nächsten Announce von UNS.
        _ = _discovery?.AnnounceAsync();
    }

    /// <summary>
    /// Issue #94-Nachtrag "Vorgemerkte Downgrade-Lizenz gruppenweit verteilen": ein Peer hat
    /// in seinem Boot-Call eine bei ihm vorgemerkte Downgrade-Lizenz mitgeteilt - eigenständig
    /// nachprüfen (siehe LicenseImporter.TryAdoptPendingFromPeer) und nur bei echtem Zugewinn
    /// übernehmen, damit alle Geräte derselben Kundengruppe synchron zum selben Ablaufdatum
    /// wechseln, egal auf welchem Admin-Gerät der Downgrade ursprünglich eingespielt wurde.
    /// </summary>
    private void OnPeerPendingLicenseObserved(object? sender, PeerPendingLicenseInfo info)
    {
        var publicKeyBytes = Convert.FromHexString(_deployment.LicensePublicKeyHex);
        var ownPending = LicenseReader.LoadPending(_deployment.CustomerGroupId, publicKeyBytes);
        if (ownPending.ReadFailedSinceUtc is not null || _license is { License: null, ReadFailedSinceUtc: not null })
        {
            return; // Ohne lesbaren eigenen Stand fehlt der Vergleich; eine veraltete Vormerkung könnte sich sonst durchsetzen.
        }

        var adopted = LicenseImporter.TryAdoptPendingFromPeer(info.PendingLicenseKeyText, _deployment.CustomerGroupId, publicKeyBytes, _license.License, ownPending.License);
        if (!adopted)
        {
            return;
        }

        _auditLog.Append($"Vorgemerkte Downgrade-Lizenz von Peer deviceId={info.DeviceId} übernommen");

        // Weiterverbreiten wie bei OnPeerLicenseObserved (Gossip-Welle).
        _ = _discovery?.AnnounceAsync();
    }

    /// <summary>
    /// Issue #61-Nachtrag (Propagierungs-Bugfix 08.09.2026, Nutzerbericht "Deaktivieren/
    /// Aktivieren im Geräte-Tab hat keine Wirkung"): eine im Geräte-Tab getroffene
    /// Aktivieren/Deaktivieren-Entscheidung ÜBER DIESES Gerät, gelernt über Gossip (siehe
    /// DiscoveryService.OwnLicenseOverrideObserved). "Neuester Zeitstempel gewinnt" wie bei
    /// DeviceEntry.LicenseOverrideSetAtUtc, damit eine verspätet eintreffende ältere
    /// Gossip-Meldung eine schon übernommene neuere Entscheidung nicht zurückdreht. Frisch
    /// von der Platte geladen statt der eigenen _settings-Feldkopie (wie ConfigSyncService.
    /// ApplyToSelf) - minimiert das Race mit einem parallel offenen ConfigWindow, das die
    /// Datei aus einem älteren Ladezeitpunkt heraus überschreiben könnte.
    /// </summary>
    private void OnOwnLicenseOverrideObserved(object? sender, OwnLicenseOverrideInfo info)
    {
        var settings = _settingsStore.Load();
        if (settings.LicenseOverrideSetAtUtc >= info.SetAtUtc)
        {
            return;
        }

        settings.LicenseOverride = info.Override;
        settings.LicenseOverrideSetAtUtc = info.SetAtUtc;
        _settingsStore.Save(settings);
        _settings = settings;

        RefreshLicenseLimitState();
        _auditLog.Append($"Eigener Lizenz-Override übernommen: {info.Override} (SetAtUtc={info.SetAtUtc:O})");
    }

    /// <summary>
    /// Issue #61-Nachtrag (Fehlerbericht "Löschen im Geräte-Tab deaktiviert das Gerät
    /// nicht wirklich"): eine im Geräte-Tab getroffene "Deinstalliert"-Entscheidung ÜBER
    /// DIESES Gerät, gelernt über Gossip (siehe DiscoveryService.OwnDeviceRemovedObserved).
    /// "Neuester Zeitstempel gewinnt" wie beim Override (Nachtrag 08.09.2026: Removed ist
    /// seit der "Deinstalliert"-Neufassung KEIN reines "kann nur auf true wechseln" mehr -
    /// eine Neuinstallation kann die Markierung über denselben Gossip-Pfad auch wieder auf
    /// false setzen, siehe DeviceStore.Upsert/LastInstalledAtUtc).
    /// </summary>
    private void OnOwnDeviceRemoved(object? sender, OwnDeviceRemovedInfo info)
    {
        var settings = _settingsStore.Load();
        if (settings.RemovedSetAtUtc >= info.SetAtUtc)
        {
            return;
        }

        settings.Removed = info.Removed;
        settings.RemovedSetAtUtc = info.SetAtUtc;
        _settingsStore.Save(settings);
        _settings = settings;

        _auditLog.Append($"Eigener Deinstalliert-Status übernommen: {info.Removed} (SetAtUtc={info.SetAtUtc:O})");
        ShowDeviceRemovedToastIfNeeded();
    }

    /// <summary>
    /// Issue #61-Nachtrag: zeigt den "Gerät entfernt"-Hinweis, solange OwnSettings.Removed
    /// gesetzt ist - aufgerufen beim Start (bereits vorher gelöscht) und sofort, sobald die
    /// Löschung per Gossip neu eintrifft (<see cref="OnOwnDeviceRemoved"/>). Schließt einen
    /// noch offenen Hinweis umgekehrt auch wieder, sobald die Markierung (z. B. durch eine
    /// Neuinstallation) aufgehoben wurde.
    /// </summary>
    private void ShowDeviceRemovedToastIfNeeded()
    {
        if (!_settings.Removed)
        {
            _deviceRemovedToast?.Close();
            return;
        }

        if (_deviceRemovedToast is not null)
        {
            return;
        }

        _deviceRemovedToast = new DeviceRemovedToastWindow(AppPaths.FindUninstallerExecutable);
        _deviceRemovedToast.Closed += (_, _) => _deviceRemovedToast = null;
        _deviceRemovedToast.Show();
    }

    /// <summary>
    /// Issue #59/#60: zeigt/schließt den Lizenzlimit-Toast passend zum aktuellen
    /// Deaktivierungs-Zustand dieses Geräts - aufgerufen beim Start, bei jedem Boot-Call-
    /// Update (neues Gerät gesehen, Kontingent könnte sich dadurch geändert haben) und nach
    /// einem frisch eingespielten Lizenz-Update.
    /// </summary>
    private void RefreshLicenseLimitState()
    {
        var reason = _coordinator!.GetOwnLicenseBlockReason();

        // Bugfix 07.09.2026: BeginInvoke statt Invoke - dieser Aufruf kann von
        // DiscoveryService's Empfangs-Thread aus kommen (DeviceUpdated/PeerLicenseObserved),
        // SYNCHRON innerhalb von HandleDatagramAsync. Ein blockierendes Invoke hätte dort im
        // ungünstigen Fall (UI-Thread gerade mit etwas anderem beschäftigt) die gesamte
        // Boot-Call-Verarbeitung dieses einen Empfangs-Threads verzögert/blockiert - bei
        // einem UDP-Empfangsloop, der Nachrichten sequenziell abarbeitet, wirkt sich das auf
        // ALLE folgenden Boot-Calls aus, nicht nur auf diesen einen. BeginInvoke reiht die
        // UI-Arbeit nur ein und kehrt sofort zurück.
        System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
        {
            // Issue #113 (Nutzerkorrektur 21.09.2026): für ein Admin-Gerät bedeutet "disabled"
            // seit Issue #113 ausschließlich den bewussten Selbst-Override im Geräte-Tab
            // (LicenseLimitGuard.EffectiveOverride hält ein Admin-Gerät sonst immer
            // ForceEnabled) - kein Fehlerzustand, über den per Toast zu informieren wäre, wie
            // bei einer echten Lizenzkontingent-Überschreitung eines User-Geräts. Senden/
            // Empfangen wird trotzdem ganz normal über AlarmFlowCoordinator/AlarmChannel
            // gesperrt (siehe dort), nur eben lautlos - Config-Sync/Discovery bleiben aktiv.
            if (_deployment.Role == Role.Admin)
            {
                _licenseLimitToast?.Close();
                return;
            }

            if (reason == LicenseBlockReason.None)
            {
                _licenseLimitToast?.Close();
            }
            else if (_licenseLimitToast is null)
            {
                _licenseLimitToast = new LicenseLimitToastWindow(reason, null);
                _licenseLimitToast.Closed += (_, _) => _licenseLimitToast = null;
                _licenseLimitToast.Show();
            }
            else
            {
                _licenseLimitToast.ShowReason(reason);
            }
        });
    }

    private static int? ParseUpdateTestPort(string[] args)
    {
        const string prefix = "--update-test-port=";
        var arg = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal));
        return arg is not null && int.TryParse(arg[prefix.Length..], out var port) ? port : null;
    }

    // Separater Helfer statt Inline-Check (gleiches Muster wie ParseUpdateTestPort oben).
    // Kein eigener Unit-Test dafür (HaelpMi.Agent hat wie ParseUpdateTestPort daneben
    // grundsätzlich keine Testinfrastruktur/InternalsVisibleTo - eine würde hier isoliert
    // nur für diese eine Zeile aufgesetzt, das wäre Aufwand ohne Gegenwert). Der eigentliche
    // schtasks-Aufruf ist ohnehin System-verändernd und damit HaelpMi.Installer.Tests
    // vorbehalten (siehe docs/wissen/test-strategie.md) - Testfall dafür ist unten formuliert.
    private static bool ShouldRegisterAutostartOnly(string[] args) =>
        args.Contains("--register-autostart", StringComparer.Ordinal);

    // Kein eigener Unit-Test (gleicher Grund wie bei ShouldRegisterAutostartOnly oben).
    private static bool ShouldNotifyUninstallOnly(string[] args) =>
        args.Contains("--notify-uninstall", StringComparer.Ordinal);

    // Issue #68: gesetzt nur auf dem Agent-Start, den der Installer selbst direkt nach der
    // Installation auslöst (siehe HaelpMiCommon.iss.inc [Run]) - unterdrückt auf diesem einen
    // Start sowohl den Lizenz-Erinnerungs- als auch den Lizenzlimit-Toast, siehe OnStartup.
    private static bool IsPostInstallStart(string[] args) =>
        args.Contains("--post-install", StringComparer.Ordinal);

    /// <summary>
    /// Testmodus für die Update-Pipeline (Abschnitt 11, per HaelpMi.UpdateService
    /// gestartet): prüft NUR, ob dieser Build startet und die bestehende Installation
    /// (settings.json/deployment.json) lesen kann - bindet bewusst KEINEN der echten
    /// Netzwerk-Dienste (Discovery/Alarm/ConfigSync/...), sendet keinen Boot-Call,
    /// registriert keinen Autostart. Ein vollwertiger Parallelbetrieb auf Alternativ-
    /// Ports würde echten Netzwerkverkehr mit identischer Geräte-/Kunden-Gruppen-ID
    /// erzeugen und andere Geräte im Netz verwirren - für "startet der neue Build
    /// überhaupt" reicht ein isolierter Selbsttest, der lokal antwortet, sobald der
    /// UpdateOrchestrator (auf der Produktivinstanz) danach fragt.
    /// </summary>
    private void RunUpdateSelfTestAndExit(int testPort)
    {
        TcpListener? listener = null;
        try
        {
            var settings = _settingsStore.Load();
            var deployment = DeploymentInfoStore.Load();
            _ = LiveIdentityFactory.Create(settings, deployment);

            listener = new TcpListener(IPAddress.Loopback, testPort);
            listener.Start();

            var acceptTask = listener.AcceptTcpClientAsync();
            if (!acceptTask.Wait(TimeSpan.FromSeconds(30)))
            {
                return; // niemand hat innerhalb der Frist angefragt - einfach beenden, zählt als Fehlschlag
            }

            using var client = acceptTask.Result;
            using var stream = client.GetStream();
            var okBytes = System.Text.Encoding.UTF8.GetBytes("OK\n");
            stream.Write(okBytes);
        }
        catch (Exception)
        {
            // Fehlgeschlagener Selbsttest: ohne Antwort beenden - der Orchestrator wertet
            // "keine/ungültige Antwort innerhalb des Timeouts" als Fehlschlag.
        }
        finally
        {
            listener?.Stop();
            Shutdown();
        }
    }

    /// <summary>
    /// Siehe Aufrufstelle in OnStartup: registriert nur den Autostart-Task und beendet sich
    /// sofort - kein Fenster, keine Netzwerkdienste, keine Einzelinstanz-Sperre (läuft kurz
    /// VOR dem eigentlichen Produktivprozess, würde sonst mit dessen Mutex kollidieren).
    /// Exit-Code 0 = registriert, 1 = fehlgeschlagen (der Installer wertet das nicht hart
    /// aus - schlägt es hier fehl, greift weiterhin der bestehende Selbstheilungsversuch im
    /// normalen Agent-Start plus die Tray-Meldung an den Admin als Rückfallebene).
    /// </summary>
    private void RunRegisterAutostartOnlyAndExit()
    {
        var executablePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
        var ok = !string.IsNullOrEmpty(executablePath) && AutostartRegistrar.EnsureRegistered(executablePath, out _);
        Shutdown(ok ? 0 : 1);
    }

    /// <summary>
    /// Siehe Aufrufstelle in OnStartup und DiscoveryService.AnnounceSelfRemovedAsync -
    /// meldet die eigene Deinstallation aktiv ans Netz (Broadcast + Direct-Unicast an
    /// jeden bisher bekannten Peer), statt darauf zu warten, dass ein Admin sie manuell im
    /// Geräte-Tab nachträgt. Best-effort: eine fehlgeschlagene Meldung (z. B. kein Netz
    /// mehr verfügbar) darf die eigentliche Deinstallation nicht verhindern - der Admin
    /// kann notfalls manuell nachmarkieren (DeviceStore.SetRemoved).
    /// </summary>
    private void RunNotifyUninstallAndExit()
    {
        // Bugfix 10.09.2026 (Fehlerbericht "Uninstaller haengt bei 0%", Issue #111): lief
        // hier bisher direkt synchron blockierend (.GetAwaiter().GetResult()/.Wait()) auf
        // dem WPF-UI-Thread, INNERHALB von OnStartup - also bevor dessen Dispatcher-Pump
        // (Dispatcher.Run()) ueberhaupt gestartet ist. WPF installiert aber schon zu diesem
        // Zeitpunkt einen DispatcherSynchronizationContext auf diesem Thread. Jedes await
        // in AnnounceSelfRemovedAsync/DiscoveryService, das nicht rein synchron durchlaeuft
        // (z. B. ein UDP-Send an einen von mehreren bekannten Peers, der minimal laenger
        // braucht als eine Instant-Completion), plant seine Fortsetzung ueber genau diesen
        // Dispatcher ein - der nie abgeholt wird, weil der Pump noch nicht laeuft und der
        // Thread blockiert ist: Deadlock, der Uninstaller (der auf das Prozessende wartet)
        // haengt fuer immer bei 0%. Task.Run fuehrt die Arbeit auf einem Threadpool-Thread
        // ohne SynchronizationContext aus - Fortsetzungen laufen dort ganz normal weiter,
        // unabhaengig davon, ob irgendwo synchron auf sie gewartet wird.
        Task.Run(async () =>
        {
            try
            {
                var settings = _settingsStore.Load();
                var deployment = DeploymentInfoStore.Load();
                var identity = LiveIdentityFactory.Create(settings, deployment);

                var discovery = new DiscoveryService(() => identity);
                try
                {
                    discovery.StartListening();
                    await discovery.AnnounceSelfRemovedAsync();

                    // Kurze Gnadenfrist, damit die zuletzt abgeschickten UDP-Pakete den
                    // Netzwerkadapter sicher noch verlassen, bevor dieser Prozess (und gleich
                    // danach der Uninstaller die Programmdateien) verschwindet.
                    await Task.Delay(TimeSpan.FromMilliseconds(500));
                }
                finally
                {
                    await discovery.DisposeAsync();
                }
            }
            catch (Exception)
            {
                // best-effort, siehe Methodenkommentar
            }
        }).GetAwaiter().GetResult();

        Shutdown();
    }

    private LiveIdentity BuildIdentity() => LiveIdentityFactory.Create(_settings, _deployment);

    private void StartBackgroundServices()
    {
        // Bugfix 06.08.2026 (Fehlerbericht "Dashboard startet nicht" + Crash-Log-Fund:
        // AlarmTcpListener.Start SocketException "Only one usage of each socket address"
        // auf einer KOMPLETT FRISCHEN VM ohne jede Vorinstallation - also kein Altprozess-
        // Problem, sondern ein Race): der IPC-Server (für Config.exe's "läuft der Agent
        // schon?"-Ping, siehe HaelpMi.Config/App.xaml.cs EnsureAgentIsRunningAsync) stand
        // bisher GANZ AM ENDE dieser Methode - nach Discovery/Alarm-Listener/ConfigSync/
        // Update-Verteilung/Hotkeys, lauter Schritten, die spürbar Zeit brauchen. Der
        // [Run]-Abschnitt des Installers startet Agent.exe UND Config.exe (mit
        // --open-dashboard) fast gleichzeitig (beide "nowait", siehe
        // installer/HaelpMiCommon.iss.inc). Traf Config.exe's Ping in dieser Lücke ein,
        // bevor der IPC-Server überhaupt lief, wertete Config.exe das fälschlich als
        // "Agent läuft nicht" und startete einen ZWEITEN Agent-Prozess - der kollidierte
        // dann beim Binden des Alarm-TCP-Ports mit dem ersten (genau die geloggte
        // Exception). Jetzt: IPC-Server so früh wie möglich starten. Die drei zusätzlichen
        // Handler werden weiterhin VOR Start() registriert (unverändert sicher) - sie
        // greifen auf _discovery/_coordinator erst beim tatsächlichen Aufruf zu, und diese
        // rein synchrone (nicht awaitete) Methode hat beide längst gesetzt, bevor der
        // AcceptLoop nach dem Verlassen dieser Methode überhaupt die erste Chance bekommt,
        // eine echte Anfrage zu verarbeiten.
        _ipcServer = new IpcServer();
        _ipcServer.On(IpcCommandType.Rebroadcast, HandleRebroadcastRequestAsync);
        _ipcServer.On(IpcCommandType.SearchAgain, HandleSearchAgainRequestAsync);
        _ipcServer.On(IpcCommandType.SelfTest, HandleSelfTestRequestAsync);
        _ipcServer.On(IpcCommandType.LicenseRenewed, HandleLicenseRenewedRequestAsync);
        _ipcServer.On(IpcCommandType.OwnLicenseOverrideChanged, HandleOwnLicenseOverrideChangedRequestAsync);
        _ipcServer.On(IpcCommandType.UpdateArea, HandleUpdateAreaRequestAsync);
        _ipcServer.OnHold(IpcCommandType.HotkeyCapture, () => _hotkey!.Suspend());
        _ipcServer.Start();

        var executablePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
        if (!string.IsNullOrEmpty(executablePath))
        {
            // Best-effort (5.7): if GPO blocks task creation, the Agent still runs for
            // this session - see Pflichtenheft 6./8. for the known rollout risk.
            //
            // Bugfix 08.08.2026 (Fehlerbericht "Autostart nach Geräteneustart geht nicht"):
            // live nachgestellt - schtasks.exe /Create mit /SC ONLOGON kann mit "Access is
            // denied" fehlschlagen (in dieser Testumgebung reproduzierbar, unabhängig von
            // /RL; andere Trigger-Typen wie /SC ONCE funktionieren auf demselben Konto
            // problemlos - passt zu einer Richtlinieneinschränkung genau für
            // Anmelde-Trigger, wie im Kommentar oben schon vermutet). Der eigentliche Fehler
            // war nicht "es kann fehlschlagen" (das ist umgebungsabhängig, nicht reparierbar
            // ohne GPO-Änderung) - sondern dass ein Fehlschlag bisher komplett spurlos war
            // (out _ verwarf die Fehlermeldung). Jetzt gemerkt und nach InitializeTrayIcon()
            // sichtbar gemacht (Audit-Log + Tray-Sprechblase), damit ein Admin das
            // überhaupt bemerken und per GPO nachrüsten kann, statt es nie zu erfahren.
            _autostartRegistered = AutostartRegistrar.EnsureRegistered(executablePath, out _autostartError);
            if (!_autostartRegistered)
            {
                _auditLog.Append($"Autostart-Registrierung fehlgeschlagen: {_autostartError}");
            }
        }

        _feedbackChannel = new AlarmFeedbackChannel(BuildIdentity, _auditLog.Append);
        _feedbackChannel.Start();

        _coordinator = new AlarmFlowCoordinator(BuildIdentity, () => _settings, _sharedConfigStore.LoadOrCreate, () => _license, _feedbackChannel);
        _coordinator.MaintenanceHint.Due += (_, _) => ShowMaintenanceHint();

        // Issue #9 (Fast User Switching ohne Logout/Reboot): AlarmChannel entscheidet
        // selbst, ob diese Sitzung den echten TCP-Port hält (Primary) oder als Satellite
        // über den lokalen Relay-Kanal einer anderen Sitzung mitläuft - für den
        // Aufrufer hier kein Unterschied, AlarmReceived feuert in beiden Rollen gleich.
        // Vor dem Boot-Call gestartet: Wer dieses Gerät per Boot-Call kennenlernt, soll es
        // sofort per Alarm erreichen können.
        _listener = new AlarmChannel(BuildIdentity, _auditLog.Append, () => _coordinator!.IsOwnDeviceLicenseDisabled() || _coordinator!.IsOwnDeviceRemoved() || _coordinator!.IsOwnDeviceBlocked());
        _listener.AlarmReceived += (_, args) => _coordinator.HandleIncomingAlarmRequest(args);
        _listener.Start();

        _discovery = new DiscoveryService(BuildIdentity, _auditLog.Append,
            ownLicenseKeyTextProvider: () => _license.License is null ? null : LicenseKeyText.Encode(_license.License),
            ownPendingLicenseKeyTextProvider: () =>
            {
                var pending = LicenseReader.LoadPending(_deployment.CustomerGroupId, Convert.FromHexString(_deployment.LicensePublicKeyHex)).License;
                return pending is null ? null : LicenseKeyText.Encode(pending);
            },
            ownUpdateAnnouncementProvider: () => _updateHost?.Announcement());
        _discovery.StartListening();
        _ = _discovery.AnnounceAsync();

        // Issue #61-Nachtrag (Nutzerbericht "Löschen ist ein Freischein"): einmalig beim
        // eigenen Start zusätzlich jeden bekannten Peer direkt unicasten (kein Heartbeat -
        // reagiert nur auf das Startereignis dieses Prozesses) - holt Tombstones/Overrides
        // nach, die dieses Gerät zwar schon kennt, aber deren letzter Push einen zu diesem
        // Zeitpunkt nicht erreichbaren Peer verpasst hat (siehe DiscoveryService.
        // NotifyKnownPeersDirectlyAsync).
        _ = _discovery.NotifyKnownPeersDirectlyAsync();

        // Issue #59/#60: jeder neu bekannt gewordene Peer kann das eigene Lizenzkontingent
        // verschieben (mehr bekannte Geräte, evtl. auch ein neuer Peer mit früherem
        // FirstSeenUtc über Gossip) - Zustand nach jedem Boot-Call-Update neu bewerten.
        _discovery.DeviceUpdated += (_, _) => RefreshLicenseLimitState();

        // Issue #59/#60-Nachtrag "Lizenz sofort verteilen".
        _discovery.PeerLicenseObserved += OnPeerLicenseObserved;

        // Issue #94-Nachtrag "Vorgemerkte Downgrade-Lizenz gruppenweit verteilen".
        _discovery.PeerPendingLicenseObserved += OnPeerPendingLicenseObserved;

        // Issue #61-Nachtrag "Propagierungs-Bugfix".
        _discovery.OwnLicenseOverrideObserved += OnOwnLicenseOverrideObserved;

        // Issue #61-Nachtrag "Löschen deaktiviert nicht wirklich".
        _discovery.OwnDeviceRemovedObserved += OnOwnDeviceRemoved;

        _configSync = new ConfigSyncService(BuildIdentity, _deviceStore.Load, _auditLog.Append);
        _configSync.SettingsApplied += (_, settings) => _settings = settings;

        // AP 4 (#321): Auf Geräten mit Kundenwurzel kommen Deaktivierung und „deinstalliert“ nur noch aus der signierten
        // Konfiguration, über dieselben Wege wie bisher der Gossip.
        _configSync.OwnLicenseOverrideObserved += OnOwnLicenseOverrideObserved;
        _configSync.OwnDeviceRemovedObserved += OnOwnDeviceRemoved;
        _configSync.ConfigApplied += (_, _) =>
        {
            RegisterHotkeysFromConfig();

            // Nutzerwunsch 20.08.2026 ("fliegender Configaustausch"): sobald dieses Gerät
            // eine neue Config übernommen hat (egal ob per dediziertem Config-Sync-Announce
            // oder per Boot-Call-Nachzieh-Pull, siehe PeerConfigVersionObserved-Verdrahtung
            // unten), sofort den ganz normalen Discovery-Announce erneut ausstrahlen - der
            // führt identity.ConfigVersion ohnehin schon mit (DiscoveryService.BuildMessage).
            // Andere Geräte, die das ursprüngliche Announce verpasst haben (offline, gerade
            // erst gestartet, ...), lernen die neue Version dadurch von UNS statt erst beim
            // eigenen nächsten Boot-Call zu warten - PeerConfigVersionObserved löst bei
            // ihnen denselben Pull aus wie ein regulärer Boot-Call. Macht aus dem einzelnen
            // Config-Sync-Broadcast eine Welle, die sich Gerät für Gerät weiterträgt, statt
            // nur die zufällig zum Zeitpunkt der Änderung online gewesenen zu erreichen.
            _ = _discovery!.AnnounceAsync();
        };
        _configSync.Start();

        // Bugfix 11.08.2026 (Fehlerbericht "frisch installierte Geräte bleiben ohne
        // Config"): der Config-Sync-Broadcast in PublishAsync erreicht nur Geräte, die zum
        // Zeitpunkt der Admin-Änderung schon liefen - ein danach installiertes Gerät hört
        // ihn nie. Der Boot-Call tauscht die ConfigVersion ohnehin schon aus (siehe
        // DiscoveryService.PeerConfigVersionObserved); diese Verdrahtung macht daraus
        // zusätzlich einen Config-Pull-Trigger, symmetrisch für beide Seiten des Austauschs.
        _discovery.PeerConfigVersionObserved += _configSync.OnPeerConfigVersionObserved;

        // Update-Verteilung (AP 7, #324): Freigabe, Abruf von Admin-PCs und Meldungen am PC. Nur in Installationen mit Kundenwurzel;
        // sonst bleibt es beim manuellen Update. Ereignisgesteuert, nie ein Takt.
        _updateHost = UpdateDistributionHost.TryCreate(new UpdateDistributionHostDeps
        {
            Deployment = _deployment,
            Settings = () => _settings,
            Devices = () => _deviceStore.Load(),
            AlarmActive = () => _coordinator!.IsAlarmActive,
            Audit = _auditLog.Append,
            InstalledVersion = () => LiveIdentityFactory.CurrentProgramVersion,
            Announce = () => _ = _discovery!.AnnounceAsync(),
            RunOnUi = action => Dispatcher.BeginInvoke(action),
            DashboardOpen = IsDashboardOpen,
            OpenDashboard = OpenDashboardAfterUpdate,
        });
        if (_updateHost is not null)
        {
            _discovery.PeerUpdateAnnouncementObserved += (_, info) => _ = _updateHost.OnAnnouncementAsync(info);
            _discovery.DeviceUpdated += (_, device) => _ = _updateHost.OnDeviceSeenAsync(device);
            _coordinator.AlarmEnded += (_, _) => _ = _updateHost.OnAlarmEndedAsync();
        }

        _hotkey = new GlobalHotkey();
        _hotkey.ProfilePressed += OnProfileHotkeyPressed;
        _hotkey.RegistrationFailed += (profileId, error) => _auditLog.Append($"hotkey registration failed for profile={profileId}: {error}");
        RegisterHotkeysFromConfig();

        InitializeTrayIcon();

        // Erst jetzt möglich (Tray-Icon existiert erst ab hier) - siehe Kommentar bei der
        // Registrierung oben. Nur eine einmalige Sprechblase pro Prozessstart, nicht
        // wiederholt - Autostart-Status ändert sich innerhalb einer laufenden Sitzung nicht.
        if (!_autostartRegistered)
        {
            _trayIcon?.ShowBalloonTip(
                10000,
                "HälpMi - Autostart nicht eingerichtet",
                "HälpMi startet nach einem Geräteneustart NICHT automatisch (Task-Planer-Registrierung fehlgeschlagen, vermutlich durch eine Richtlinie blockiert). Bitte den Systemadministrator informieren - Details im lokalen Protokoll.",
                System.Windows.Forms.ToolTipIcon.Warning);
        }

        _ = Task.Run(PruefeAusweise);
        _ = Task.Run(MeldeUpdateBereitAsync);
        if (_updateHost is not null)
        {
            _ = Task.Run(_updateHost.StartAsync);
        }
    }

    // Nur nach einem Update: Der Helfer des Update-Dienstes hat diesen Agent gestartet und wartet auf „Bereit“. Ohne seinen
    // Einmalwert (normaler Start) tut das nichts. Scheitert der Selbsttest, meldet der Agent nicht; der Helfer spielt dann den alten Stand zurück.
    private async Task MeldeUpdateBereitAsync()
    {
        try
        {
            var einmalwertDa = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(HaelpMi.Core.UpdateService.Windows.UpdateEnvironmentVariables.ReadyToken));
            if (einmalwertDa)
            {
                BetriebsLog.Info("Update", "Start nach Update: Bereitmeldung an den Update-Dienst beginnt.");
            }

            var gemeldet = await UpdateReadyReporter.RunAsync(() =>
            {
                var befund = UpdateSelbsttest();
                BetriebsLog.Info("Update", $"Selbsttest des Agents: Version {befund.Version}, Konfiguration lesbar {befund.ConfigReadable}, Signieren {befund.SigningWorks}, Port gebunden {befund.ListenerBound}.");
                return befund;
            }, new UpdateServiceClient());
            if (gemeldet is not null)
            {
                BetriebsLog.Info("Update", gemeldet.Value ? "Dem Update-Dienst als bereit gemeldet." : "Meldung an den Update-Dienst nicht angenommen.");
            }
        }
        catch (Exception ex)
        {
            BetriebsLog.Fehler("Update", "Meldung an den Update-Dienst abgebrochen.", ex);
        }
    }

    private static bool IsDashboardOpen()
    {
        using var self = Process.GetCurrentProcess();
        var open = false;
        foreach (var process in Process.GetProcessesByName("HaelpMi.Config"))
        {
            using (process)
            {
                try
                {
                    open |= process.SessionId == self.SessionId && process.MainWindowTitle.Contains("Admin-Dashboard", StringComparison.Ordinal);
                }
                catch (InvalidOperationException)
                {
                    // Der Prozess hat sich gerade beendet; das darf das Update nicht abbrechen.
                }
            }
        }

        return open;
    }

    // Niemand hat gerade geklickt: kein Fehlerfenster, wenn das Öffnen scheitert. Nie über einen Alarm.
    private void OpenDashboardAfterUpdate()
    {
        if (_coordinator!.IsAlarmActive || !DashboardAccessGuard.CurrentUserMayOpenDashboard(_deployment))
        {
            return;
        }

        try
        {
            var configExePath = Path.Combine(AppContext.BaseDirectory, "HaelpMi.Config.exe");
            using var process = Process.Start(new ProcessStartInfo(configExePath, $"--open-dashboard {UpdateFollowUp.TabArgument}") { UseShellExecute = true });
            BetriebsLog.Info("Update", "Dashboard nach dem Update wieder geöffnet.");
        }
        catch (Exception ex)
        {
            BetriebsLog.Fehler("Update", "Das Dashboard ließ sich nach dem Update nicht öffnen. Es lässt sich über das Startmenü öffnen.", ex);
        }
    }

    private AgentSelfTestReport UpdateSelbsttest()
    {
        var konfigurationLesbar = false;
        try
        {
            _sharedConfigStore.LoadOrCreate();
            konfigurationLesbar = true;
        }
        catch (Exception ex)
        {
            BetriebsLog.Fehler("Update", "Selbsttest: Konfiguration nicht lesbar.", ex);
        }

        var signierenGeht = !string.IsNullOrEmpty(_deployment.KundenwurzelHex)
            && new Eigenpruefung(new WindowsSchluesselverwaltung(), new Ausweisablage(AppContext.BaseDirectory))
                .Pruefe(Schluesselzweck.Geraet, _deployment, _settings.DeviceId) is null;
        var portGebunden = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties()
            .GetActiveTcpListeners().Any(l => l.Port == AppConstants.AlarmTcpPort);
        return new AgentSelfTestReport(LiveIdentityFactory.CurrentProgramVersion, konfigurationLesbar, signierenGeht, portGebunden);
    }

    /// <summary>
    /// Meldet fehlende oder nicht nutzbare Schlüssel. Legt nie neue an: Windows meldet ein fehlendes Recht genauso wie einen
    /// fehlenden Schlüssel. Alarme hängen nicht davon ab.
    /// </summary>
    private void PruefeAusweise()
    {
        try
        {
            if (string.IsNullOrEmpty(_deployment.KundenwurzelHex))
            {
                BetriebsLog.Info("Ausweis", "Installation ohne Kundenwurzel, keine Ausweise zu prüfen.");
                return;
            }

            var pruefung = new Eigenpruefung(new WindowsSchluesselverwaltung(), new Ausweisablage(AppContext.BaseDirectory));
            var zwecke = DashboardAccessGuard.CurrentUserMayOpenDashboard(_deployment)
                ? new[] { Schluesselzweck.Geraet, Schluesselzweck.Admin }
                : [Schluesselzweck.Geraet];
            var fehler = zwecke.Select(z => (Zweck: z, Grund: pruefung.Pruefe(z, _deployment, _settings.DeviceId))).Where(p => p.Grund is not null).ToList();
            if (fehler.Count == 0)
            {
                BetriebsLog.Info("Ausweis", $"Schlüssel und Ausweise geprüft: {string.Join(", ", zwecke)}.");
                return;
            }

            BetriebsLog.Fehler("Ausweis", string.Join("; ", fehler.Select(f => $"{f.Zweck}: {f.Grund}")));
            Dispatcher.BeginInvoke(() => _trayIcon?.ShowBalloonTip(
                10000,
                "HälpMi - Reparatur nötig",
                "Die Schlüssel dieses PCs fehlen oder sind nicht nutzbar. Alarme funktionieren weiter. Bitte den HälpMi-Installer auf diesem PC noch einmal ausführen (Reparatur).",
                System.Windows.Forms.ToolTipIcon.Warning));
        }
        catch (Exception ex)
        {
            BetriebsLog.Fehler("Ausweis", "Prüfung der Schlüssel und Ausweise abgebrochen.", ex);
        }
    }

    // Läuft auf einem Threadpool-Thread in einer verworfenen Aufgabe: unerwartete Fehler hier selbst loggen.
    private static void ShowMaintenanceHint()
    {
        try
        {
            if (new MaintenanceHintLauncher(AppContext.BaseDirectory).Launch())
            {
                BetriebsLog.Info("Alarm", "Wartungshinweis nach Alarm ohne Empfänger an das Hilfsprogramm übergeben.");
            }
        }
        catch (Exception ex)
        {
            BetriebsLog.Warnung("Alarm", "Wartungshinweis nach Alarm ohne Empfänger nicht angezeigt.", ex);
        }
    }

    // Nutzerwunsch 05.08.2026: Tray-Icon zum Öffnen von Konfiguration/Dashboard - siehe
    // Klassenkommentar oben für den Hintergrund. Icon wird aus der laufenden exe selbst
    // extrahiert (ExtractAssociatedIcon) statt aus einer losen Assets-Datei zu laden - die
    // ist über ApplicationIcon nur ins exe-Ressourcen eingebettet, nicht zwingend als
    // eigenständige Datei im Installationsordner vorhanden.
    private void InitializeTrayIcon()
    {
        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
        var icon = (exePath is not null ? System.Drawing.Icon.ExtractAssociatedIcon(exePath) : null)
            ?? System.Drawing.SystemIcons.Application;

        var menu = new System.Windows.Forms.ContextMenuStrip();
        // Nutzerwunsch 06.08.2026: "HälpMi öffnen" beschrieb nicht, was dahinter passiert -
        // für den User-Fall (eigene Hotkeys/Empfängerkreise) ist "konfigurieren" treffender.
        menu.Items.Add("HälpMi konfigurieren", null, (_, _) => OpenConfigOrDashboard());
        if (DashboardAccessGuard.CurrentUserMayOpenDashboard(_deployment))
        {
            // Nutzerwunsch 06.08.2026: Admin soll das Dashboard direkt aus dem Tray
            // erreichen, ohne erst über die normale Konfiguration den dortigen Dashboard-
            // Button suchen zu müssen - identischer Aufruf wie der Start-Menü-Eintrag
            // "HälpMi Dashboard" (siehe installer/HaelpMiCommon.iss.inc). Issue #10: nur
            // beim installierenden Windows-Nutzer - der Agent läuft laut Issue #9 zwar für
            // jede angemeldete Sitzung, dieser Menüpunkt darf dort trotzdem nicht auftauchen.
            menu.Items.Add("Dashboard öffnen", null, (_, _) => OpenDashboardDirectly());
        }
        // Issue #6: allen Rollen zugänglich, deshalb außerhalb des Admin-Ifs oben - anders
        // als Konfiguration/Dashboard braucht "Über mich" keinen eigenen Prozess
        // (HaelpMi.Config.exe), da der Agent HaelpMi.UI ohnehin schon referenziert.
        menu.Items.Add("Über HälpMi", null, (_, _) => new AboutWindow(_deployment).Show());
        menu.Items.Add(FreigabeTexte.GeraetVerifizieren, null, (_, _) => ZeigeVerifizieren());

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = icon,
            Text = "HälpMi",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _trayIcon.DoubleClick += (_, _) => OpenConfigOrDashboard();
    }

    private VerifizierenWindow? _verifizierenWindow;

    private void ZeigeVerifizieren()
    {
        if (_verifizierenWindow is not null)
        {
            _verifizierenWindow.Activate();
            return;
        }

        var fingerabdruck = KonfigurationsVertrauen.Aktuell?.EigenerFingerabdruck(Schluesselzweck.Geraet);
        _verifizierenWindow = new VerifizierenWindow(
            Environment.MachineName, fingerabdruck, _settingsStore.Load().PruefAnsicht,
            ansicht =>
            {
                var settings = _settingsStore.Load();
                settings.PruefAnsicht = ansicht;
                _settingsStore.Save(settings);
            });
        _verifizierenWindow.Closed += (_, _) => _verifizierenWindow = null;
        _verifizierenWindow.Show();
    }

    // Startet HaelpMi.Config.exe genau wie der Start-Menü-Eintrag - öffnet je nach Rolle
    // entweder die normale Konfiguration oder (über den dortigen Button) das Dashboard;
    // keine eigene Logik hier nötig, das Konfigurationsprogramm entscheidet selbst.
    private static void OpenConfigOrDashboard()
    {
        StartConfigExe(null);
    }

    // Nutzerwunsch 06.08.2026: separater Tray-Menüpunkt für Admins, direkter Sprung ins
    // Dashboard statt über die normale Konfiguration - gleicher Aufruf wie der Start-Menü-
    // Eintrag ("--open-dashboard", siehe HaelpMi.Config/App.xaml.cs OnStartup).
    private static void OpenDashboardDirectly()
    {
        StartConfigExe("--open-dashboard");
    }

    // Issue #99: ein Klick auf "HälpMi konfigurieren"/"Dashboard öffnen" ist für den Nutzer
    // ein Shortcut-Start wie jeder andere - bisher verpuffte ein Fehlschlag hier (fehlende
    // exe nach kaputter Installation, Process.Start-Fehler) lautlos, weil der Agent kein
    // eigenes Fenster hat. Eine MessageBox braucht dafür kein Fenster, nur einen laufenden
    // WPF-Dispatcher (den der Agent als Application ohnehin hat).
    private static void StartConfigExe(string? arguments)
    {
        var configExePath = Path.Combine(AppContext.BaseDirectory, "HaelpMi.Config.exe");
        if (!File.Exists(configExePath))
        {
            System.Windows.MessageBox.Show(
                $"HälpMi.Config.exe wurde nicht gefunden ({configExePath}).{Environment.NewLine}Bitte HälpMi neu installieren/reparieren.",
                "HälpMi - Start fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(configExePath, arguments ?? "") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            CrashLogger.Log(nameof(HaelpMi.Agent), "StartConfigExe (Process.Start fehlgeschlagen)", ex);
            System.Windows.MessageBox.Show(
                $"HälpMi.Config.exe konnte nicht gestartet werden:{Environment.NewLine}{ex.Message}",
                "HälpMi - Start fehlgeschlagen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RegisterHotkeysFromConfig()
    {
        var config = _sharedConfigStore.LoadOrCreate();
        _hotkey!.ReplaceAll(config.AlarmProfiles.Select(p => (p.Id, p.Hotkey)));
    }

    private void OnProfileHotkeyPressed(Guid profileId)
    {
        var config = _sharedConfigStore.LoadOrCreate();
        var profile = config.AlarmProfiles.FirstOrDefault(p => p.Id == profileId);
        if (profile is not null)
        {
            _coordinator!.TriggerAlarmProfile(profile);
        }
    }

    private async Task<IpcResponse> HandleRebroadcastRequestAsync()
    {
        _settings = _settingsStore.Load(); // pick up whatever Config just saved

        // Bugfix 26.08.2026 (Fehlerbericht "Admin-Gerät sendet neues/geändertes
        // Alarmprofil erst nach Neustart"): dieser Handler ist der einzige Weg, auf dem
        // das EIGENE Admin-Gerät eine gerade selbst veröffentlichte Config-Änderung
        // mitbekommt (NotifyLocalAgentOfConfigChange in HaelpMi.Config) - der reguläre
        // ConfigSyncService.ConfigApplied-Pfad, der RegisterHotkeysFromConfig() sonst
        // aufruft, feuert für die eigene Änderung nie (der lokale Agent verwirft seinen
        // eigenen Broadcast als Echo, gleiche DeviceId). Ohne diesen Aufruf blieb ein neu
        // angelegtes Profil auf dem sendenden Admin-Gerät selbst ohne registrierte Hotkey-
        // Bindung, obwohl jedes andere Gerät die Änderung sofort bekam.
        RegisterHotkeysFromConfig();

        await _discovery!.AnnounceAsync();
        return new IpcResponse(true);
    }

    private async Task<IpcResponse> HandleSearchAgainRequestAsync()
    {
        // Issue #61-Nachtrag: bewusst mit Gossip-Anhang - "Erneut suchen" ist immer ein
        // gezielter Nutzer-/Admin-Klick (nie ein stiller Hintergrund-Trigger), Grund genug
        // für die etwas größere Nachricht (siehe DiscoveryService.AnnounceAsync).
        await _discovery!.AnnounceAsync(includeKnownDevices: true);

        // Issue #61-Nachtrag (Nutzerbericht 08.09.2026 "Löschen ist ein Freischein"):
        // zusätzlich zum Broadcast oben jeden bekannten Peer (inkl. gerade gelöschter,
        // per letzter bekannter IP) direkt unicasten - siehe dortiger Kommentar.
        await _discovery!.NotifyKnownPeersDirectlyAsync();

        return new IpcResponse(true);
    }

    private async Task<IpcResponse> HandleSelfTestRequestAsync()
    {
        if (_coordinator!.IsOwnDeviceRemoved())
        {
            return new IpcResponse(false, SelfTestFeedback.DeviceRemoved);
        }

        if (_coordinator!.IsOwnDeviceBlocked())
        {
            return new IpcResponse(false, SelfTestFeedback.DeviceBlocked);
        }

        var blockReason = _coordinator!.GetOwnLicenseBlockReason();
        if (blockReason != LicenseBlockReason.None)
        {
            return new IpcResponse(false, LicenseBlockTexts.Message(blockReason));
        }

        var config = _sharedConfigStore.LoadOrCreate();
        var profile = config.AlarmProfiles.FirstOrDefault();
        if (profile is null)
        {
            return new IpcResponse(false, SelfTestFeedback.NoProfile);
        }

        var ok = await _coordinator!.SendSelfTestAsync(profile);
        return ok ? new IpcResponse(true) : new IpcResponse(false, SelfTestFeedback.NotReceived);
    }

    /// <summary>Bereich „Updates“ im Dashboard: Der Agent hält Schlüssel, Ablage und Netz, Config zeigt nur an.</summary>
    private async Task<IpcResponse> HandleUpdateAreaRequestAsync(IpcRequest request)
    {
        if (_updateHost is null)
        {
            return new IpcResponse(false, "Diese Installation hat keine Kundenwurzel; Updates laufen hier nur manuell.");
        }

        UpdateAreaRequest? areaRequest;
        try
        {
            areaRequest = request.Argument is null ? null : UpdateAreaJson.Deserialize<UpdateAreaRequest>(request.Argument);
        }
        catch (System.Text.Json.JsonException)
        {
            areaRequest = null;
        }

        if (areaRequest is null)
        {
            return new IpcResponse(false, "Ungültige Anfrage.");
        }

        var reply = await _updateHost.Area.HandleAsync(areaRequest, CancellationToken.None);
        return new IpcResponse(true, Payload: UpdateAreaJson.Serialize(reply));
    }

    private static string AndereAgentProzesse()
    {
        var eigene = Environment.ProcessId;
        var liste = new List<string>();
        foreach (var p in System.Diagnostics.Process.GetProcessesByName(System.Diagnostics.Process.GetCurrentProcess().ProcessName))
        {
            using (p)
            {
                if (p.Id != eigene)
                {
                    var start = "?";
                    try { start = p.StartTime.ToString("HH:mm:ss.fff"); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                    liste.Add($"{p.Id}@{start}/S{p.SessionId}");
                }
            }
        }

        return string.Join(',', liste);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Ohne explizites Verstecken bleibt ein NotifyIcon nach Prozessende manchmal bis
        // zum nächsten Mausüberfahren als "Geister-Icon" im Tray stehen (bekanntes Windows-
        // Verhalten, kein HälpMi-Bug) - Visible=false vor Dispose räumt zuverlässig auf.
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }

        _hotkey?.Dispose();
        Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        Microsoft.Win32.SystemEvents.TimeChanged -= OnSystemTimeChanged;
        _licenseRecheckTimer?.Dispose();
        _ = _listener?.DisposeAsync();
        _ = _feedbackChannel?.DisposeAsync();
        _ = _configSync?.DisposeAsync();
        _ = _discovery?.DisposeAsync();
        _ = _updateHost?.DisposeAsync();
        _ = _ipcServer?.DisposeAsync();

        if (_ownsSingleInstanceMutex)
        {
            // Nur freigeben, wenn diese Instanz sie auch erworben hat - dieselbe Regel wie
            // im analogen Schutz in HaelpMi.Config/App.xaml.cs (sonst SynchronizationLockException).
            _singleInstanceMutex?.ReleaseMutex();
        }
        _singleInstanceMutex?.Dispose();

        BetriebsLog.Info("Ende", $"Agent beendet, Exit-Code {e.ApplicationExitCode}.");
        if (_startSpurAktiv)
        {
            StartSpur.Schreibe(StartSpurOrdner, StartSpur.Zeile("ende", $"exitcode={e.ApplicationExitCode}"));
        }
        base.OnExit(e);
    }
}
