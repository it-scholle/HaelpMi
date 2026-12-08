using System.Security.Cryptography;

namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// SHA-256 über den öffentlichen Schlüssel (SPKI, unkomprimierter P-256-Punkt), als 64 kleine Hex-Zeichen.
/// Absichtlich nicht über das ganze Zertifikat: Zu jeder ECDSA-Signatur lässt sich ohne Schlüssel eine zweite
/// gültige berechnen. Ein gesperrtes Zertifikat bekäme so einen neuen Fingerabdruck und die Sperre liefe ins Leere.
/// </summary>
public readonly record struct Fingerabdruck
{
    private readonly string? _hex;

    private Fingerabdruck(string hex) => _hex = hex;

    internal static Fingerabdruck Aus(OeffentlicherSchluessel schluessel) =>
        new(Convert.ToHexStringLower(SHA256.HashData(schluessel.Spki.Span)));

    public static bool TryParse(string? text, out Fingerabdruck fingerabdruck)
    {
        var gueltig = text is { Length: 64 } && text.All(char.IsAsciiHexDigitLower);
        fingerabdruck = gueltig ? new Fingerabdruck(text!) : default;
        return gueltig;
    }

    public override string ToString() => _hex ?? "";
}
