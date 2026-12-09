using HaelpMi.Core.Models;

namespace HaelpMi.Core.Networking.Protocol;

/// <summary>Distinguishes an unsolicited boot-call announce from the direct reply to one (Teil 2, Abschnitt 9).</summary>
public enum MessageKind
{
    Announce,
    Reply,
}

/// <summary>
/// Wire format for the UDP boot-call channel (Teil 2, Abschnitt 9 - supersedes Phase 1's
/// plain start-broadcast). "Jeder Boot-Call ist Call-and-Response: beide beteiligten
/// Geräte tauschen ihren vollständigen Info-Stack aus, unabhängig davon, wer Absender
/// des ursprünglichen Calls war" - both Announce and Reply carry the exact same fields
/// for that reason; only <see cref="Kind"/> distinguishes them, purely so a receiver
/// knows whether it still owes a Reply back.
///
/// <see cref="ProgramVersion"/>/<see cref="ConfigVersion"/> are what let "das Gerät mit
/// der jeweils neueren Version" side of a boot-call detect and signal an available
/// update - comparison happens locally on each side, there is no separate
/// "update available" message.
///
/// <see cref="KnownDevices"/> (Nutzerwunsch 05.08.2026): auf einer <see cref="Reply"/> immer
/// gesetzt - der Antwortende hängt seine eigene Geräteliste an, damit der neu startende
/// Announcer auch von Geräten erfährt, die gerade offline sind. Auf einem gewöhnlichen
/// (stillen, häufigen) Announce bewusst weggelassen, das bliebe sonst ein Broadcast, den
/// ALLE Geräte auf dem Segment empfangen - siehe DiscoveryService. Ausnahme (Issue
/// #61-Nachtrag 08.09.2026): ein bewusst ausgelöstes "Erneut suchen"
/// (<see cref="DiscoveryService.AnnounceAsync"/> mit <c>includeKnownDevices: true</c>) hängt
/// es auch an ein Announce - dort ist der einmalige Broadcast an alle genau der Zweck (eine
/// im Geräte-Tab getroffene Aktivieren/Deaktivieren-Entscheidung soll das betroffene Gerät
/// sofort erreichen, nicht erst bei dessen eigenem nächsten Boot-Call). Optional/nullable,
/// damit alte Announces (die dieses Feld nie setzen) unverändert kompatibel bleiben.
///
/// <see cref="FirstSeenUtc"/> (Issue #59/#60): eigener Erstkontakt-Zeitpunkt des Absenders,
/// Grundlage für <see cref="HaelpMi.Core.Licensing.LicenseLimitEvaluator"/> - siehe
/// <see cref="Models.DeviceEntry.FirstSeenUtc"/>. Ebenfalls optional/nullable, gleicher
/// Kompatibilitätsgrund wie <see cref="KnownDevices"/>.
///
/// <see cref="LicenseKeyText"/> (Issue #59/#60-Nachtrag "Lizenz sofort verteilen"): die
/// aktuell beim Absender geladene Lizenz, textkodiert (<see cref="HaelpMi.Core.Licensing.LicenseKeyText.Encode"/>) -
/// null, wenn der Absender selbst keine (mehr) hat. Selbstsignierend, daher ohne
/// zusätzliche Vertrauensinfrastruktur sicher gossip-fähig: jeder Empfänger prüft die
/// Signatur selbst nach, bevor er sie übernimmt (siehe DiscoveryService.HandleDatagramAsync).
///
/// <see cref="LastInstalledAtUtc"/> (Issue #61-Nachtrag 08.09.2026): eigener Zeitpunkt des
/// letzten Installer-Laufs (siehe <see cref="Models.OwnSettings.LastInstalledAtUtc"/>) -
/// hebt bei einem Empfänger eine für diese DeviceId gespeicherte
/// <see cref="Models.DeviceEntry.Removed"/>-Markierung automatisch auf, sobald neuer als
/// deren Zeitstempel (siehe DeviceStore.Upsert). <c>default</c>/nie gesetzt bei einem
/// Absender ohne dieses Feld (ältere Programmversion), verhält sich dann wie "nie
/// installiert" - hebt also nichts auf, kompatibel zum bisherigen Verhalten.
///
/// <see cref="PermanentlyRemovedDevices"/> (Bugfix "gelöschtes Gerät taucht per Gossip
/// wieder auf" 10.09.2026): "Endgültig löschen"-Tombstones aus
/// <see cref="Storage.RemovedDeviceStore"/> - siehe <see cref="Protocol.PermanentlyRemovedDeviceSummary"/>
/// für die Begründung, warum das ein eigenes Feld statt eines weiteren
/// <see cref="KnownDeviceSummary"/>-Eintrags ist. Optional/nullable, gleicher
/// Kompatibilitätsgrund wie <see cref="KnownDevices"/>.
///
/// <see cref="PendingLicenseKeyText"/> (Issue #94): dieselbe Idee, nur für eine beim
/// Absender wegen eines Downgrades vorgemerkte, noch nicht aktive Lizenz - null, wenn der
/// Absender selbst keine vorgemerkte Lizenz hat. Verteilt sich dieselbe Vormerkung
/// gruppenweit an alle Geräte, die dadurch synchron zum selben Ablaufdatum wechseln.
///
/// <see cref="SignierteAbmeldung"/> (AP 4, #321): Umschlag der Art Abmeldung (Base64), mit dem Geräteschlüssel signiert,
/// nur bei der Deinstallation. Geräte mit Kundenwurzel nehmen die Deinstallations-Meldung nur noch so an.
///
/// <see cref="ConfigEpoche"/> (AP 4, #321): Epoche der übernommenen signierten Konfiguration. Der Stand ist (Epoche, <see cref="ConfigVersion"/>);
/// fehlt das Feld (0.46.1) oder ist es 0, gilt die Konfiguration als unsigniert und verliert gegen jede signierte.
/// </summary>
public sealed record BootCallMessage(
    MessageKind Kind,
    Guid CustomerGroupId,
    Guid DeviceId,
    string ComputerName,
    string User,
    string RoomName,
    string RoomNumber,
    Role Role,
    bool IsRemoteSession,
    int TcpPort,
    string ProgramVersion,
    int ConfigVersion,
    DateTimeOffset SentAtUtc,
    IReadOnlyList<KnownDeviceSummary>? KnownDevices = null,
    DateTimeOffset? FirstSeenUtc = null,
    string? LicenseKeyText = null,
    DateTimeOffset LastInstalledAtUtc = default,
    IReadOnlyList<PermanentlyRemovedDeviceSummary>? PermanentlyRemovedDevices = null,
    string? PendingLicenseKeyText = null,
    string? SignierteAbmeldung = null,
    long ConfigEpoche = 0,
    UpdateAnnouncement? Update = null);

/// <summary>
/// Bekanntgabe im Boot-Call: Stand der Update-Freigabe und der Vertrauensliste, die der Absender kennt. Nur ein Hinweis, damit
/// ein PC ohne Abfragen im Leerlauf erfährt, dass es etwas Neues gibt; der Inhalt wird immer von einem Admin-PC geholt und
/// dort selbst geprüft. Optional, damit Boot-Calls älterer Versionen unverändert gelesen werden.
/// </summary>
public sealed record UpdateAnnouncement(long ApprovalEpoch, long ApprovalNumber, bool Stopped, long TrustListNumber);
