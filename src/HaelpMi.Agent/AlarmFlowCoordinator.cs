using System.Diagnostics;
using HaelpMi.Core.Audio;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Interop;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Sending;
using HaelpMi.Core.Storage;
using HaelpMi.UI.Windows;

namespace HaelpMi.Agent;

/// <summary>
/// Glues the Core networking/audio pieces to the shared WPF windows (Teil 2, Abschnitt
/// 7/8). Receiver side: an incoming <see cref="AlarmRequestMessage"/> becomes "show/refresh
/// a threshold-gated popup + play a sound" (FR-47/FR-51/FR-52); sender side: a triggered
/// <see cref="AlarmProfile"/> becomes "resolve recipients + run a repeating session + show
/// a status popup" (FR-50/FR-53).
///
/// One <see cref="AlarmPopupWindow"/> per <see cref="AlarmRequestMessage.AlarmSessionId"/>
/// is the whole trick behind FR-51's "öffnet sich beim nächsten Signal erneut, falls
/// vorzeitig geschlossen": a repeat for a session with no tracked window simply creates a
/// fresh one, since the previous one (closed for whatever reason) can no longer be found.
/// </summary>
public sealed class AlarmFlowCoordinator
{
    private const string LogModul = "Alarmempfang";
    private readonly Func<LiveIdentity> _identityProvider;
    private readonly Func<OwnSettings> _settingsProvider;
    private readonly Func<SharedConfig> _sharedConfigProvider;
    private readonly AlarmFeedbackChannel _feedbackChannel;
    private readonly AuditLog _auditLog = new();
    private readonly AlarmSender _sender;
    private readonly DeviceStore _deviceStore = new();
    private readonly MultiDeviceAlarmPlayer _audioPlayer;
    private readonly LicenseLimitGuard _licenseLimitGuard;
    private readonly ReceivedAlarmSessions<AlarmPopupWindow> _receivedSessions = new(AppConstants.AlarmAutoCloseAfterLastSignal);

    private int _activeAlarms;

    /// <summary>Auf diesem PC läuft gerade ein Alarm (empfangenes Fenster offen oder eigene Sitzung aktiv). Updates warten darauf.</summary>
    public bool IsAlarmActive => Volatile.Read(ref _activeAlarms) > 0;

    /// <summary>Der letzte laufende Alarm auf diesem PC ist zu Ende; kann auf einem beliebigen Thread kommen.</summary>
    public event EventHandler? AlarmEnded;

    /// <summary>Ein Alarm beginnt auf diesem PC; ein offener Update-Hinweis weicht ihm.</summary>
    public event EventHandler? AlarmBegan;

    private void AlarmStarted()
    {
        Interlocked.Increment(ref _activeAlarms);
        AlarmBegan?.Invoke(this, EventArgs.Empty);
    }

