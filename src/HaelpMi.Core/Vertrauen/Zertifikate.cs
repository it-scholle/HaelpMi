using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Gemeinsame Einzelprüfungen für Wurzel, Zwischenstelle und Geräteausweis.</summary>
internal static class Zertifikate
{
    /// <exception cref="CryptographicException">Nicht lesbar, oder nicht genau ein DER-Zertifikat ohne weitere Bytes.</exception>
    public static X509Certificate2 Lade(ReadOnlySpan<byte> der)
    {
        var zertifikat = X509CertificateLoader.LoadCertificate(der);
        if (!zertifikat.RawDataMemory.Span.SequenceEqual(der))
        {
            zertifikat.Dispose();
            throw new CryptographicException("Kein einzelnes DER-Zertifikat.");
        }

        return zertifikat;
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
