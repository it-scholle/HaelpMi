using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateService;

public enum ApprovalScope
{
    /// <summary>Nur der PC, dessen Geräte-ID in der Freigabe steht (Admin-PC zuerst).</summary>
    ThisDevice,

    AllDevices,
}

/// <param name="ManifestSha256">SHA-256 über die Manifest-Datei, 64 kleine Hex-Zeichen.</param>
/// <param name="PackageSha256">SHA-256 des Pakets, 64 kleine Hex-Zeichen (steht auch im Manifest).</param>
public sealed record ApprovedPackage(string Version, string ManifestSha256, string PackageSha256);

/// <summary>
/// Inhalt einer signierten Update-Freigabe (<see cref="UmschlagArt.Freigabe"/>). Erstellt wird sie im Dashboard (Arbeitspaket 7);
/// hier steht nur, was der Dienst daran prüft. Die Kundengruppe steht im Umschlag, nicht noch einmal im Inhalt.
/// </summary>
public sealed class UpdateApproval
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
    };

    private UpdateApproval(Data data, ApprovalScope scope, List<ApprovedPackage> packages, List<Fingerabdruck> distributors)
    {
        Scope = scope;
        DeviceId = data.DeviceId;
        Packages = packages;
        Epoch = data.Epoch;
        Number = data.Number;
        Stopped = data.Stopped;
        Distributors = distributors;
        IssuedBy = data.IssuedBy;
        IssuedAt = data.IssuedAt;
    }

    public ApprovalScope Scope { get; }

    /// <summary>Nur bei <see cref="ApprovalScope.ThisDevice"/>.</summary>
    public Guid? DeviceId { get; }

    public IReadOnlyList<ApprovedPackage> Packages { get; }

    public long Epoch { get; }

    public long Number { get; }

    public bool Stopped { get; }

    /// <summary>Geräteschlüssel der Admin-PCs, die Aktualität bestätigen dürfen.</summary>
    public IReadOnlyList<Fingerabdruck> Distributors { get; }

    /// <summary>
    /// Name des Admin-PCs, der diese Freigabe (bzw. diesen Stopp oder diese Neubestätigung) signiert hat; nur zur Anzeige. Fehlt bei
    /// Freigaben ohne die Angabe. Die Angabe ist Teil des signierten Inhalts, ein Dritter kann sie nicht ändern.
    /// </summary>
    public string? IssuedBy { get; }

    /// <summary>Zeitpunkt der Signatur laut Uhr des Admin-PCs (UTC); nur zur Anzeige, nie Grundlage einer Prüfung.</summary>
    public DateTimeOffset? IssuedAt { get; }

    /// <summary>Längster erlaubter <see cref="IssuedBy"/>.</summary>
    public const int MaxIssuerNameLength = 64;

    public FreigabeStand State => new(Epoch, Number, Stopped);

    public static Pruefergebnis<UpdateApproval> Parse(ReadOnlySpan<byte> content)
    {
        Data? data;
        try
        {
            data = JsonSerializer.Deserialize<Data>(content, ReadOptions);
        }
        catch (JsonException)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (data is null || data.Epoch < 1 || data.Number < 1 || data.Packages.Count is 0 or > 4 || data.Distributors.Count is 0 or > 32)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (data.IssuedBy is { } name && !IsDisplayName(name))
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (data.Required.Count > 0)
        {
            return Ablehnungsgrund.UnbekanntePflichtangabe;
        }

        ApprovalScope scope;
        switch (data.Scope)
        {
            case "device" when data.DeviceId is { } id && id != Guid.Empty:
                scope = ApprovalScope.ThisDevice;
                break;
            case "all" when data.DeviceId is null:
                scope = ApprovalScope.AllDevices;
                break;
            default:
                return Ablehnungsgrund.InhaltUngueltig;
        }

        var packages = new List<ApprovedPackage>();
        foreach (var package in data.Packages)
        {
            if (!IsVersion(package.Version) || !IsHash(package.ManifestSha256) || !IsHash(package.PackageSha256))
            {
                return Ablehnungsgrund.InhaltUngueltig;
            }

            packages.Add(package);
        }

        var distributors = new List<Fingerabdruck>();
        foreach (var text in data.Distributors)
        {
            if (!Fingerabdruck.TryParse(text, out var fingerprint))
            {
                return Ablehnungsgrund.InhaltUngueltig;
            }

            distributors.Add(fingerprint);
        }

        return new UpdateApproval(data, scope, packages, distributors);
    }

    /// <summary>Streng, weil die Version in einen Dateinamen und einen Prozessaufruf einfließt: nur <c>HAUPT.NEBEN.FIX</c> mit Ziffern.</summary>
    public static bool IsVersion(string? text)
    {
        var parts = text?.Split('.');
        return parts is { Length: 3 } && parts.All(p => p.Length is >= 1 and <= 5 && p.All(char.IsAsciiDigit));
    }

    public static string Sha256Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>Nicht leer, ohne Steuerzeichen und Zeilenumbrüche, damit die Anzeige und das Protokoll nicht verfälscht werden können.</summary>
    internal static bool IsDisplayName(string? text) =>
        text is { Length: >= 1 and <= MaxIssuerNameLength } && text.Trim() == text && !text.Any(IsInvisible);

    /// <summary>Steuer- und Formatzeichen (z. B. Umkehr der Schreibrichtung, Nullbreiten-Zeichen) sowie Zeilen- und Absatztrenner verfälschen die Anzeige.</summary>
    internal static bool IsInvisible(char c) =>
        char.IsControl(c) || System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.Format
            or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator;

    private static bool IsHash(string? text) => text is { Length: 64 } && text.All(char.IsAsciiHexDigitLower);

    private sealed class Data
    {
        [JsonRequired]
        public string Scope { get; init; } = "";

        public Guid? DeviceId { get; init; }

        [JsonRequired]
        public List<ApprovedPackage> Packages { get; init; } = [];

        [JsonRequired]
        public long Epoch { get; init; }

        [JsonRequired]
        public long Number { get; init; }

        [JsonRequired]
        public bool Stopped { get; init; }

        [JsonRequired]
        public List<string> Distributors { get; init; } = [];

        public string? IssuedBy { get; init; }

        public DateTimeOffset? IssuedAt { get; init; }

        /// <summary>Namen späterer Angaben, ohne die die Freigabe falsch verstanden würde; diese Version kennt keine.</summary>
        public List<string> Required { get; init; } = [];
    }
}

