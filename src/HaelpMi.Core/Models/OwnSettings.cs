namespace HaelpMi.Core.Models;

/// <summary>
/// Purely local, per-device, non-synced state: persistent identity, the cached-from-
/// <see cref="DeploymentInfo"/> role/customer id, and the cached-from-
/// <see cref="SharedConfig"/> room/circle assignment for *this* device.
///
/// Historical note (CLAUDE.md v2): in Phase 1 this held an editable "Allgemein" tab
/// (name/user/room/hotkey/alarm text, all typed in locally) plus the single alarm
/// message. That per-device self-configuration concept is gone - Pflichtenheft Teil 2,
/// Abschnitt 2: "User-Installer fragt nichts davon ab ... das übernimmt ausschließlich
/// der Admin über das Dashboard." What remains here is either auto-derived (computer
/// name, current Windows user) or a local cache of what the Admin's
/// <see cref="SharedConfig"/> says about this specific device - never something typed
/// into a "Allgemein"-style form on a User-role device again.
/// </summary>
public sealed class OwnSettings
{
    /// <summary>Generated once on first run, never regenerated on update/reinstall (Phase 1 FR-3, 6.).</summary>
    public required Guid DeviceId { get; set; }

    /// <summary>Windows computer name, read once via Environment.MachineName - not user-editable (Teil 2, Abschnitt 2).</summary>
    public string ComputerName { get; set; } = string.Empty;

    /// <summary>
    /// Local cache of this device's own <see cref="DeviceAssignment"/> from the last
    /// applied <see cref="SharedConfig"/> - kept here too so the Konfigurationsanzeige
    /// and the device's own announce/boot-call have something to show even before the
    /// very first Config-Sync has been received (falls back to values entered in the
    /// Admin Ersteinrichtung wizard for an Admin-role device's own first run).
    /// </summary>
    public string RoomName { get; set; } = string.Empty;

    public string RoomNumber { get; set; } = string.Empty;

    public string IncomingSoundId { get; set; } = IncomingSoundCatalog.DefaultId;

    /// <summary>
    /// Rolle des allerersten Installers. Veraltet, sobald ein Installer der anderen Rolle darüber läuft; maßgeblich ist
    /// <see cref="DeploymentInfo.Role"/>.
    /// </summary>
    public Role Role { get; set; } = Role.User;

    public Guid CustomerGroupId { get; set; }

    /// <summary>The highest <see cref="SharedConfig.ConfigVersion"/> this device has applied so far.</summary>
    public int AppliedConfigVersion { get; set; }

    /// <summary>
    /// Epoche der zuletzt übernommenen signierten Konfiguration, 0 solange nur unsignierte galt. Der Stand einer Konfiguration ist
    /// (Epoche, <see cref="AppliedConfigVersion"/>), lexikografisch verglichen.
    /// </summary>
    public long AppliedConfigEpoche { get; set; }

    /// <summary>False only until the Ersteinrichtung wizard has been completed once (Admin-role) or the first Config-Sync has been applied (User-role).</summary>
    public bool FirstRunCompleted { get; set; }

    /// <summary>
    /// Erstkontakt-Zeitpunkt dieses Geräts (Issue #59/#60) - Grundlage für
    /// <see cref="HaelpMi.Core.Licensing.LicenseLimitEvaluator"/>, da ohne zentrale Instanz nur eine
    /// stabile, von jedem Gerät gleich ermittelbare Reihenfolge entscheiden kann, welche
    /// Geräte innerhalb des Lizenzkontingents liegen. Wird vom Installer NICHT gesetzt
    /// (settings.json entsteht dort als reines Pascal-Script, siehe
    /// HaelpMiCommon.iss.inc) - stattdessen heilt <see cref="Storage.SettingsStore.Load"/>
    /// einen fehlenden Wert beim allerersten App-Start selbst (Default <c>default</c> =
    /// "noch nie gesetzt").
    /// </summary>
    public DateTimeOffset FirstSeenUtc { get; set; }

