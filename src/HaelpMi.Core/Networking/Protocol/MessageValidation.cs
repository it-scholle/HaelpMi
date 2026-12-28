namespace HaelpMi.Core.Networking.Protocol;

/// <summary>
/// Sanity checks for untrusted incoming data (CLAUDE.md security rules: broadcast
/// replies and alarm requests are never assumed well-formed just because they
/// deserialized). None of this is an authentication/authorization mechanism - there is
/// still no central permission check on *who* may send what (that principle survives
/// Version 2's admin-role update unchanged, see CLAUDE.md "Weiterhin gültig") - it only
/// rejects obviously bogus or abusive payloads (empty device ids, absurdly long
/// strings, invalid ports, invalid enum values).
/// </summary>
internal static class MessageValidation
{
    private const int MaxTextFieldLength = 200;
    private const int MaxAlarmTextLength = 500;
    private const int MaxVersionStringLength = 40;

    // Nutzerwunsch 05.08.2026 (Gossip-Anhang): eine sehr großzügige, aber endliche Grenze -
    // der eigentliche Schutz gegen ein überdimensioniertes Datagramm ist schon
    // DiscoveryService.MaxDatagramBytes (das Paket würde vorher verworfen); das hier ist nur
    // die zusätzliche Plausibilitätsprüfung auf bereits erfolgreich geparste Daten.
    private const int MaxKnownDevicesCount = 1000;

    // Issue #59/#60-Nachtrag: eine echte Lizenz-Textkodierung liegt praktisch immer deutlich
    // darunter (Base64Url eines festen Signatur-/Feldsatzes) - großzügige, aber endliche
    // Grenze, analog zu MaxKnownDevicesCount oben.
    private const int MaxLicenseKeyTextLength = 2000;
    private const int MaxSignierteAbmeldungLength = 6000;

    public static bool IsPlausible(this BootCallMessage message) =>
        message.CustomerGroupId != Guid.Empty &&
        message.DeviceId != Guid.Empty &&
        message.ComputerName.Length <= MaxTextFieldLength &&
        message.User.Length <= MaxTextFieldLength &&
        message.RoomName.Length <= MaxTextFieldLength &&
        message.RoomNumber.Length <= MaxTextFieldLength &&
        message.TcpPort is > 0 and <= 65535 &&
        message.ProgramVersion.Length <= MaxVersionStringLength &&
        Enum.IsDefined(message.Role) &&
        Enum.IsDefined(message.Kind) &&
        (message.KnownDevices is null || IsPlausible(message.KnownDevices)) &&
        (message.PermanentlyRemovedDevices is null || IsPlausible(message.PermanentlyRemovedDevices)) &&
        (message.LicenseKeyText is null || message.LicenseKeyText.Length <= MaxLicenseKeyTextLength) &&
        (message.PendingLicenseKeyText is null || message.PendingLicenseKeyText.Length <= MaxLicenseKeyTextLength) &&
        (message.SignierteAbmeldung is null || message.SignierteAbmeldung.Length <= MaxSignierteAbmeldungLength) &&
        (message.Update is null || message.Update is { ApprovalEpoch: >= 0, ApprovalNumber: >= 0, TrustListNumber: >= 0 });

    private static bool IsPlausible(IReadOnlyList<KnownDeviceSummary> knownDevices) =>
        knownDevices.Count <= MaxKnownDevicesCount &&
        knownDevices.All(d =>
            d.DeviceId != Guid.Empty &&
            d.ComputerName.Length <= MaxTextFieldLength &&
            d.User.Length <= MaxTextFieldLength &&
            d.RoomName.Length <= MaxTextFieldLength &&
            d.RoomNumber.Length <= MaxTextFieldLength &&
            d.IpAddress.Length <= MaxTextFieldLength &&
            // Ein Removed=true-Eintrag ohne echten Port kommt von
            // DiscoveryService.AnnounceSelfRemovedAsync (eigene Deinstallations-Meldung,
            // der Prozess beendet sich gleich danach) - deshalb hier von der sonst für
            // jedes Gerät geltenden Port-Prüfung ausgenommen. Ein "Endgültig gelöscht"-
            // Tombstone läuft seit Bugfix 10.09.2026 nicht mehr über dieses Feld, siehe
            // PermanentlyRemovedDeviceSummary.
            (d.Removed || d.TcpPort is > 0 and <= 65535) &&
            Enum.IsDefined(d.Role));

    private static bool IsPlausible(IReadOnlyList<PermanentlyRemovedDeviceSummary> tombstones) =>
        tombstones.Count <= MaxKnownDevicesCount && tombstones.All(t => t.DeviceId != Guid.Empty);

    public static bool IsPlausible(this AlarmRequestMessage message) =>
        message.CustomerGroupId != Guid.Empty &&
        message.SenderDeviceId != Guid.Empty &&
        message.SenderComputerName.Length <= MaxTextFieldLength &&
        message.SenderUser.Length <= MaxTextFieldLength &&
        message.SenderRoomName.Length <= MaxTextFieldLength &&
        message.SenderRoomNumber.Length <= MaxTextFieldLength &&
        message.Text.Length <= MaxAlarmTextLength;
}
