using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Feste Angaben der Zertifikate, gemeinsam für Ausstellen und Prüfen.</summary>
public static class AusweisFormat
{
    // ANNAHME: Für HälpMi ist keine eigene OID registriert.
    /// <summary>
    /// Erweiterung der Zwischenstelle mit der Rolle. Aus einer zufälligen GUID nach Microsofts Verfahren für eigene
    /// OIDs gebildet; die Teilzahlen bleiben klein genug für die Windows-Zertifikatsfunktionen.
    /// Nicht kritisch, weil X509Chain unbekannte kritische Erweiterungen ablehnt; ihr Fehlen lehnt die eigene Prüfung ab.
    /// </summary>
    public const string RollenOid = "1.2.840.113556.1.8000.2554.58226.47213.26867.16941.33108.6763407.14651302.1";

    internal const string BasicConstraintsOid = "2.5.29.19";
    internal const string KeyUsageOid = "2.5.29.15";
    internal const string EcdsaSha256Oid = "1.2.840.10045.4.3.2";

    private const string CommonNameOid = "2.5.4.3";
    private const string NamensAnfang = "CN=";

    /// <summary>Wert der Rollen-Erweiterung: DER-UTF8String „Admin“ oder „User“.</summary>
    public static byte[] RollenWert(Role rolle) => rolle switch
    {
        Role.Admin => [0x0C, 5, .. "Admin"u8],
        Role.User => [0x0C, 4, .. "User"u8],
        _ => throw new ArgumentOutOfRangeException(nameof(rolle), rolle, "Unbekannte Rolle."),
    };

    /// <summary>Name des Geräteausweises in der einzigen zugelassenen Kodierung: ein CN als PrintableString.</summary>
    internal static X500DistinguishedName GeraeteName(Guid geraeteId)
    {
        var name = new AsnWriter(AsnEncodingRules.DER);
        using (name.PushSequence())
        using (name.PushSetOf())
        using (name.PushSequence())
        {
            name.WriteObjectIdentifier(CommonNameOid);
            name.WriteCharacterString(UniversalTagNumber.PrintableString, geraeteId.ToString("D"));
        }

        return new X500DistinguishedName(name.Encode());
    }

    internal static Guid? LeseGeraeteId(X500DistinguishedName name) =>
        name.Name.StartsWith(NamensAnfang, StringComparison.Ordinal)
        && Guid.TryParseExact(name.Name[NamensAnfang.Length..], "D", out var id)
        && id != Guid.Empty
        && GeraeteName(id).RawData.AsSpan().SequenceEqual(name.RawData)
            ? id
            : null;
}