    /// <summary>
    /// Issue #61-Nachtrag (Propagierungs-Bugfix 08.09.2026): eine im Geräte-Tab getroffene
    /// Admin-Entscheidung ÜBER DIESES Gerät - im Gegensatz zu allen anderen Feldern dieser
    /// Klasse nie lokal eingegeben, sondern ausschließlich per Gossip von einem Dritten
    /// gelernt (siehe DiscoveryService.OwnLicenseOverrideObserved), weil ein Gerät seine
    /// eigene Override-Entscheidung naturgemäß nicht selbst kennt. <see cref="Licensing.LicenseLimitGuard"/>
    /// liest dies für die eigene Rangfolge-Position statt eines hartkodierten
    /// <see cref="LicenseOverride.None"/>.
    /// </summary>
    public LicenseOverride LicenseOverride { get; set; }

    /// <summary>Zeitstempel der letzten Übernahme - "neuester Zeitstempel gewinnt" bei widersprüchlichen Gossip-Meldungen, siehe DeviceEntry.LicenseOverrideSetAtUtc für dieselbe Regel.</summary>
    public DateTimeOffset? LicenseOverrideSetAtUtc { get; set; }

    /// <summary>
    /// Issue #61-Nachtrag ("Löschen" im Geräte-Tab): dieses Gerät wurde von einem Admin
    /// gelöscht, gelernt per Gossip (siehe DiscoveryService.OwnDeviceRemovedObserved) -
    /// wie <see cref="LicenseOverride"/> nie lokal gesetzt, nur von einem Dritten
    /// gemeldet. Anders als LicenseOverride einseitig: wechselt nur von false auf true,
    /// nie zurück - eine echte Neuinstallation (neue DeviceId) ist der einzige Weg zurück
    /// in den Kreis, siehe RemovedDeviceStore. Sobald true: kein Alarmversand/-empfang
    /// mehr (AlarmFlowCoordinator), keine Config-Sync-Übernahme mehr (ConfigSyncService),
    /// stattdessen ein Hinweis-Popup mit direktem Deinstallieren-Button.
    /// </summary>
    public bool Removed { get; set; }

    public DateTimeOffset? RemovedSetAtUtc { get; set; }

    /// <summary>
    /// Ein Admin hat dieses Gerät gesperrt; aus der signierten Konfiguration übernommen. Solange <c>true</c>, sendet und empfängt das Gerät
    /// keine Alarme. Anders als <see cref="Removed"/> hebt ein Wieder-Zulassen die Sperre auf, ohne dass neu installiert werden muss.
    /// </summary>
    public bool Blocked { get; set; }

    /// <summary>Gewählte Darstellung der Prüfnummer (Wörter, Emojis, Zeichen); gilt in allen Fenstern dieses PCs.</summary>
    public Vertrauen.PruefAnsicht PruefAnsicht { get; set; } = Vertrauen.PruefAnsicht.Woerter;

    /// <summary>
    /// Issue #61-Nachtrag (Nutzerwunsch 08.09.2026 "wird das Gerät neu installiert, wird
    /// der Delete-Tag einfach entfernt"): Zeitpunkt des letzten <c>--post-install</c>-Starts
    /// (HaelpMi.Agent/App.xaml.cs) - läuft bei JEDEM abgeschlossenen Installer-Lauf, auch
    /// Reparatur/Update über eine schon bestehende settings.json (anders als
    /// <see cref="FirstSeenUtc"/>, das genau dafür bewusst NICHT erneut gesetzt wird - siehe
    /// dortiger Kommentar). Wird als eigenes Feld im Boot-Call mitgeschickt (siehe
    /// LiveIdentity/BootCallMessage); jedes andere Gerät hebt eine für diese DeviceId
    /// gespeicherte <see cref="DeviceEntry.Removed"/>-Markierung automatisch auf, sobald
    /// dieser Zeitstempel neuer ist als <see cref="DeviceEntry.RemovedSetAtUtc"/> (siehe
    /// DeviceStore.Upsert) - eine neue Geräte-ID ist dafür NICHT nötig. Default
    /// <c>default</c> ("noch nie ein Installer-Lauf mit dieser Logik") - bewusst KEINE
    /// Selbstheilung auf "jetzt" beim ersten Laden wie bei FirstSeenUtc: das würde ein
    /// bestehendes, tatsächlich nicht neu installiertes Gerät fälschlich wie gerade erst
    /// installiert aussehen lassen, sobald es nur auf diese neue Programmversion aktualisiert.
    /// </summary>
    public DateTimeOffset LastInstalledAtUtc { get; set; }
}
