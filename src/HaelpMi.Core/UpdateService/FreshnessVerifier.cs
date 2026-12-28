using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateService;

/// <summary>Eine Zufallszahl des Dienstes. Gilt einmal und nur kurz.</summary>
public sealed class FreshnessChallenge
{
    internal FreshnessChallenge(byte[] value, long issuedAt)
    {
        Value = value;
        IssuedAt = issuedAt;
    }

    public byte[] Value { get; }

    internal long IssuedAt { get; }

    internal bool Used { get; set; }
}

/// <summary>
/// Prüft, dass ein in der Freigabe genannter Admin-PC die Freigabe <b>jetzt</b> noch für gültig hält. So reicht eine alte
/// aufgezeichnete Freigabe nicht, wenn der Admin inzwischen gestoppt oder neu freigegeben hat.
/// Die Antwort ist ein Umschlag der Art <see cref="UmschlagArt.Aktualitaetsantwort"/>, signiert mit dem Geräteschlüssel des Admin-PCs.
/// </summary>
public sealed class FreshnessVerifier(TimeProvider clock, TimeSpan validity)
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
    };

    public FreshnessChallenge Issue() => new(RandomNumberGenerator.GetBytes(32), clock.GetTimestamp());

    /// <summary>Verbraucht die Challenge, auch bei einer Ablehnung: Ein zweiter Versuch braucht eine neue.</summary>
    public Ablehnungsgrund? Verify(
        FreshnessChallenge challenge, ReadOnlyMemory<byte> response, VerifiedApproval approval, Guid requester, Vertrauensliste list)
    {
        if (challenge.Used || clock.GetElapsedTime(challenge.IssuedAt) > validity)
        {
            challenge.Used = true;
            return Ablehnungsgrund.AktualitaetFehlt;
        }

        challenge.Used = true;

        var verified = UmschlagPruefer.Pruefe(response, UmschlagArt.Aktualitaetsantwort, list, verzeichnis: null);
        if (!verified.Gueltig)
        {
            return verified.Grund.Value;
        }

        if (!approval.Approval.Distributors.Contains(verified.Wert.Unterzeichner.Fingerabdruck))
        {
            return Ablehnungsgrund.KeinVerteiler;
        }

        Data? data;
        try
        {
            data = JsonSerializer.Deserialize<Data>(verified.Wert.Inhalt.Span, ReadOptions);
        }
        catch (JsonException)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (data?.Challenge is not { } value
            || !CryptographicOperations.FixedTimeEquals(value, challenge.Value)
            || data.Requester != requester
            || data.ApprovalSha256 != Convert.ToHexStringLower(approval.ContentSha256)
            || data.Epoch != approval.Approval.Epoch
            || data.Number != approval.Approval.Number)
        {
            return Ablehnungsgrund.AktualitaetFehlt;
        }

        return null;
    }

    private sealed class Data
    {
        [JsonRequired]
        public byte[] Challenge { get; init; } = [];

        [JsonRequired]
        public Guid Requester { get; init; }

        [JsonRequired]
        public string ApprovalSha256 { get; init; } = "";

        [JsonRequired]
        public long Epoch { get; init; }

        [JsonRequired]
        public long Number { get; init; }
    }
}
