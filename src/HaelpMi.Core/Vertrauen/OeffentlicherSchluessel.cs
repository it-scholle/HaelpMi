using System.Security.Cryptography;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Öffentlicher ECDSA-P-256-Schlüssel in genau einer zugelassenen Kodierung.</summary>
internal sealed class OeffentlicherSchluessel
{
    private const int SpkiLaenge = 91;

    // Alles vor den Koordinaten: id-ecPublicKey, benannte Kurve P-256, unkomprimierter Punkt. Andere Schreibweisen
    // desselben Schlüssels (komprimiert, ausgeschriebene Kurve) ergäben einen anderen Fingerabdruck.
    private static readonly byte[] SpkiAnfang = Convert.FromHexString("3059301306072A8648CE3D020106082A8648CE3D03010703420004");

    private OeffentlicherSchluessel(byte[] spki)
    {
        Spki = spki;
        Fingerabdruck = Fingerabdruck.Aus(this);
    }

    public ReadOnlyMemory<byte> Spki { get; }

    public Fingerabdruck Fingerabdruck { get; }

    /// <exception cref="CryptographicException">Kein gültiger P-256-Schlüssel in der zugelassenen Kodierung.</exception>
    public static OeffentlicherSchluessel Aus(byte[] spki)
    {
        if (spki.Length != SpkiLaenge || !spki.AsSpan().StartsWith(SpkiAnfang))
        {
            throw new CryptographicException("Kein ECDSA-P-256-Schlüssel mit benannter Kurve und unkomprimiertem Punkt.");
        }

        // Schon hier importieren: Ein Punkt neben der Kurve soll das Lesen scheitern lassen, nicht erst die Signaturprüfung.
        using var probe = ECDsa.Create();
        try
        {
            probe.ImportSubjectPublicKeyInfo(spki, out _);
        }
        catch (PlatformNotSupportedException ex)
        {
            // So meldet Windows einen Punkt neben der Kurve.
            throw new CryptographicException("Der Schlüssel ist kein gültiger Punkt auf P-256.", ex);
        }

        return new OeffentlicherSchluessel(spki);
    }

    public bool Prueft(
        ReadOnlySpan<byte> daten, ReadOnlySpan<byte> signatur,
        DSASignatureFormat format = DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
    {
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(Spki.Span, out _);
        return ecdsa.VerifyData(daten, signatur, HashAlgorithmName.SHA256, format);
    }
}
