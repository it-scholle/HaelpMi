namespace HaelpMi.Core.Models;

/// <summary>
/// Fixed, shared network and storage constants. Changing the ports requires every
/// device on the network to update in lockstep, so these are not user-configurable.
/// </summary>
public static class AppConstants
{
    /// <summary>UDP port used for boot-call announce/reply (Phase 1 FR-21/FR-22, Teil 2 Abschnitt 9).</summary>
    public const int DiscoveryUdpPort = 51500;

    /// <summary>
    /// Fest verdrahtete ID der eingebauten "Alle"-Gruppe (Nutzerwunsch 09.08.2026: "Default-
    /// Gruppe, die auch funktioniert, wenn der Admin gerade nicht online ist"). Jedes Gerät
    /// kennt diese ID unabhängig und ganz ohne Config-Sync (siehe <c>SharedConfigStore</c>) -
    /// ihre Mitgliedschaft wird nie aus gespeicherten/synchronisierten DeviceIds gelesen,
    /// sondern bei jeder Alarm-/Sender-Auflösung live aus den per Gossip (Boot-Call-Reply-
    /// Anhang, siehe DiscoveryService/KnownDeviceSummary) bekannten Geräten berechnet (siehe
    /// RecipientResolver). Deshalb braucht "Alle" selbst keine eigene Propagierung.
    /// </summary>
    public static readonly Guid AllDevicesGroupId = new("d3f1a000-a11d-4000-9000-000000000001");

    /// <summary>TCP port each device listens on for incoming alarms (FR-9) and their acks (FR-13).</summary>
    public const int AlarmTcpPort = 51501;

    /// <summary>UDP port for Config-Sync broadcast announces (Teil 2, Abschnitt 10) - "analog zum Boot-Call".</summary>
    public const int ConfigSyncUdpPort = 51502;

    /// <summary>TCP port for pulling the full <see cref="SharedConfig"/> after seeing a newer-version announce.</summary>
    public const int ConfigSyncTcpPort = 51503;

    /// <summary>TCP port for the exclusive edit-lock request/response call (Teil 2, Abschnitt 5).</summary>
    public const int EditLockTcpPort = 51504;

    /// <summary>TCP port for post-trigger alarm feedback ("bin unterwegs" + status relay, Teil 2, Abschnitt 7/8).</summary>
    public const int AlarmFeedbackTcpPort = 51505;

    /// <summary>
    /// Basisname des lokalen Named Pipe für Config/Admin-Dashboard &lt;-&gt; Agent IPC auf
    /// demselben Rechner. Der tatsächlich verwendete Name hängt zusätzlich von der
    /// Windows-Sitzungs-ID ab (siehe <see cref="Ipc.IpcPipeNaming"/>) - bei Fast User
    /// Switching läuft pro Sitzung ein eigener Agent, ein fest verdrahteter Name ohne
    /// Sitzungsbezug würde Config in Sitzung B nicht-deterministisch mit dem Agent in
    /// Sitzung A statt dem eigenen verbinden (Issue #9).
    /// </summary>
    public const string IpcPipeName = "HaelpMi.Agent.Ipc";

    /// <summary>
    /// Name des lokalen, sitzungsübergreifenden Named Pipe, über den die Primary-Agent-
    /// Instanz (siehe <see cref="Networking.AlarmChannel"/>) empfangene Alarme an
    /// Satellite-Instanzen in anderen angemeldeten Sitzungen weiterreicht (Issue #9,
    /// Fast User Switching ohne Logout/Reboot) - bewusst OHNE Sitzungs-ID im Namen,
    /// anders als <see cref="IpcPipeName"/>: muss von jeder Sitzung aus erreichbar sein.
    /// </summary>
    public const string AlarmRelayPipeName = "HaelpMi.Agent.AlarmRelay";

    /// <summary>
    /// Dieselbe Idee wie <see cref="AlarmRelayPipeName"/>, aber für den separaten
    /// Feedback-Kanal (Port <see cref="AlarmFeedbackTcpPort"/>): "bin unterwegs" und der
    /// Status-Relay wurden bei Einführung von <see cref="AlarmRelayPipeName"/> (Issue #9)
    /// zunächst übersehen - je nachdem, welche Sitzung des SENDERS diesen zweiten Port
    /// hält, verpuffte die Empfänger-Antwort sonst in einer Sitzung ohne die wartende
    /// <c>RepeatingAlarmSession</c> (Issue #9-Nachtrag 2: Empfänger pingt endlos weiter,
    /// obwohl längst geantwortet wurde).
    /// </summary>
    public const string AlarmFeedbackRelayPipeName = "HaelpMi.Agent.AlarmFeedbackRelay";

