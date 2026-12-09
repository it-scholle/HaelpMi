using HaelpMi.Core.Models;

namespace HaelpMi.Core.Networking;

/// <summary>
/// Resolves an <see cref="AlarmProfile"/>'s asymmetric, possibly group- or room-based
/// recipient assignments (Teil 2, Abschnitt 4) down to a concrete device list for one
/// specific sender at trigger time. A <see cref="DeviceGroup"/> reference is resolved via
/// its direct <see cref="DeviceGroup.DeviceIds"/> membership - no indirection anymore (war
/// früher über Kreis-Mitgliedschaft, siehe EditScope.cs für den Hintergrund). Einzige
/// Ausnahme: die eingebaute "Alle"-Gruppe (<see cref="AppConstants.AllDevicesGroupId"/>,
/// <see cref="DeviceGroup.IsBuiltInAllDevicesGroup"/>) ignoriert DeviceIds und wird stattdessen
/// live aus der jeweils übergebenen Geräteliste aufgelöst. Ein Room-Ref
/// (<see cref="EntityRef.RoomId"/>) wird bei jedem Alarm neu anhand der aktuellen
/// Raumnummer jedes Geräts aufgelöst - wie bei Gruppen zieht ein Geräteumzug in einen
/// anderen Raum automatisch nach, ohne dass die Zuordnung angefasst werden muss.
/// </summary>
public static class RecipientResolver
{
    /// <summary>
    /// Geräte, die ein Alarm erreicht: weder gesperrt (manuell deaktiviert, über dem Lizenzkontingent, ohne Lizenz) noch
    /// als deinstalliert markiert noch von einem Admin gesperrt. Versand und Auswahl im Dashboard nutzen dieselbe Regel; Zuordnungen in gespeicherten
    /// Profilen und Gruppen bleiben davon unberührt und gelten nach dem Aktivieren wieder.
    /// </summary>
    /// <param name="disabledDeviceIds">Siehe LicenseLimitGuard.GetDisabledDeviceIds.</param>
    public static List<DeviceEntry> OnlyActive(IEnumerable<DeviceEntry> devices, IReadOnlySet<Guid> disabledDeviceIds) =>
        devices.Where(d => !d.Removed && !d.Blocked && !disabledDeviceIds.Contains(d.DeviceId)).ToList();

    /// <param name="excludeSender">
    /// Beim tatsächlichen Alarmversand (<c>true</c>) darf der Sender nie zu seinen eigenen
    /// Empfängern zählen, auch wenn sein Gerät explizit oder über eine Gruppe/einen Raum im
    /// aufgelösten Empfängerkreis steckt (Fixes #5, war bisher nur für "Alle" ein
    /// zufälliger Nebeneffekt einer nie das eigene Gerät enthaltenden Geräteliste). Bei
    /// reiner Anzeige (z. B. "Meine Alarme" in <c>ConfigWindow</c>) bleibt der Standard
    /// <c>false</c>, dort soll das eigene Gerät als Empfänger sichtbar bleiben.
    /// </param>
    public static IReadOnlyList<DeviceEntry> ResolveRecipientsForSender(
        AlarmProfile profile,
        Guid senderDeviceId,
        string senderRoomNumber,
        IReadOnlyList<DeviceEntry> allDevices,
        IReadOnlyList<DeviceGroup> groups,
        bool excludeSender = false)
    {
        var recipientDeviceIds = new HashSet<Guid>();

        foreach (var row in profile.RecipientAssignments)
        {
            if (!SenderMatches(row.Sender, senderDeviceId, senderRoomNumber, groups))
            {
                continue;
            }

            foreach (var recipientRef in row.Recipients)
            {
                foreach (var deviceId in ResolveEntityToDeviceIds(recipientRef, allDevices, groups))
                {
                    recipientDeviceIds.Add(deviceId);
                }
            }
        }

        if (excludeSender)
        {
            recipientDeviceIds.Remove(senderDeviceId);
        }

        return allDevices.Where(d => recipientDeviceIds.Contains(d.DeviceId)).ToList();
    }

