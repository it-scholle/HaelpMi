using System.Text.Json;
using System.Text.Json.Serialization;

namespace HaelpMi.Core.UpdateArea;

/// <summary>Die eine Aufgabe, die der Bereich „Updates“ oben unter „Was jetzt zu tun ist“ zeigt.</summary>
public enum UpdateTask
{
    ReadFiles,
    UpdateThisPc,
    ApproveAll,
    Running,
    AutoHalted,
    Resign,
    Conflict,
    Syncing,
    NoAdmin,
}

/// <summary>Zustand eines PCs in der Liste; jeder hat Symbol und Text, nie nur Farbe.</summary>
public enum PcState
{
    Current,
    Pending,

    /// <summary>Das Update wird gerade auf dem PC eingespielt (eigener PC oder offene Beginn-Meldung).</summary>
    Running,
    Offline,

    /// <summary>Im Modell, aber ohne Datenquelle: Ein PC meldet nicht, dass gerade ein Alarm läuft (L3, nicht in 1.0).</summary>
    AlarmRunning,
    Failed,

    /// <summary>Der PC nennt die neue Version, der signierte Erfolgsbericht ist noch nicht da.</summary>
    AwaitingReport,
    Halted,
    NotConfirmed,

    /// <summary>Es gibt keine Freigabe für alle PCs.</summary>
    NoRelease,

    /// <summary>Der PC hat den Beginn gemeldet, aber innerhalb der Frist weder Erfolg noch Fehler.</summary>
    NoResponse,
}

public sealed record PcRow(
    Guid DeviceId, string Name, string Room, string? Version, PcState State, string? FailureCode, DateTimeOffset? ReportedAt, bool IsThisPc);

public sealed record ReleaseInfo(
    string Version, bool AllDevices, bool Stopped, string? IssuedBy, DateTimeOffset? IssuedAt, long Epoch, long Number, string ContentSha256);

public sealed record AutoHaltInfo(string Version, DateTimeOffset At, int FailedDevices);

/// <summary>Zwei gleich alte, verschiedene Freigaben zweier Admin-PCs (nur Anzeige).</summary>
public sealed record ConflictInfo(ReleaseInfo A, ReleaseInfo B, string Winner);

/// <param name="RuntimeSeconds">Laufzeit seit dem erfolgreichen Selbsttest; nur gültig bei <paramref name="RuntimeKnown"/>.</param>
public sealed record OwnRunInfo(string InstalledVersion, bool RuntimeKnown, long RuntimeSeconds, int ErrorCount, bool MinimumReached, bool ShouldWarn);

public sealed record ImportedUpdate(string Version, string MinimumStartVersion, long PackageSize, string ManifestSha256, string PackageSha256);

/// <summary>Alles, was die Fenster brauchen. Reine Daten; die Texte entstehen in <see cref="UpdateAreaDialogs"/> und <see cref="UpdateAreaView"/>.</summary>
public sealed record UpdateAreaSnapshot
{
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Dieser PC hat die Rolle Admin.</summary>
    public required bool IsAdminPc { get; init; }

    /// <summary>Dieses Windows-Konto kann freigeben (Admin-Schlüssel vorhanden); sonst ist der Bereich nur Anzeige.</summary>
    public required bool CanAdminister { get; init; }

    public required UpdateTask Task { get; init; }
    public required string OwnName { get; init; }
    public required string OwnRoom { get; init; }
    public required string InstalledVersion { get; init; }
    public required IReadOnlyList<ImportedUpdate> Imported { get; init; }
    public string? NewestImported { get; init; }

    /// <summary>Das jüngste Update, das auf diesem PC schon fehlgeschlagen ist (der Dienst versucht es nie wieder).</summary>
    public string? OwnFailedVersion { get; init; }
    public string? OwnFailureCode { get; init; }
    public ReleaseInfo? Release { get; init; }
    public AutoHaltInfo? AutoHalt { get; init; }
    public ConflictInfo? Conflict { get; init; }
    public OwnRunInfo? OwnRun { get; init; }
    public required IReadOnlyList<PcRow> Rows { get; init; }
    public required int TotalPcs { get; init; }
    public required int ConfirmedPcs { get; init; }
    public required int UpToDatePcs { get; init; }

    /// <summary>Wie viele PCs fehlschlagen dürfen, bevor die Verteilung von selbst anhält.</summary>
    public required int HaltThreshold { get; init; }
    public required int AdminPcCount { get; init; }

    /// <summary>Dieser PC hat den Stand der anderen Admin-PCs noch nicht abgeglichen.</summary>
    public required bool Syncing { get; init; }
    public long TrustListNumber { get; init; }
    public required bool ServiceReachable { get; init; }

    /// <summary>Update, für das dieser PC gerade die Installation vorbereitet oder durchführt (der Agent wird dabei beendet).</summary>
    public bool OwnUpdateRunning { get; init; }

    /// <summary>Das Update für diesen PC ist freigegeben und beginnt erst nach dem Alarm bzw. der Sperrzeit danach.</summary>
    public bool OwnUpdateWaiting { get; init; }
    public required IReadOnlyList<string> TechnicalLines { get; init; }
    public string? SupportContact { get; init; }
}

public enum UpdateAreaAction
{
    GetSnapshot,
    CheckFiles,
    ImportFiles,
    ApproveThisPc,

    ApproveAll,
    Stop,
    Resign,
    CheckTrustList,
    AcceptTrustList,
}

/// <param name="Manifest">Echtheitsdatei des Anbieters (Beispiel <c>HaelpMi-Update-1.0.1.manifest</c>).</param>
/// <param name="Package">Programmdatei des Updates (Beispiel <c>HaelpMi-Update-1.0.1.exe</c>).</param>
public sealed record UpdateAreaRequest(
    UpdateAreaAction Action, string? Manifest = null, string? Package = null, string? BridgeManifest = null, string? BridgePackage = null, string? TrustList = null);

public enum UpdateAreaCode
{
    Ok,
    NotAdmin,
    NoAdminKey,
    OwnPcNotUpdated,
    NothingToDo,
    ImportMismatch,
    ImportInvalid,
    ImportDifferent,
    ImportIo,
    NeedsBridge,
    TrustOld,
    TrustInvalid,
    TrustForeign,
    TrustServiceFailed,
    NoTrustList,
    NoImportedUpdate,
    Refused,
    Failed,
}

/// <param name="Version">Das betroffene Update (bei Prüfung und Einlesen).</param>
/// <param name="Detail">Grund für die „Technischen Details“.</param>
public sealed record UpdateAreaReply(
    UpdateAreaCode Code, UpdateAreaSnapshot? Snapshot = null, string? Version = null, string? Detail = null, string? BridgeVersion = null, long? TrustNumber = null, long? PreviousTrustNumber = null)
{
    public bool Ok => Code == UpdateAreaCode.Ok;
}

public static class UpdateAreaJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
}
