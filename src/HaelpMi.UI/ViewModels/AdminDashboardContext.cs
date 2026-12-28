using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.UI.ViewModels;

/// <summary>
/// Everything AdminDashboardWindow needs from the outside world, injected by the hosting
/// app (HaelpMi.Config) so this UI project stays free of network/transport specifics -
/// same pattern as <see cref="ConfigWindowContext"/>.
/// </summary>
public sealed class AdminDashboardContext
{
    public required Func<SharedConfig> LoadConfig { get; init; }
    public required Func<List<DeviceEntry>> LoadDevices { get; init; }

    /// <summary>
    /// Nutzer-Frage 04.08.2026 ("wie kommt es, dass der Admin sich selbst nicht als Nutzer
    /// erkennt"): <see cref="LoadDevices"/> enthält nur über Boot-Call ENTDECKTE Peers - ein
    /// Gerät trägt sich nie selbst dort ein (kein Sinn in Selbst-Discovery per Netzwerk).
    /// Für FR-35 ("Admin-Rechner dient zugleich als Testgerät") muss der Admin sich aber
    /// selbst als Sender/Empfänger/Gruppenmitglied auswählen können, auch wenn noch kein
    /// einziges anderes Gerät im Netz gefunden wurde - dafür synthetisiert dieser Delegate
    /// aus der lokalen Identität einen passenden DeviceEntry.
    /// </summary>
    public required Func<DeviceEntry> LoadOwnDevice { get; init; }

    /// <summary>Mutates a working copy, saves, records history, and broadcasts the new version (Teil 2, Abschnitt 10). Params mirror ConfigSyncService.PublishAsync.</summary>
    public required Func<Func<SharedConfig, SharedConfig>, EditScopeKind, Guid, string, string?, string?, Task<SharedConfig>> Publish { get; init; }

    /// <summary>Reverts the most recent change recorded for the given Gruppe/Alarm-Profil.</summary>
    public required Func<EditScopeKind, Guid, Task<bool>> Undo { get; init; }

    /// <summary>
    /// Exklusiver Edit-Lock (CLAUDE.md, Abschnitt 5): wird aufgerufen, sobald der Admin
    /// eine Gruppe oder ein Alarm-Profil zum Bearbeiten auswählt - nicht mehr einmalig
    /// beim Öffnen des Dashboards (siehe EditScope.cs für den Hintergrund der Änderung).
    /// </summary>
    public required Func<EditScopeKind, Guid, Task<EditLockAcquireResult>> AcquireLock { get; init; }

    /// <summary>Gibt einen zuvor über <see cref="AcquireLock"/> erworbenen Lock wieder frei (Auswahl gewechselt oder Dashboard geschlossen).</summary>
    public required Action<EditScopeKind, Guid> ReleaseLock { get; init; }

    /// <summary>Schaltet die Alarm-Kürzel dieses Geräts ab, bis das Ergebnis freigegeben wird; null, wenn der Agent nicht erreichbar ist.</summary>
    public required Func<Task<IDisposable?>> SuspendAlarmHotkeys { get; init; }

    /// <summary>
    /// "User-Installer exportieren" (Nutzerwunsch): baut aus dem im Admin-Installer
    /// mitgelieferten Bausatz (siehe HaelpMiCommon.iss.inc) einen frischen, zur eigenen
    /// Kunden-Gruppen-ID passenden User-Installer und legt ihn im Downloads-Ordner ab -
    /// beliebig oft wiederholbar, kein erneuter Install-Creator-Lauf nötig.
    /// </summary>
    public required Func<Task<UserInstallerExportResult>> ExportUserInstaller { get; init; }

    /// <summary>
    /// Bereich „Updates“ (AP 7): schickt eine Anfrage an den Agent (IPC); <c>null</c>, wenn er nicht erreichbar ist. Schlüssel, Ablage
    /// und Netz bleiben im Agent.
    /// </summary>
    public required Func<HaelpMi.Core.UpdateArea.UpdateAreaRequest, Task<HaelpMi.Core.UpdateArea.UpdateAreaReply?>> SendUpdateArea { get; init; }

    /// <summary>Kontakt des Installationspartners für den Satz „Haben Sie keine eigene IT?“; <c>null</c>, wenn keiner hinterlegt ist.</summary>
    public required Func<string?> GetSupportContact { get; init; }

    /// <summary>
    /// Issue #20: live neu ausgewertet statt gecacht (billiger Dateizugriff + Ed25519-
    /// Prüfung, siehe #19/LicenseReader) - damit ein per <see cref="ImportLicenseKeyText"/>
    /// gerade erst eingespielter Lizenzstand sofort sichtbar wird, ohne das Dashboard neu
    /// zu starten.
    /// </summary>
    public required Func<LicenseCheckResult> GetLicenseStatus { get; init; }

