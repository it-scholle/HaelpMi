namespace HaelpMi.Core.Ipc;

/// <summary>
/// Local same-machine actions Config asks the always-running Agent to perform,
/// because the Agent owns the actual network sockets (5.2). Ping just checks
/// reachability, e.g. before enabling buttons that need it.
/// </summary>
public enum IpcCommandType
{
    Ping,
    Rebroadcast,
    SearchAgain,
    SelfTest,

    /// <summary>
    /// Issue #20-Nacharbeit (Nutzerbericht 03.09.2026): Config schickt dies, sobald ein
    /// Lizenzschlüssel erfolgreich eingespielt wurde (<c>LicenseImportOutcome.Activated</c>),
    /// damit der Agent ein noch offenes Systemstart-Erinnerungs-Popup (siehe
    /// <c>LicenseReminderToastWindow</c>) selbst schließt, statt veraltet stehen zu bleiben.
    /// </summary>
    LicenseRenewed,

    /// <summary>
    /// Issue #113: Config schickt dies, nachdem ein Admin sich im Geräte-Tab selbst auf
    /// aktiv/deaktiviert gesetzt und dabei direkt <c>OwnSettings.LicenseOverride</c>
    /// geschrieben hat - der Agent lädt die Settings darauf neu (sonst erst beim nächsten
    /// Programmstart wirksam) und meldet die Entscheidung per
    /// <c>DiscoveryService.AnnounceSelfLicenseOverrideAsync</c> sofort ans Netz weiter.
    /// </summary>
    OwnLicenseOverrideChanged,

    /// <summary>
    /// Das Tastenkürzel-Feld im Dashboard wartet auf eine Eingabe. Gilt, solange die Verbindung offen ist (siehe
    /// <see cref="IpcClient.HoldAsync"/>): Der Agent meldet die Alarm-Kürzel ab, sonst löst eine schon vergebene
    /// Kombination den Alarm aus und erreicht das Feld nie.
    /// </summary>
    HotkeyCapture,

    /// <summary>
    /// Bereich „Updates“ im Dashboard (AP 7): <see cref="IpcRequest.Argument"/> trägt eine <c>UpdateAreaRequest</c> als JSON, die Antwort
    /// in <see cref="IpcResponse.Payload"/> eine <c>UpdateAreaReply</c>. Der Agent hält Schlüssel, Ablage und Netz; Config zeigt nur an.
    /// </summary>
    UpdateArea,
}

/// <param name="Argument">Nutzlast für Befehle, die eine brauchen (JSON); sonst <c>null</c>.</param>
public sealed record IpcRequest(IpcCommandType Command, string? Argument = null);

/// <param name="Payload">Nutzlast der Antwort (JSON); sonst <c>null</c>.</param>
public sealed record IpcResponse(bool Success, string? Error = null, string? Payload = null);