    /// <summary>Name of the local named-pipe used for Agent &lt;-&gt; Update-Dienst IPC on the same machine (Teil 2, Abschnitt 11).</summary>
    public const string UpdateServiceIpcPipeName = "HaelpMi.UpdateService.Ipc";

    /// <summary>TCP port for pulling a signed update package (payload + Manifest) from a peer with a newer <see cref="LiveIdentity.ProgramVersion"/> (Teil 2, Abschnitt 11).</summary>
    public const int UpdatePackageTcpPort = 51506;

    /// <summary>Folder under the machine-wide %ProgramData% where all local device state lives (Teil 2, FR-34 - siehe AppPaths.cs).</summary>
    public const string AppDataFolderName = "HaelpMi";

    /// <summary>How long a sender waits for a single target's ack before giving up on it (FR-14 count).</summary>
    public static readonly TimeSpan AlarmAckTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Wie lange der Empfangsthread in <c>AlarmFlowCoordinator</c> auf den UI-Thread wartet. Ein Alarmfenster
    /// bleibt danach eingereiht und erscheint später, ein Status-Relay wird verworfen (Issue #92): direkt nach Windows-Logon läuft
    /// <c>StartBackgroundServices()</c> noch synchron innerhalb von <c>OnStartup</c> - der
    /// Dispatcher pumpt zu diesem Zeitpunkt noch keine Nachrichten. Ein ungebremstes
    /// <c>Dispatcher.Invoke</c> würde den Empfangsthread bis zum Ende von <c>OnStartup</c>
    /// blockieren, oft länger als <see cref="AlarmAckTimeout"/> - Ack bzw. Status-Relay
    /// kämen beim Sender nie rechtzeitig an, obwohl das Popup selbst später trotzdem
    /// erscheint. Kleiner als <see cref="AlarmAckTimeout"/>, damit nach dem Timeout noch
    /// Zeit für den eigentlichen Ack-Schreibvorgang bleibt.
    /// </summary>
    public static readonly TimeSpan AlarmDispatcherReadyTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Wie lange die Primary-Instanz auf die Anzeige-Rückmeldung ihrer Satellites wartet, bevor sie
    /// „nicht angezeigt“ annimmt. Größer als <see cref="AlarmDispatcherReadyTimeout"/> (so lange wartet
    /// ein Satellite auf seinen UI-Thread), kleiner als <see cref="AlarmAckTimeout"/> (der Sender wartet nicht länger).
    /// </summary>
    public static readonly TimeSpan AlarmRelayDisplayReplyTimeout = TimeSpan.FromSeconds(3);

    /// <summary>Hotkey-triggered alarm repeat interval (Teil 2, Abschnitt 7: "wiederholtes Senden im 5-Sekunden-Takt").</summary>
    public static readonly TimeSpan AlarmRepeatInterval = TimeSpan.FromSeconds(5);

    /// <summary>Hard stop for a repeating alarm regardless of responses (Teil 2, Abschnitt 7).</summary>
    public static readonly TimeSpan AlarmMaxDuration = TimeSpan.FromMinutes(5);

    /// <summary>Receiver-side auto-close delay measured from the *last* received signal, not the first (Teil 2, Abschnitt 8).</summary>
    public static readonly TimeSpan AlarmAutoCloseAfterLastSignal = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Issue #136 Fixvorschlag 5: das abschließende "Sender pingt nicht mehr"-Relay
    /// (<see cref="Networking.Protocol.AlarmStatusRelayMessage.SenderStillSending"/>=false,
    /// ausgelöst durch Abbrechen, Schwellwert-Erreichen oder Zeitablauf) ist das Signal,
    /// das einem Empfänger das "Schließen" garantiert freigibt - geht genau dieses eine
    /// Paket verloren (Best-Effort-Versand, siehe <c>AlarmFeedbackChannel.SendEnvelopeAsync</c>),
    /// bleibt der Button ohne eigenen weiteren Grund gesperrt. Es wird deshalb statt
    /// einmal <see cref="AlarmFinalRelayBurstCount"/>-mal verschickt, im Abstand
    /// <see cref="AlarmFinalRelayBurstSpacing"/>, fire-and-forget nach dem ersten (sofort
    /// gesendeten) Exemplar - verzögert weder <c>Finished</c> noch die
    /// Sender-Statusanzeige (Nutzerwunsch 09.08.2026: bei Abbrechen sofort verschwinden).
    /// </summary>
    public const int AlarmFinalRelayBurstCount = 5;

    /// <summary>Abstand zwischen den zusätzlichen Exemplaren aus <see cref="AlarmFinalRelayBurstCount"/>.</summary>
    public static readonly TimeSpan AlarmFinalRelayBurstSpacing = TimeSpan.FromMilliseconds(150);

