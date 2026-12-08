using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>Das Zulassen oder Sperren wurde nicht ausgeführt; der Text nennt den Grund und den Weg weiter und ist für Nutzer geeignet.</summary>
public sealed class GeraeteZulassungException(string message) : InvalidOperationException(message);

/// <summary>Was ein Admin mit einem Gerät tun will, und wer es tut. Die Oberfläche füllt es aus; geprüft wird es in <see cref="GeraeteZulassung"/>.</summary>
/// <param name="Fingerabdruck">Der Schlüssel, den das Gerät jetzt meldet und den der Admin am Gerät verglichen hat.</param>
/// <param name="NeuesGeraetBestaetigt">„Ich habe geprüft, dass dieser PC neu aufgesetzt wurde.“ Pflicht bei <see cref="DeviceApprovalAction.ApproveNewKey"/> und beim Wieder-Zulassen mit geändertem Schlüssel.</param>
public sealed record GeraeteZulassungAnfrage(
    DeviceApprovalAction Aktion,
    Guid GeraeteId,
    string Geraetename,
    Fingerabdruck Fingerabdruck,
    bool NeuesGeraetBestaetigt,
    Guid AdminGeraeteId,
    string AdminGeraetename,
    string AdminBenutzer);

/// <summary>
/// Zulassen, Sperren, Wieder-Zulassen und „Neues Gerät zulassen“. Jede Änderung am Geräteverzeichnis und an der Sperre läuft hier
/// durch und schreibt im selben Schritt einen Eintrag ins Protokoll; die Konfiguration wird erst danach signiert. So gibt es keine
/// Zulassung ohne Eintrag.
/// </summary>
public static class GeraeteZulassung
{
    /// <summary>Längster gespeicherter Name; längere werden gekürzt, damit die signierte Konfiguration nicht unbegrenzt wächst.</summary>
    public const int MaxNamenslaenge = 64;

    /// <summary>Prüft die Anfrage gegen <paramref name="konfiguration"/>, ändert sie und hängt den Protokolleintrag an.</summary>
    /// <exception cref="GeraeteZulassungException">Die Anfrage ist nicht zulässig; die Konfiguration bleibt unverändert.</exception>
    public static SharedConfig Anwenden(SharedConfig konfiguration, GeraeteZulassungAnfrage anfrage, DateTimeOffset zeitpunkt)
    {
        Pruefe(konfiguration, anfrage);

        var fingerabdruck = anfrage.Fingerabdruck.ToString();
        var bisher = konfiguration.DeviceDirectory.GetValueOrDefault(anfrage.GeraeteId);
        var status = konfiguration.DeviceStatus.GetValueOrDefault(anfrage.GeraeteId);
        string? vorherigerFingerabdruck = null;

        switch (anfrage.Aktion)
        {
            case DeviceApprovalAction.Approve:
                GeraeteDaten.Bestaetige(konfiguration, anfrage.GeraeteId, anfrage.Fingerabdruck);
                break;
            case DeviceApprovalAction.ApproveNewKey:
                vorherigerFingerabdruck = bisher;
                GeraeteDaten.Bestaetige(konfiguration, anfrage.GeraeteId, anfrage.Fingerabdruck);
                break;
            case DeviceApprovalAction.Block:
                vorherigerFingerabdruck = bisher is not null && bisher != fingerabdruck ? bisher : null;
                konfiguration.DeviceDirectory.Remove(anfrage.GeraeteId);
                var sperre = StatusFuer(konfiguration, anfrage.GeraeteId);
                sperre.Blocked = true;
                sperre.BlockedSetAtUtc = zeitpunkt;
                sperre.BlockedFingerprint = fingerabdruck;
                break;
            case DeviceApprovalAction.Unblock:
                vorherigerFingerabdruck = status!.BlockedFingerprint != fingerabdruck ? status.BlockedFingerprint : null;
                status.Blocked = false;
                status.BlockedSetAtUtc = zeitpunkt;
                status.BlockedFingerprint = null;
                GeraeteDaten.Bestaetige(konfiguration, anfrage.GeraeteId, anfrage.Fingerabdruck);
                break;
        }

        GeraeteProtokoll.Haenge(konfiguration.DeviceApprovalLog, new DeviceApprovalEntry
        {
            AtUtc = zeitpunkt.ToUniversalTime(),
            Action = anfrage.Aktion,
            DeviceId = anfrage.GeraeteId,
            DeviceName = Bereinige(anfrage.Geraetename),
            Fingerprint = fingerabdruck,
            PreviousFingerprint = vorherigerFingerabdruck,
            NewDeviceConfirmed = anfrage.NeuesGeraetBestaetigt,
            ActorDeviceId = anfrage.AdminGeraeteId,
            ActorDeviceName = Bereinige(anfrage.AdminGeraetename),
            ActorUser = Bereinige(anfrage.AdminBenutzer),
        });
        return konfiguration;
    }

