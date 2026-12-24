using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>Inhalt einer signierten Update-Meldung (<see cref="UmschlagArt.Updatemeldung"/>).</summary>
/// <param name="Sequence">Steigt mit jeder Meldung dieses Geräts; eine niedrigere oder gleiche gilt als Wiederholung.</param>
/// <param name="Code"><c>OK</c> oder der Fehlercode des Helfers (z. B. <c>SelbsttestFehlgeschlagen</c>).</param>
public sealed record UpdateReport(
    Guid DeviceId, string Version, bool Success, string Code, long Sequence, long ApprovalEpoch, long ApprovalNumber)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
    };

    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this, Options);

    public static UpdateReport? Parse(ReadOnlySpan<byte> content)
    {
        try
        {
            var data = JsonSerializer.Deserialize<Data>(content, Options);
            return data is { Sequence: > 0 } && data.DeviceId != Guid.Empty && UpdateApproval.IsVersion(data.Version)
                && data.Code is { Length: > 0 and <= 64 } && data.Code.All(char.IsAsciiLetterOrDigit)
                && data.Success == (data.Code == "OK")
                ? new UpdateReport(data.DeviceId, data.Version, data.Success, data.Code, data.Sequence, data.ApprovalEpoch, data.ApprovalNumber)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class Data
    {
        [JsonRequired]
        public Guid DeviceId { get; init; }

        [JsonRequired]
        public string Version { get; init; } = "";

        [JsonRequired]
        public bool Success { get; init; }

        [JsonRequired]
        public string Code { get; init; } = "";

        [JsonRequired]
        public long Sequence { get; init; }

        public long ApprovalEpoch { get; init; }

        public long ApprovalNumber { get; init; }
    }
}

/// <summary>
/// „Die Installation beginnt jetzt“ bzw. „doch nicht“, im selben Umschlag wie <see cref="UpdateReport"/>. Die Pflichtfelder beider
/// Inhalte schließen sich aus: Eine Beginn-Meldung wird nie als Ergebnis gelesen und zählt deshalb nie als Fehlschlag, auch nicht
/// auf älteren Admin-PCs.
/// </summary>
/// <param name="Sequence">Die Nummer, die das Ergebnis dieses Versuchs tragen wird; ein Ergebnis ab dieser Nummer löst den Beginn ab.</param>
/// <param name="Attempt">Zeitpunkt des Versuchs (Unix-Millisekunden, Uhr des Geräts); nur zum Unterscheiden von Versuchen gleicher Nummer.</param>
/// <param name="Aborted">Der Update-Dienst hat den Versuch nach der Beginn-Meldung doch abgelehnt.</param>
public sealed record UpdateStart(
    Guid DeviceId, string Version, long Sequence, long Attempt, bool Aborted, long ApprovalEpoch, long ApprovalNumber)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
    };

    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this, Options);

    public static UpdateStart? Parse(ReadOnlySpan<byte> content)
    {
        try
        {
            var data = JsonSerializer.Deserialize<Data>(content, Options);
            return data is { Sequence: > 0, Attempt: > 0 } && data.DeviceId != Guid.Empty && UpdateApproval.IsVersion(data.Version)
                ? new UpdateStart(data.DeviceId, data.Version, data.Sequence, data.Attempt, data.Aborted, data.ApprovalEpoch, data.ApprovalNumber)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class Data
    {
        [JsonRequired]
        public Guid DeviceId { get; init; }

        [JsonRequired]
        public string Version { get; init; } = "";

        [JsonRequired]
        public long Sequence { get; init; }

        [JsonRequired]
        public long Attempt { get; init; }

        [JsonRequired]
        public bool Aborted { get; init; }

        public long ApprovalEpoch { get; init; }

        public long ApprovalNumber { get; init; }
    }
}

/// <summary>Meldet den Ausgang eines Updates, signiert mit dem Geräteschlüssel dieses PCs.</summary>
public sealed class ReportSigner(UmschlagErsteller signer, Func<Ausweis?> deviceIdentity)
{
    /// <returns><c>null</c>, wenn kein Ausweis da ist oder der Schlüssel nicht nutzbar ist.</returns>
    public byte[]? Sign(UpdateReport report) => Sign(report.Serialize());

    /// <inheritdoc cref="Sign(UpdateReport)"/>
    public byte[]? Sign(UpdateStart start) => Sign(start.Serialize());

    private byte[]? Sign(byte[] content)
    {
        if (deviceIdentity() is not { } identity)
        {
            return null;
        }

        try
        {
            return signer.Erstelle(UmschlagArt.Updatemeldung, content, identity);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