/// <summary>Freigabe mit gültiger Admin-Signatur. Entsteht nur in <see cref="ApprovalChecker"/>.</summary>
public sealed class VerifiedApproval
{
    internal VerifiedApproval(UpdateApproval approval, byte[] contentSha256)
    {
        Approval = approval;
        ContentSha256 = contentSha256;
    }

    public UpdateApproval Approval { get; }

    /// <summary>SHA-256 über den Inhalt (nicht über den Umschlag, dessen Signatur sich umformen lässt).</summary>
    public byte[] ContentSha256 { get; }
}

public static class ApprovalChecker
{
    /// <summary>
    /// Prüft Umschlag, Admin-Signatur, Sperren, Geltungsbereich und Reihenfolge. Eine <b>gestoppte</b> Freigabe besteht diese Prüfung
    /// ebenfalls (der Stopp muss ja übernommen werden); der Aufrufer merkt den Stand und lehnt die Installation dann ab.
    /// </summary>
    /// <param name="highest">Höchster je angenommener Stand aus <see cref="ServiceStateStore"/>.</param>
    public static Pruefergebnis<VerifiedApproval> Check(
        ReadOnlyMemory<byte> envelope, Vertrauensliste list, FreigabeStand? highest, Guid ownDeviceId)
    {
        var verified = UmschlagPruefer.Pruefe(envelope, UmschlagArt.Freigabe, list, verzeichnis: null);
        if (!verified.Gueltig)
        {
            return verified.Grund.Value;
        }

        var content = verified.Wert.Inhalt.Span;
        var parsed = UpdateApproval.Parse(content);
        if (!parsed.Gueltig)
        {
            return parsed.Grund.Value;
        }

        var approval = parsed.Wert;
        if (approval.Scope == ApprovalScope.ThisDevice && approval.DeviceId != ownDeviceId)
        {
            return Ablehnungsgrund.GeltungsbereichFremd;
        }

        if (approval.State.PruefeUebernahme(highest, list) is { } reason)
        {
            return reason;
        }

        return new VerifiedApproval(approval, SHA256.HashData(content));
    }

    /// <summary>Ob genau dieses Manifest und dieses Paket freigegeben sind: Version und beide Hashes müssen übereinstimmen.</summary>
    public static Ablehnungsgrund? CheckPackage(VerifiedApproval approval, HaelpMi.Core.Updates.UpdateManifest manifest, ReadOnlySpan<byte> manifestFile)
    {
        var manifestHash = UpdateApproval.Sha256Hex(manifestFile);
        var packageHash = Convert.ToHexStringLower(manifest.PaketSha256);
        return approval.Approval.Packages.Any(p => p.Version == manifest.Version && p.ManifestSha256 == manifestHash && p.PackageSha256 == packageHash)
            ? null
            : Ablehnungsgrund.PaketNichtFreigegeben;
    }
}