    private void AlarmFinished()
    {
        if (Interlocked.Decrement(ref _activeAlarms) == 0)
        {
            AlarmEnded?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Löst den neutralen Wartungshinweis nach einem Alarm ohne erreichbare Empfänger aus.</summary>
    public MaintenanceHintScheduler MaintenanceHint { get; } = new(AppConstants.NoRecipientsMaintenanceHintDelay);

    public AlarmFlowCoordinator(
        Func<LiveIdentity> identityProvider,
        Func<OwnSettings> settingsProvider,
        Func<SharedConfig> sharedConfigProvider,
        Func<LicenseCheckResult> licenseProvider,
        AlarmFeedbackChannel feedbackChannel)
    {
        _identityProvider = identityProvider;
        _settingsProvider = settingsProvider;
        _sharedConfigProvider = sharedConfigProvider;
        _feedbackChannel = feedbackChannel;
        _sender = new AlarmSender(_auditLog.Append);
        _audioPlayer = new MultiDeviceAlarmPlayer(_auditLog.Append);
        _licenseLimitGuard = new LicenseLimitGuard(identityProvider, licenseProvider, _deviceStore.Load);
        _feedbackChannel.StatusRelayReceived += (_, relay) => HandleStatusRelay(relay);
    }

    /// <summary>Issue #59/#60: true, solange dieses Gerät wegen Lizenzüberschreitung deaktiviert ist.</summary>
    public bool IsOwnDeviceLicenseDisabled() => _licenseLimitGuard.IsOwnDeviceDisabled();

    public LicenseBlockReason GetOwnLicenseBlockReason() => _licenseLimitGuard.GetOwnBlockReason();

    /// <summary>
    /// Issue #61-Nachtrag ("Löschen deaktiviert nicht wirklich"): true, sobald ein Admin
    /// dieses Gerät im Geräte-Tab gelöscht hat (siehe OwnSettings.Removed) - anders als
    /// <see cref="IsOwnDeviceLicenseDisabled"/> nie wieder rückgängig zu machen, außer
    /// durch eine echte Neuinstallation.
    /// </summary>
    public bool IsOwnDeviceRemoved() => _settingsProvider().Removed;

    /// <summary>true, solange ein Admin diesen PC gesperrt hat (siehe OwnSettings.Blocked); ein Wieder-Zulassen hebt es auf.</summary>
    public bool IsOwnDeviceBlocked() => _settingsProvider().Blocked;

    /// <summary>
    /// Liefert für eine Session die aktuellen Adressen vor jeder weiteren Welle. Wirft nie: Bei
    /// einem Lesefehler sendet die Session mit den bisherigen Adressen weiter. Erwartete Dateifehler
    /// werden nur beim ersten Mal je Session protokolliert (sonst eine Zeile pro Welle), andere immer.
    /// </summary>
    private Func<IReadOnlyList<DeviceEntry>> CreateWaveDeviceLoader(Guid alarmProfileId)
    {
        var fehlerProtokolliert = false;
        return () =>
        {
            try
            {
                return _deviceStore.Load();
            }
            catch (Exception ex)
            {
                var erwartet = ex is System.IO.IOException or UnauthorizedAccessException or System.Text.Json.JsonException;
                if (!erwartet || !fehlerProtokolliert)
                {
                    fehlerProtokolliert |= erwartet;
                    _auditLog.Append($"alarm-Welle: devices.json nicht lesbar, Adressen vom Auslösezeitpunkt bleiben: alarmProfileId={alarmProfileId} {ex.GetType().Name}: {ex.Message}");
                }

                return Array.Empty<DeviceEntry>();
            }
        };
    }

    /// <summary>Called from the TCP listener's background thread when an alarm arrives (FR-9/FR-47).</summary>
    public void HandleIncomingAlarmRequest(AlarmReceivedEventArgs args)
    {
        var request = args.Request;

        // Schneller Ausstieg ohne UI-Thread: hängt der Dispatcher, liefe das Warten unten ins
        // Zeitlimit und eine Welle einer längst abgeschlossenen Session löste trotzdem den Ton
        // aus. Maßgeblich bleibt die Entscheidung im Dispatcher.
        if (_receivedSessions.IsCompleted(request.AlarmSessionId))
        {
            _auditLog.Append($"alarm-Welle für bereits abgeschlossene Session ignoriert: alarmSessionId={request.AlarmSessionId}");
            args.ReportDisplayed(true); // schon gesehen und erledigt
            return;
        }

        // Ein gesperrter Absender löst hier nichts aus. Die Absender-ID ist Selbstauskunft (signierte Alarme folgen mit AP 10/11),
        // die Sperre hält also ehrliche Geräte zurück, keine Fälschung.
        if (_deviceStore.Load().Any(d => d.DeviceId == request.SenderDeviceId && d.Blocked))
        {
            _auditLog.Append($"alarm von gesperrtem Absender ignoriert: deviceId={request.SenderDeviceId}");
            args.ReportDisplayed(false);
            return;
        }

        var settings = _settingsProvider();
        var soundOption = IncomingSoundCatalog.Resolve(settings.IncomingSoundId);

        var vorgangsId = request.AlarmSessionId.ToString();
        BetriebsLog.Debug(LogModul, $"Anzeige angefordert, {MsSeitEmpfang(args)} ms nach dem Empfang.", vorgangsId: vorgangsId);

        IncomingAlarmAction ShowOrRefresh()
        {
            // Entscheidung erst hier auf dem UI-Thread: ein gerade laufendes Schließen ist dann
            // vollständig verbucht, und eine Welle derselben Session öffnet kein zweites Fenster.
            //
            // Bei Fast User Switching bekommt JEDE angemeldete Sitzung ein empfangenes
            // Alarmsignal (siehe AlarmChannel), auch eine gerade weggeschaltete. Ein NEUES erzwungenes Popup dort kann niemand sehen oder
            // wegklicken - lieber gar nicht erst zeigen, als eine Zustellung vortäuschen, die
            // niemand wahrnimmt. Die Quittung an den Sender folgt der Anzeige (ReportDisplayed):
            // sie geht nur raus, wenn diese oder eine andere Sitzung der Maschine das Popup zeigt
            // (siehe AlarmTcpListener, AlarmChannel). Ein schon offenes Popup (aus der Zeit, als
            // diese Sitzung noch aktiv war) wird trotzdem weiter aktualisiert - das erzeugt kein
            // neues Popup.
            // Die Sichtbarkeit wird ebenfalls erst hier geprüft: Bei belegtem UI-Thread kann zwischen Empfang und
            // Anzeige ein Benutzerwechsel liegen.
            var sessionVisible = ActiveSessionDetector.IsCurrentSessionActive();
            var action = _receivedSessions.Decide(request.AlarmSessionId, sessionVisible, out var existing);
            switch (action)
            {
                case IncomingAlarmAction.IgnoreCompletedSession:
                case IncomingAlarmAction.SuppressInactiveSession:
                    return action;
                case IncomingAlarmAction.RefreshOpenPopup:
                    // Same alarm, still on screen - just refresh it (FR-52), don't spam a
                    // second window for every 5-second repeat.
                    existing!.NotifyNewSignalReceived(request.SentAtUtc);
                    return action;
            }

            var popup = new AlarmPopupWindow(
                request.SenderComputerName,
                request.SenderUser,
                request.SenderRoomName,
                request.SenderRoomNumber,
                request.SenderIsRemoteSession,
                request.Text,
                request.ResponseThreshold,
                request.AlarmProfileId,
                request.AlarmSessionId,
                request.SentAtUtc);

            BetriebsLog.Debug(LogModul, $"UI-Thread übernimmt, {MsSeitEmpfang(args)} ms nach dem Empfang.", vorgangsId: vorgangsId);
            popup.ContentRendered += (_, _) => BetriebsLog.Debug(LogModul, $"Popup sichtbar, {MsSeitEmpfang(args)} ms nach dem Empfang.", vorgangsId: vorgangsId);
            popup.OnMyWayRequested += (_, _) => _ = ReportOnMyWayAsync(request, args);
            popup.Closed += (_, _) =>
            {
                _receivedSessions.PopupClosed(request.AlarmSessionId, popup.IsCloseAllowed);
                AlarmFinished();
            };
            _receivedSessions.PopupShown(request.AlarmSessionId, popup);
            popup.Show();
            AlarmStarted();
            BetriebsLog.Debug(LogModul, $"Popup geöffnet (Show), {MsSeitEmpfang(args)} ms nach dem Empfang.", vorgangsId: vorgangsId);

            // Erst bei leerer Warteschlange: Bleibt der UI-Thread nach dem Zeichnen beschäftigt, beantwortet
            // er auch keine UI-Automation-Anfragen; der Abstand zu „Popup sichtbar“ zeigt das.
            popup.Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                () => BetriebsLog.Debug(LogModul, $"UI-Thread frei, {MsSeitEmpfang(args)} ms nach dem Empfang.", vorgangsId: vorgangsId));
            return action;
        }

        // InvokeAsync statt Invoke mit Zeitlimit: Invoke verwirft die Anzeige, wenn der UI-Thread nicht rechtzeitig
        // frei wird. So bleibt sie eingereiht, und die Quittung folgt ihr auch nach der Wartezeit unten.
        var dispatcher = System.Windows.Application.Current.Dispatcher;
        var anzeige = dispatcher.CheckAccess()
            ? Task.FromResult(ShowOrRefresh())
            : dispatcher.InvokeAsync(ShowOrRefresh, System.Windows.Threading.DispatcherPriority.Send).Task;
        args.ReportDisplayed(WasDisplayedAsync(anzeige));

        // Begrenzt warten: Direkt nach der Anmeldung läuft der Dispatcher unter Umständen noch nicht, der Ton soll
        // trotzdem kommen. WaitAny wirft nicht; einen Fehler der Anzeige protokolliert ReportDisplayed.
        if (Task.WaitAny(new Task[] { anzeige }, AppConstants.AlarmDispatcherReadyTimeout) < 0)
        {
            BetriebsLog.Warnung(LogModul, $"UI-Thread belegt, Alarmfenster folgt später ({MsSeitEmpfang(args)} ms nach dem Empfang).", vorgangsId: vorgangsId);
        }

        // Audit-Einträge erst hier, damit ein langsamer Datenträger nicht den UI-Thread festhält.
        switch (anzeige.IsCompletedSuccessfully ? anzeige.Result : (IncomingAlarmAction?)null)
        {
            case IncomingAlarmAction.IgnoreCompletedSession:
                _auditLog.Append($"alarm-Welle für bereits abgeschlossene Session ignoriert: alarmSessionId={request.AlarmSessionId}");
                return;
            case IncomingAlarmAction.SuppressInactiveSession:
                _auditLog.Append($"alarm popup unterdrückt (Sitzung nicht aktiv sichtbar): alarmSessionId={request.AlarmSessionId}");
                return;
        }

        // Eigener Task: Der synchrone Anfang der Tonausgabe (Geräte aufzählen, WASAPI initialisieren)
        // kann kurz nach dem Start sekundenlang dauern und darf weder Quittung noch Empfang aufhalten.
        _ = Task.Run(() => PlaySoundAsync(soundOption, vorgangsId));
    }

    private static async Task<bool> WasDisplayedAsync(Task<IncomingAlarmAction> anzeige) =>
        await anzeige.ConfigureAwait(false) is not IncomingAlarmAction.SuppressInactiveSession;

    private async Task PlaySoundAsync(IncomingSoundCatalog.Option soundOption, string vorgangsId)
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            await _audioPlayer.PlayOnAllActiveDevicesAsync(soundOption);
            BetriebsLog.Debug(LogModul, $"Ton beendet nach {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0} ms.", vorgangsId: vorgangsId);
        }
        catch (Exception ex)
        {
            BetriebsLog.Fehler(LogModul, "Ton für den empfangenen Alarm konnte nicht abgespielt werden.", ex, vorgangsId: vorgangsId);
        }
    }

    private static string MsSeitEmpfang(AlarmReceivedEventArgs args) =>
        Stopwatch.GetElapsedTime(args.ReceivedTimestamp).TotalMilliseconds.ToString("F0");

    /// <summary>Every aggregated status update from the sender (FR-51): keeps a still-open receiver popup's threshold gate current.</summary>
    private void HandleStatusRelay(AlarmStatusRelayMessage relay)
    {
        var popup = _receivedSessions.StatusRelayReceived(relay.AlarmSessionId, relay.SenderStillSending);
        if (popup is null)
        {
            return;
        }

        // Issue #92: gleicher Grund/gleiche Frist wie in HandleIncomingAlarmRequest oben -
        // ein Status-Relay kann ebenso in das Startup-Fenster vor Dispatcher.Run() fallen.
        System.Windows.Application.Current.Dispatcher.Invoke(
            () => popup.UpdateOnTheWayCount(relay.OnTheWayUserNames.Count, relay.SenderStillSending),
            AppConstants.AlarmDispatcherReadyTimeout);
    }

    private async Task ReportOnMyWayAsync(AlarmRequestMessage request, AlarmReceivedEventArgs args)
    {
        var identity = _identityProvider();
        var senderTarget = new DeviceEntry
        {
            DeviceId = request.SenderDeviceId,
            IpAddress = args.SenderAddress.ToString(),
        };

        var message = new AlarmOnMyWayMessage(
            identity.CustomerGroupId, request.AlarmProfileId, request.AlarmSessionId,
            identity.DeviceId, identity.ComputerName, identity.User, identity.RoomName, DateTimeOffset.UtcNow);

        await _feedbackChannel.SendOnMyWayAsync(senderTarget, message);
    }

    /// <summary>Hotkey-triggered send for one <see cref="AlarmProfile"/> (FR-50): resolves this sender's asymmetric recipient set and starts a repeating session.</summary>
    public void TriggerAlarmProfile(AlarmProfile profile)
    {
        var identity = _identityProvider();
        var groups = _sharedConfigProvider().DeviceGroups;

        // Die Tastenkürzel aller Profile sind auf jedem Gerät registriert. Ist dieses Gerät im Profil
        // kein Sender, gehört das Kürzel nicht ihm: keine Sitzung, kein Banner, kein Hinweis.
        if (!RecipientResolver.IsSender(profile, identity.DeviceId, identity.RoomNumber, groups))
        {
            return;
        }

        var removed = IsOwnDeviceRemoved();
        var blocked = IsOwnDeviceBlocked();
        var blockReason = _licenseLimitGuard.GetOwnBlockReason();
        if (SendBlockNotice.For(removed, blockReason, blocked) is { } notice)
        {
            _auditLog.Append($"alarm not sent alarmProfileId={profile.Id} removed={removed} blocked={blocked} blockReason={blockReason}");
            BlockedHintDialog.Show(notice);
            return;
        }

        var devices = _deviceStore.Load();
        var targets = RecipientResolver.ResolveRecipientsForSender(profile, identity.DeviceId, identity.RoomNumber, devices, groups, excludeSender: true);

        // Issue #60: lizenzüberschrittene Empfänger sind für andere unerreichbar (siehe
        // AlarmTcpListener) - sie erst gar nicht anschreiben, statt einen strukturell nie
        // bestätigbaren Verbindungsversuch zu zählen.
        //
        // Issue #61-Nachtrag ("Deinstalliert" bleibt seit der Neufassung sichtbar in
        // devices.json statt wie zuvor entfernt zu werden, siehe DeviceEntry.Removed) -
        // ohne diesen zusätzlichen Filter würde ein deinstalliertes Gerät weiterhin als
        // Empfänger angeschrieben (derselbe "0/1 empfangen, obwohl längst deaktiviert"-Bug
        // wie beim ursprünglichen Fehlerbericht, nur diesmal weil es nicht mehr aus der
        // Liste verschwindet statt weil die Löschung nie ankam).
        targets = RecipientResolver.OnlyActive(targets, _licenseLimitGuard.GetDisabledDeviceIds());

        // Auch ohne Empfänger startet eine Sitzung (eine Welle im Audit-Log, keine Wiederholung): Das
        // Tastenkürzel darf nie wirkungslos bleiben. Das Popup meldet "Kein Empfänger eingestellt!",
        // später folgt ein neutraler Wartungshinweis, der den stillen Alarm nicht verrät.
        var session = new RepeatingAlarmSession(profile, targets, identity, _sender, _feedbackChannel, DateTimeOffset.UtcNow, CreateWaveDeviceLoader(profile.Id));
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var window = new SenderStatusWindow(session, profile.Name);
            window.Show();
        });

        if (targets.Count == 0)
        {
            _ = MaintenanceHint.Schedule();
        }

        _ = RunSessionAsync(session);
    }

    private async Task RunSessionAsync(RepeatingAlarmSession session)
    {
        AlarmStarted();
        try
        {
            await session.RunAsync();
        }
        finally
        {
            session.Dispose();
            AlarmFinished();
        }
    }

    /// <summary>
    /// "Testalarm an mich selbst senden" (FR-27). Läuft seit Nutzerwunsch 20.08.2026 durch
    /// exakt dieselbe Pipeline wie ein echter Alarm (<see cref="RepeatingAlarmSession"/> +
    /// <see cref="SenderStatusWindow"/> mit "gesendet"-Banner und funktionierendem
    /// Abbrechen-Button), nur mit sich selbst als einzigem Ziel - vorher war das ein
    /// isolierter Einzel-Versand ohne jede Rückmeldeschleife: kein Sender-seitiger Listener
    /// nahm die eigene "Ich komme"-Antwort entgegen und relayte sie zurück, wodurch das
    /// Empfänger-Popup nach Klick auf "Ich komme" nie schließbar wurde (Fehlerbericht
    /// "Selbsttest lässt sich nach Ich komme nicht schließen") und auch kein Sender-Banner
    /// erschien. Der Schwellwert wird dabei IMMER auf 1 erzwungen, unabhängig vom im Profil
    /// hinterlegten Wert - bei einem Selbsttest kann ohnehin nur man selbst antworten, ein
    /// höherer, für echte Alarme gedachter Schwellwert wäre hier nie erreichbar.
    /// </summary>
    public Task<bool> SendSelfTestAsync(AlarmProfile profile)
    {
        if (IsOwnDeviceRemoved() || IsOwnDeviceBlocked() || _licenseLimitGuard.IsOwnDeviceDisabled())
        {
            return Task.FromResult(false);
        }

        var identity = _identityProvider();
        var selfTarget = new DeviceEntry
        {
            DeviceId = identity.DeviceId,
            ComputerName = identity.ComputerName,
            User = identity.User,
            RoomName = identity.RoomName,
            RoomNumber = identity.RoomNumber,
            IpAddress = "127.0.0.1",
            TcpPort = AppConstants.AlarmTcpPort,
        };

        var selfTestProfile = new AlarmProfile
        {
            Id = profile.Id,
            Name = profile.Name,
            Text = profile.Text,
            Hotkey = profile.Hotkey,
            ResponseThreshold = 1,
            RecipientAssignments = profile.RecipientAssignments,
        };

        var session = new RepeatingAlarmSession(selfTestProfile, new[] { selfTarget }, identity, _sender, _feedbackChannel, DateTimeOffset.UtcNow);

        // Der Rückgabewert dieser Methode war schon immer nur "kam der allererste Versand
        // an" (IPC-Antwort ans ConfigWindow, siehe HandleSelfTestRequestAsync) - das bleibt
        // unverändert, auch wenn die Session danach im Hintergrund weiterläuft.
        var firstStatus = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnFirstStatus(object? _, AlarmSessionStatus status)
        {
            session.StatusChanged -= OnFirstStatus;
            firstStatus.TrySetResult(status.AckedCount > 0);
        }
        session.StatusChanged += OnFirstStatus;

        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var window = new SenderStatusWindow(session, $"{profile.Name} (Selbsttest)");
            window.Show();
        });

        _ = RunSessionAsync(session);
        return firstStatus.Task;
    }
}
