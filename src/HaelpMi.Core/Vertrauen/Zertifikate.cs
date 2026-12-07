using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Gemeinsame Einzelprüfungen für Wurzel, Zwischenstelle und Geräteausweis.</summary>
internal static class Zertifikate
{
    /// <exception cref="CryptographicException">Nicht lesbar, oder nicht genau ein DER-Zertifikat ohne weitere Bytes.</exception>
    public static X509Certificate2 Lade(ReadOnlyMemory<byte> der)
    {
        ZerlegeStreng(der);
        var zertifikat = X509CertificateLoader.LoadCertificate(der.Span);
        if (!zertifikat.RawDataMemory.Span.SequenceEqual(der.Span))
        {
            zertifikat.Dispose();
            throw new CryptographicException("Kein einzelnes DER-Zertifikat.");
        }

        return zertifikat;
    }

    /// <summary>
    /// Trennt signierten Teil und Signatur. Windows übersieht Abweichungen in der unsignierten Hülle (z. B. die Zahl
    /// ungenutzter Bits); hier gilt auf jeder Plattform nur eine Schreibweise.
    /// </summary>
    /// <exception cref="CryptographicException">Keine strenge DER-Kodierung oder anderes Verfahren als ECDSA mit SHA-256.</exception>
    public static (ReadOnlyMemory<byte> SignierterTeil, byte[] Signatur) ZerlegeStreng(ReadOnlyMemory<byte> der)
    {
        try
        {
            var datei = new AsnReader(der, AsnEncodingRules.DER);
            var huelle = datei.ReadSequence();
            datei.ThrowIfNotEmpty();

            var signierterTeil = huelle.ReadEncodedValue();
            var verfahren = huelle.ReadSequence();
            var oid = verfahren.ReadObjectIdentifier();
            verfahren.ThrowIfNotEmpty();
            var signatur = huelle.ReadBitString(out var ungenutzteBits);
            huelle.ThrowIfNotEmpty();

            var leser = new AsnReader(signatur, AsnEncodingRules.DER);
            var werte = leser.ReadSequence();
            leser.ThrowIfNotEmpty();
            var positiv = IstPositiv(werte.ReadIntegerBytes()) & IstPositiv(werte.ReadIntegerBytes());
            werte.ThrowIfNotEmpty();

            return positiv && ungenutzteBits == 0 && oid == AusweisFormat.EcdsaSha256Oid
                ? (signierterTeil, signatur)
                : throw new CryptographicException("Unzulässige Signaturangaben im Zertifikat.");
        }
        catch (AsnContentException ex)
        {
            throw new CryptographicException("Das Zertifikat ist nicht streng DER-kodiert.", ex);
        }
    }

    /// <exception cref="CryptographicException">Siehe <see cref="ZerlegeStreng"/>.</exception>
    public static bool IstSigniertVon(ReadOnlyMemory<byte> der, OeffentlicherSchluessel aussteller)
    {
        var (signierterTeil, signatur) = ZerlegeStreng(der);
        return aussteller.Prueft(signierterTeil.Span, signatur, DSASignatureFormat.Rfc3279DerSequence);
    }

    public static OeffentlicherSchluessel Schluessel(X509Certificate2 zertifikat) =>
        OeffentlicherSchluessel.Aus(zertifikat.PublicKey.ExportSubjectPublicKeyInfo());

    public static bool IstStelle(X509Certificate2 zertifikat, out int? pfadlaenge)
    {
        pfadlaenge = null;
        if (!HatZulaessigeErweiterungen(zertifikat, X509KeyUsageFlags.KeyCertSign, out var grenzen) || !grenzen.CertificateAuthority)
        {
            return false;
        }

        pfadlaenge = grenzen.HasPathLengthConstraint ? grenzen.PathLengthConstraint : null;
        return true;
    }

    public static bool IstGeraet(X509Certificate2 zertifikat) =>
        HatZulaessigeErweiterungen(zertifikat, X509KeyUsageFlags.DigitalSignature, out var grenzen) && !grenzen.CertificateAuthority;

    private static bool IstPositiv(ReadOnlyMemory<byte> ganzzahl) => ganzzahl.Span[0] < 0x80;

    private static bool HatZulaessigeErweiterungen(
        X509Certificate2 zertifikat, X509KeyUsageFlags verwendung, out X509BasicConstraintsExtension grenzen)
    {
        var alle = zertifikat.Extensions;
        var basis = alle.OfType<X509BasicConstraintsExtension>().ToList();
        var nutzung = alle.OfType<X509KeyUsageExtension>().ToList();
        grenzen = basis.FirstOrDefault()!;
        return zertifikat.SignatureAlgorithm.Value == AusweisFormat.EcdsaSha256Oid
            && basis is [{ Critical: true }]
            && nutzung is [{ Critical: true }] && nutzung[0].KeyUsages.HasFlag(verwendung)
            && alle.All(e => !e.Critical || e.Oid?.Value is AusweisFormat.BasicConstraintsOid or AusweisFormat.KeyUsageOid);
    }
}