    /// <summary>
    /// Sender-side status banner (SenderStatusWindow): how long it stays visible after
    /// the alarm ends via threshold or the 5-minute timeout, before closing itself
    /// (Nutzerwunsch 09.08.2026, Frist auf 3 Min. angehoben Issue #100 - genug Zeit, kurz
    /// die "Auf dem Weg"-Liste zu lesen, ohne dauerhaft manuell weggeklickt werden zu
    /// müssen). Gilt NICHT für ein manuelles Abbrechen - das schließt das Banner sofort,
    /// siehe SenderStatusWindow.
    /// </summary>
    public static readonly TimeSpan SenderStatusBannerAutoCloseAfterFinish = TimeSpan.FromMinutes(3);

    /// <summary>Sender-Popup "Kein Empfänger eingestellt!": blendet sich nach dieser Zeit selbst aus.</summary>
    public static readonly TimeSpan SenderStatusNoRecipientsAutoClose = TimeSpan.FromSeconds(6);

    /// <summary>Verzögerung des neutralen Wartungshinweises nach einem Alarm ohne erreichbare Empfänger.</summary>
    public static readonly TimeSpan NoRecipientsMaintenanceHintDelay = TimeSpan.FromSeconds(30);

    /// <summary>Exclusive edit-lock auto-release after this much inactivity (Teil 2, Abschnitt 5).</summary>
    public static readonly TimeSpan EditLockInactivityTimeout = TimeSpan.FromMinutes(10);

    /// <summary>Abstand zwischen Versuchen, einen belegten Alarmport erneut zu binden: wächst vom Start bis zur Obergrenze (nur im Fehlerfall, kein Heartbeat).</summary>
    public static readonly (TimeSpan Start, TimeSpan Obergrenze) PortBindBackoff = (TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));

    /// <summary>Random backoff range on an edit-lock request collision (Teil 2, Abschnitt 5).</summary>
    public static readonly (int MinMs, int MaxMs) EditLockCollisionBackoff = (200, 800);

    /// <summary>Random delay before pulling a newly-observed update, spread across a device's own quota window (Teil 2, Abschnitt 11: "zufälliger Jitter vor dem Pull") - avoids every device in a circle hammering the same source peer/the network at once.</summary>
    public static readonly (int MinSeconds, int MaxSeconds) UpdatePullJitter = (5, 300);

    /// <summary>Kill-switch (Teil 2, Abschnitt 11): this many consecutive failed update attempts trigger the lockout below instead of retrying forever.</summary>
    public const int UpdateMaxConsecutiveFailures = 3;

    /// <summary>Lockout duration after the kill-switch trips - a device simply stops attempting updates until this elapses (Teil 2, Abschnitt 11: "24h-Lockout").</summary>
    public static readonly TimeSpan UpdateLockoutDuration = TimeSpan.FromHours(24);

    /// <summary>
    /// Top-level Dateinamen im Installationsverzeichnis, die vom Installer stammen (nicht
    /// aus dem generischen P2P-Update-Paket) und deshalb einen 0-Downtime-Swap
    /// (<c>UpdateServiceWorker.ConfirmSwapAsync</c>) unverändert überleben müssen - sie
    /// würden sonst beim "alte Version deinstallieren"-Schritt mitgelöscht, weil das neu
    /// gepullte Paket sie nie enthält (kundenspezifisch, nie über P2P verteilt). Bugfix
    /// 09.08.2026: <c>deployment.json</c> fehlte nach einem Swap komplett, die App
    /// startete danach gar nicht mehr (<see cref="AppPaths.DeploymentInfoFilePath"/> wirft
    /// beim Fehlen). <c>HaelpMi-User-Setup.exe</c> (Admin-Installation, siehe
    /// HaelpMiCommon.iss.inc) hätte denselben Fehler gehabt, nur unauffälliger
    /// ("Exportieren" schlägt erst beim nächsten Klick fehl statt beim Start).
    /// </summary>
    public static readonly string[] InstallerOwnedFileNames = { "deployment.json", "HaelpMi-User-Setup.exe" };

    /// <summary>
    /// Fest verdrahtete ScopeId für <see cref="EditScopeKind.UpdateRollout"/> - es gibt
    /// kundengruppenweit immer genau einen Update-Rollout-Datensatz (siehe
    /// <see cref="UpdateRolloutState"/>), anders als Gruppen/Alarm-Profile mit echten,
    /// eigenen Ids je Datensatz.
    /// </summary>
    public static readonly Guid UpdateRolloutScopeId = new("d3f1a000-a11d-4000-9000-000000000002");
}
