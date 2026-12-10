namespace HaelpMi.Core.Models;

public enum DeviceApprovalAction
{
    /// <summary>Ein Admin lässt ein bisher nicht zugelassenes Gerät zu.</summary>
    Approve,

    /// <summary>Ein Admin sperrt ein Gerät.</summary>
    Block,

    /// <summary>Ein Admin lässt ein gesperrtes Gerät wieder zu.</summary>
    Unblock,

    /// <summary>Ein zugelassenes Gerät meldet einen anderen Schlüssel (z. B. neu aufgesetzt); der Admin lässt den neuen Schlüssel zu.</summary>
    ApproveNewKey,

    /// <summary>Ein Admin löscht ein Gerät endgültig; es kommt nicht wieder und kann nicht mehr zugelassen werden.</summary>
    Delete,
}

/// <summary>
/// Ein Eintrag im Protokoll von Zulassen und Sperren. Enthält nur, was zum Nachvollziehen nötig ist: den Rechnernamen des
/// Geräts, keine Raum- oder Personendaten des Geräts. <see cref="ActorUser"/> bleibt leer (Datenschutz, Abstimmung mit dem Personalrat ausstehend).
/// </summary>
public sealed class DeviceApprovalEntry
{
    /// <summary>Laufende Nummer im Protokoll, lückenlos aufsteigend (auch über das Kürzen alter Einträge hinweg).</summary>
    public long Sequence { get; set; }

    public DateTimeOffset AtUtc { get; set; }

    public DeviceApprovalAction Action { get; set; }

    public Guid DeviceId { get; set; }

    public string DeviceName { get; set; } = string.Empty;

    /// <summary>Voller Fingerabdruck (64 Hex-Zeichen) des Schlüssels, um den es bei dieser Aktion ging; bei <see cref="DeviceApprovalAction.Delete"/> der zuletzt bekannte, leer wenn keiner bekannt war.</summary>
    public string Fingerprint { get; set; } = string.Empty;

    /// <summary>Bisheriger Fingerabdruck bei <see cref="DeviceApprovalAction.ApproveNewKey"/> und bei Wieder-Zulassen mit geändertem Schlüssel.</summary>
    public string? PreviousFingerprint { get; set; }

    /// <summary>Der Admin hat bestätigt, dass das Gerät neu aufgesetzt wurde („Neues Gerät zulassen“); sonst <c>false</c>.</summary>
    public bool NewDeviceConfirmed { get; set; }

    public Guid ActorDeviceId { get; set; }

    public string ActorDeviceName { get; set; } = string.Empty;

    public string ActorUser { get; set; } = string.Empty;

    /// <summary>Hash des Vorgängers (oder <see cref="DeviceApprovalLog.AnchorHash"/> beim ersten Eintrag).</summary>
    public string PreviousHash { get; set; } = string.Empty;

    /// <summary>SHA-256 über alle Felder dieses Eintrags und <see cref="PreviousHash"/>, Hex klein.</summary>
    public string Hash { get; set; } = string.Empty;
}

/// <summary>
/// Protokoll von Zulassen und Sperren. Teil der signierten Konfiguration: Es entsteht in derselben Signatur wie die Aktion selbst
/// und wird mit ihr verteilt. Nicht in der Form für 0.46.1 enthalten.
/// </summary>
public sealed class DeviceApprovalLog
{
    /// <summary>Hash des zuletzt gekürzten Eintrags; Ausgangspunkt der Kette, wenn alte Einträge weggefallen sind.</summary>
    public string AnchorHash { get; set; } = string.Empty;

    public List<DeviceApprovalEntry> Entries { get; set; } = new();
}