    /// <summary>
    /// Ob das Gerät in mindestens einer Zeile des Profils als Sender eingetragen ist (direkt, über eine
    /// Gruppe oder seinen Raum). Eine Sender-Zeile ohne Empfänger zählt mit.
    /// </summary>
    public static bool IsSender(AlarmProfile profile, Guid deviceId, string roomNumber, IReadOnlyList<DeviceGroup> groups) =>
        profile.RecipientAssignments.Any(row => SenderMatches(row.Sender, deviceId, roomNumber, groups));

    /// <summary>
    /// Distinct-Geräte-Anzahl für eine Empfänger-Liste (Admin-Dashboard-Anzeige, z. B. der
    /// Zähler-Badge im Sender-Auswahl - Nutzerwunsch 04.08.2026: "Gruppen werden nicht als
    /// 1 gezählt sondern als die Anzahl der hinterliegenden Empfänger, nicht doppelt
    /// gezählt, falls diese als Raum oder individuell auch angeklickt sind"). Nutzt
    /// dieselbe Auflösung wie beim tatsächlichen Alarmversand, daher deckungsgleich mit dem,
    /// was am Ende wirklich benachrichtigt wird: Geräte, die in <paramref name="allDevices"/> fehlen, zählen nicht.
    /// </summary>
    public static int CountDistinctRecipientDevices(IReadOnlyList<EntityRef> recipients, IReadOnlyList<DeviceEntry> allDevices, IReadOnlyList<DeviceGroup> groups)
    {
        var deviceIds = new HashSet<Guid>();
        foreach (var recipientRef in recipients)
        {
            foreach (var deviceId in ResolveEntityToDeviceIds(recipientRef, allDevices, groups))
            {
                deviceIds.Add(deviceId);
            }
        }
        return allDevices.Count(d => deviceIds.Contains(d.DeviceId));
    }

    private static bool SenderMatches(EntityRef senderRef, Guid myDeviceId, string myRoomNumber, IReadOnlyList<DeviceGroup> groups)
    {
        switch (senderRef.Kind)
        {
            case EntityKind.Device:
                return senderRef.Id == myDeviceId;
            case EntityKind.Room:
                return senderRef.Id == EntityRef.RoomId(myRoomNumber);
            default:
                if (senderRef.Id == AppConstants.AllDevicesGroupId)
                {
                    // "Alle" (Nutzerwunsch 09.08.2026): per Definition jedes Gerät im Kreis
                    // Mitglied, keine DeviceIds-Prüfung nötig - siehe DeviceGroup.IsBuiltInAllDevicesGroup.
                    return true;
                }

                var group = groups.FirstOrDefault(g => g.Id == senderRef.Id);
                return group is not null && group.DeviceIds.Contains(myDeviceId);
        }
    }

    private static IEnumerable<Guid> ResolveEntityToDeviceIds(EntityRef entityRef, IReadOnlyList<DeviceEntry> allDevices, IReadOnlyList<DeviceGroup> groups)
    {
        switch (entityRef.Kind)
        {
            case EntityKind.Device:
                yield return entityRef.Id;
                yield break;
            case EntityKind.Room:
                foreach (var device in allDevices.Where(d => EntityRef.RoomId(d.RoomNumber) == entityRef.Id))
                {
                    yield return device.DeviceId;
                }
                yield break;
            default:
                if (entityRef.Id == AppConstants.AllDevicesGroupId)
                {
                    // "Alle" (Nutzerwunsch 09.08.2026): Mitgliedschaft kommt nie aus
                    // gespeicherten DeviceIds, sondern live aus den gerade per Gossip bekannten
                    // Geräten (allDevices) - funktioniert dadurch auch, wenn gerade kein
                    // Admin-Gerät online ist, um eine Mitgliederliste zu synchronisieren.
                    foreach (var device in allDevices)
                    {
                        yield return device.DeviceId;
                    }
                    yield break;
                }

                var group = groups.FirstOrDefault(g => g.Id == entityRef.Id);
                if (group is null)
                {
                    yield break;
                }

                foreach (var deviceId in group.DeviceIds)
                {
                    yield return deviceId;
                }
                yield break;
        }
    }
}