    private static void Pruefe(SharedConfig konfiguration, GeraeteZulassungAnfrage anfrage)
    {
        if (anfrage.GeraeteId == Guid.Empty || anfrage.AdminGeraeteId == Guid.Empty || anfrage.Fingerabdruck == default)
        {
            throw new GeraeteZulassungException("Das Gerät oder sein Schlüssel ist nicht bekannt. Bitte das Gerät neu auswählen und noch einmal versuchen.");
        }

        if (anfrage.GeraeteId == anfrage.AdminGeraeteId)
        {
            throw new GeraeteZulassungException("Ein PC kann sich nicht selbst zulassen oder sperren. Bitte an einem anderen PC mit Admin-Rechten durchführen.");
        }

        var bisher = konfiguration.DeviceDirectory.GetValueOrDefault(anfrage.GeraeteId);
        var status = konfiguration.DeviceStatus.GetValueOrDefault(anfrage.GeraeteId);
        var gesperrt = status is { Blocked: true };
        var fingerabdruck = anfrage.Fingerabdruck.ToString();

        switch (anfrage.Aktion)
        {
            case DeviceApprovalAction.Approve:
                Verlange(!gesperrt, "Dieser PC ist gesperrt. Bitte „Wieder zulassen“ verwenden.");
                Verlange(bisher is null, bisher == fingerabdruck
                    ? "Dieser PC ist bereits zugelassen."
                    : "Dieser PC ist mit einem anderen Schlüssel zugelassen. Bitte „Neues Gerät zulassen“ verwenden, nachdem Sie geprüft haben, dass er neu aufgesetzt wurde.");
                break;
            case DeviceApprovalAction.ApproveNewKey:
                Verlange(!gesperrt, "Dieser PC ist gesperrt. Bitte „Wieder zulassen“ verwenden.");
                Verlange(bisher is not null, "Dieser PC ist noch nicht zugelassen. Bitte „Zulassen“ verwenden.");
                Verlange(bisher != fingerabdruck, "Der Schlüssel dieses PCs hat sich nicht geändert. Es ist nichts zuzulassen.");
                Verlange(anfrage.NeuesGeraetBestaetigt, "Bitte bestätigen Sie, dass Sie geprüft haben, dass dieser PC neu aufgesetzt wurde.");
                break;
            case DeviceApprovalAction.Block:
                Verlange(!gesperrt, "Dieser PC ist bereits gesperrt.");
                break;
            case DeviceApprovalAction.Unblock:
                Verlange(gesperrt, "Dieser PC ist nicht gesperrt.");
                Verlange(status!.BlockedFingerprint == fingerabdruck || anfrage.NeuesGeraetBestaetigt,
                    "Der Schlüssel dieses PCs hat sich seit dem Sperren geändert. Bitte bestätigen Sie, dass Sie geprüft haben, dass er neu aufgesetzt wurde.");
                break;
            default:
                throw new GeraeteZulassungException("Diese Aktion ist nicht bekannt.");
        }

        // Ohne Bestätigung soll auch keine im Protokoll stehen, die nicht verlangt war.
        if (anfrage.NeuesGeraetBestaetigt && anfrage.Aktion is DeviceApprovalAction.Approve or DeviceApprovalAction.Block)
        {
            throw new GeraeteZulassungException("Die Bestätigung „neu aufgesetzt“ gilt nur für ein Gerät mit geändertem Schlüssel.");
        }
    }

    private static void Verlange(bool bedingung, string meldung)
    {
        if (!bedingung)
        {
            throw new GeraeteZulassungException(meldung);
        }
    }

    private static DeviceStatus StatusFuer(SharedConfig konfiguration, Guid geraeteId)
    {
        if (!konfiguration.DeviceStatus.TryGetValue(geraeteId, out var status))
        {
            status = new DeviceStatus();
            konfiguration.DeviceStatus[geraeteId] = status;
        }

        return status;
    }

    /// <summary>Entfernt Steuer- und Formatzeichen (kein Einschleusen in Anzeige, auch keine Umkehr der Leserichtung) und kürzt.</summary>
    internal static string Bereinige(string? text)
    {
        var sauber = new string((text ?? string.Empty).Where(c => !char.IsControl(c)
            && char.GetUnicodeCategory(c) is not (System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator)).ToArray()).Trim();
        if (sauber.Length > MaxNamenslaenge)
        {
            var ende = char.IsHighSurrogate(sauber[MaxNamenslaenge - 1]) ? MaxNamenslaenge - 1 : MaxNamenslaenge;
            sauber = sauber[..ende].TrimEnd();
        }

        return sauber;
    }

    /// <summary>
    /// Stellt sicher, dass Verzeichnis und Sperren nur zusammen mit einem neuen Protokolleintrag geändert werden. Einzige Ausnahme:
    /// „Endgültig löschen“ (<see cref="GeraeteDaten.Loesche"/>), das die Zulassung mit gesetztem Löschzeitpunkt entfernt.
    /// </summary>
    /// <exception cref="GeraeteZulassungException">Verzeichnis oder Sperre wurden ohne Protokolleintrag geändert.</exception>
    internal static void PruefeProtokollpflicht(SharedConfig vorher, SharedConfig nachher)
    {
        var neuerEintrag = (nachher.DeviceApprovalLog.Entries.LastOrDefault()?.Sequence ?? 0) > (vorher.DeviceApprovalLog.Entries.LastOrDefault()?.Sequence ?? 0);
        if (neuerEintrag)
        {
            return;
        }

        var verzeichnisGeaendert = nachher.DeviceDirectory.Any(e => !vorher.DeviceDirectory.TryGetValue(e.Key, out var alt) || alt != e.Value)
            || vorher.DeviceDirectory.Keys.Any(id => !nachher.DeviceDirectory.ContainsKey(id)
                && nachher.DeviceStatus.GetValueOrDefault(id)?.DeletedAtUtc is null);
        var sperreGeaendert = nachher.DeviceStatus.Any(e => e.Value.Blocked != (vorher.DeviceStatus.GetValueOrDefault(e.Key)?.Blocked ?? false))
            || vorher.DeviceStatus.Any(e => e.Value.Blocked && !nachher.DeviceStatus.ContainsKey(e.Key));
        if (verzeichnisGeaendert || sperreGeaendert)
        {
            throw new GeraeteZulassungException(
                "Zulassen und Sperren sind nur über die dafür vorgesehene Funktion möglich, damit sie im Protokoll stehen. Die Änderung wurde nicht gespeichert.");
        }
    }
}