    /// <summary>
    /// Issue #94 ("Geräte / Lizenz"-Infozeile): eine wegen eines Downgrades vorgemerkte,
    /// noch nicht aktive Lizenz - null, falls keine vorliegt. Wie <see cref="GetLicenseStatus"/>
    /// live neu ausgewertet, nicht gecacht.
    /// </summary>
    public required Func<License?> GetPendingLicense { get; init; }

    /// <summary>
    /// "Lizenz einspielen"-Button im #20-Banner (Issue #51) sowie in der Geräte/Lizenz-
    /// Infozeile (Issue #94), Text statt Datei-Auswahl seit Issue #54-Nacharbeit
    /// (01.09.2026) - siehe <see cref="LicenseImporter.ImportFromKeyText(string, Guid)"/>.
    /// Bietet der eingespielte Schlüssel gegenüber der aktuell aktiven Lizenz weniger
    /// Gerätelizenzen, wird er dort nur vorgemerkt statt sofort aktiv (siehe
    /// <see cref="LicenseImportOutcome.PendingDowngrade"/>). Der ursprüngliche Datei-Import
    /// (<see cref="LicenseImporter.Import(string, Guid)"/>) bleibt als eigenständige,
    /// getestete Fähigkeit bestehen, hängt nur an keinem UI-Button mehr.
    /// </summary>
    public required Func<string, LicenseImportDiagnosis> ImportLicenseKeyText { get; init; }

    /// <summary>
    /// Issue #20-Nacharbeit (Nutzerbericht 03.09.2026): nach erfolgreichem "Lizenz
    /// einspielen" muss der Agent (separater Prozess) ein noch offenes Systemstart-
    /// Erinnerungs-Popup selbst schließen können - Fire-and-Forget per IPC
    /// (IpcCommandType.LicenseRenewed), scheitert best-effort wie
    /// NotifyLocalAgentOfConfigChange, falls der Agent gerade nicht erreichbar ist.
    /// </summary>
    public required Action NotifyLicenseRenewed { get; init; }

    /// <summary>
    /// Issue #60: DeviceIds, die laut <see cref="LicenseLimitGuard"/> gerade das
    /// Lizenzkontingent überschreiten - Grundlage für das Dashboard-Banner "nicht
    /// lizenziertes Gerät".
    /// </summary>
    public required Func<IReadOnlySet<Guid>> GetDisabledDeviceIds { get; init; }

    /// <summary>Sperrgrund je gesperrtem Gerät - das Banner zeigt nur Sperren durch die Lizenz, keine manuellen Deaktivierungen.</summary>
    public required Func<IReadOnlyDictionary<Guid, LicenseBlockReason>> GetBlockReasons { get; init; }

    /// <summary>Issue #61 (Geräte-Tab "x/y lizenziert"): das "y" - null bei unbegrenzter Lizenz (XL).</summary>
    public required Func<int?> GetLicenseSeatLimit { get; init; }

    /// <summary>"Gelesen"-Klick im Lizenzlimit-Banner (Issue #60) - siehe DeviceEntry.LicenseLimitWarningAcknowledged.</summary>
    public required Action<Guid> AcknowledgeLicenseLimitWarning { get; init; }

    /// <summary>
    /// Toggle im Geräte-Tab (Issue #61): setzt <see cref="DeviceEntry.LicenseOverride"/>
    /// lokal (mit aktuellem Zeitstempel, siehe DeviceStore.SetLicenseOverride) und stößt
    /// danach denselben "Erneut suchen"-Announce an, den auch der manuelle Knopf in
    /// ConfigWindow auslöst (IpcCommandType.SearchAgain) - die neue Entscheidung erreicht
    /// Peers dadurch sofort per Gossip statt erst beim nächsten passiven Boot-Call-Kontakt.
    /// </summary>
    public required Action<Guid, LicenseOverride> SetDeviceLicenseOverride { get; init; }

    /// <summary>
    /// Toggle im Geräte-Tab für das EIGENE Admin-Gerät (Issue #113) - anders als
    /// <see cref="SetDeviceLicenseOverride"/> nicht über die (fremde Geräte enthaltende)
    /// Geräteliste, sondern direkt über die eigenen OwnSettings, danach sofortiges
    /// Ausstrahlen wie dort (IpcCommandType.OwnLicenseOverrideChanged statt SearchAgain, da
    /// nur eine Selbstmeldung nötig ist, kein voller Gossip-Announce). Nimmt nur
    /// <see cref="LicenseOverride.None"/>/<see cref="LicenseOverride.ForceDisabled"/> an -
    /// ForceEnabled bleibt bewusst ausgeschlossen, siehe DiscoveryService.AnnounceSelfLicenseOverrideAsync.
    /// </summary>
    public required Action<LicenseOverride> SetOwnLicenseOverride { get; init; }

