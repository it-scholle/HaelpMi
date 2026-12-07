using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Stellt mit einem Beitrittsschlüssel den Ausweis für den Schlüssel eines Geräts aus.</summary>
public static class AusweisAussteller
{
    // Feste Zeiten: Ausweise laufen nicht ab, sondern werden gesperrt, und die PC-Uhr darf keine Rolle spielen.
    private static readonly DateTimeOffset GueltigAb = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset GueltigBis = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <param name="zwischenstelleDer">Zertifikat des Beitrittsschlüssels; seine Rolle gilt für das Gerät.</param>
    /// <param name="geraeteschluessel">Schlüssel des Geräts; gebraucht wird nur der öffentliche Teil.</param>
    /// <exception cref="CryptographicException">Beitrittsschlüssel, Zwischenstelle und Anker passen nicht zusammen.</exception>
    public static Ausweis StelleAus(
        Vertrauensanker anker, byte[] zwischenstelleDer, ECDsa beitrittsschluessel, ECDsa geraeteschluessel, Guid geraeteId)
    {
        if (geraeteId == Guid.Empty)
        {
            throw new ArgumentException("Die Geräte-ID fehlt.", nameof(geraeteId));
        }

        using var zwischenstelle = Zertifikate.Lade(zwischenstelleDer);
        using var oeffentlich = ECDsa.Create();
        oeffentlich.ImportSubjectPublicKeyInfo(geraeteschluessel.ExportSubjectPublicKeyInfo(), out _);

        var antrag = new CertificateRequest(AusweisFormat.GeraeteName(geraeteId), oeffentlich, HashAlgorithmName.SHA256);
        antrag.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, critical: true));
        antrag.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));

        using var geraet = antrag.Create(
            zwischenstelle.SubjectName, X509SignatureGenerator.CreateForECDsa(beitrittsschluessel), GueltigAb, GueltigBis, Seriennummer());
        var ausweis = new Ausweis(geraet.RawData, (byte[])zwischenstelleDer.Clone());

        return AusweisPruefer.Pruefe(ausweis, anker) is not null
            ? ausweis
            : throw new CryptographicException("Der ausgestellte Ausweis gilt nicht: Beitrittsschlüssel, Zwischenstelle und Kundenwurzel passen nicht zusammen.");
    }

    private static byte[] Seriennummer()
    {
        var nummer = RandomNumberGenerator.GetBytes(16);
        nummer[0] = (byte)((nummer[0] & 0x3F) | 0x40); // positiv und ohne führende Null, wie DER es verlangt
        return nummer;
    }
}