    /// <summary>
    /// "Als deinstalliert markieren" im Geräte-Tab (Issue #61-Nachtrag 08.09.2026) -
    /// manuelle Rückfallebene für den Normalfall, dass die Deinstallation bereits
    /// automatisch gemeldet wurde (siehe DiscoveryService.AnnounceSelfRemovedAsync, vom
    /// Uninstaller ausgelöst) und niemand hier klicken muss. Setzt
    /// <see cref="DeviceEntry.Removed"/> lokal (DeviceStore.SetRemoved) und strahlt sofort
    /// aus wie <see cref="SetDeviceLicenseOverride"/>. Das Gerät bleibt sichtbar (nur
    /// gekennzeichnet), blockiert aber Alarmversand/-empfang und Config-Sync-Übernahme -
    /// eine spätere Neuinstallation hebt die Markierung automatisch wieder auf.
    /// </summary>
    public required Action<Guid, bool> SetDeviceRemoved { get; init; }

    /// <summary>
    /// "Endgültig löschen" im Geräte-Tab (Issue #61-Nachtrag 08.09.2026 - vor der
    /// "Deinstalliert"-Neufassung schlicht "Löschen") - entfernt das Gerät vollständig aus
    /// der Übersicht (DeviceStore.Remove) UND trägt es als dauerhaften Tombstone ein
    /// (RemovedDeviceStore), der sich per Gossip im ganzen Kreis durchsetzt. Bewusst
    /// unumkehrbar (anders als <see cref="SetDeviceRemoved"/>) - eine Neuinstallation hebt
    /// das NICHT automatisch wieder auf, das obliegt allein dem Admin.
    /// </summary>
    public required Action<Guid> DeleteDevice { get; init; }

    /// <summary>Notiz-Feld im Geräte-Tab (Issue #61) - rein lokal wie bisher, kein Gossip (siehe DeviceEntry.Note).</summary>
    public required Action<Guid, string> SetDeviceNote { get; init; }

    /// <summary>
    /// Zulassen und Sperren (#321): ob dieser PC Konfiguration signieren darf. Ohne diese Fähigkeit zeigt der Geräte-Tab nur die
    /// Spalte „Verifiziert“ als Anzeige und den Satz „Zulassen und Sperren geht nur an einem PC mit Admin-Rechten.“.
    /// </summary>
    public required Func<bool> KannZulassen { get; init; }

    /// <summary>Holt den Ausweis des Geräts und liefert dessen Prüfnummer; <c>null</c>, wenn das Gerät nicht antwortet oder der Ausweis nicht gilt.</summary>
    public required Func<DeviceEntry, Task<Fingerabdruck?>> HoleGeraeteschluessel { get; init; }

    /// <summary>
    /// Führt Zulassen, Sperren, Wieder-Zulassen oder „Neues Gerät zulassen“ aus (signiert und verteilt). Wirft
    /// <see cref="GeraeteZulassungException"/> oder <see cref="System.Security.Cryptography.CryptographicException"/>; die Fenster
    /// zeigen die Meldung mit Lösungsweg.
    /// </summary>
    public required Func<GeraeteZulassungAnfrage, Task> FuehreZulassungAus { get; init; }

    /// <summary>Gewählte Darstellung der Prüfnummer (Wörter, Emojis, Zeichen); gilt in allen Fenstern dieses PCs.</summary>
    public required Func<PruefAnsicht> LadeAnsicht { get; init; }

    public required Action<PruefAnsicht> SpeichereAnsicht { get; init; }

    /// <summary>Änderungsverlauf dieses PCs für die Liste aller Änderungen.</summary>
    public required Func<IReadOnlyList<ConfigHistoryEntry>> LadeVerlauf { get; init; }

    /// <summary>Wer die geltenden Einstellungen signiert hat, wenn dieser PC inzwischen gesperrt ist (Meldung nach Mockup Abschnitt 5); sonst <c>null</c>.</summary>
    public required Func<GesperrterUnterzeichner?> LadeGesperrtenUnterzeichner { get; init; }

    /// <summary>Kontakt des Installationspartners für Kunden ohne eigene IT; <c>null</c>, solange er nicht hinterlegt ist.</summary>
    public string? SupportKontakt { get; init; }

    /// <summary>"Erneut suchen" im Geräte-Tab (Issue #61) - identischer IPC-Weg wie ConfigWindowContext.RequestSearchAgain.</summary>
    public required Func<Task<bool>> RequestSearchAgain { get; init; }
}

/// <summary>Der PC, der die geltenden Einstellungen signiert hat und inzwischen gesperrt wurde.</summary>
public sealed record GesperrterUnterzeichner(string PcName, DateTimeOffset? Zeitpunkt);

public sealed record UserInstallerExportResult(bool Success, string? OutputFilePath, string? Error);
