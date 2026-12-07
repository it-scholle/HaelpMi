using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Kundengruppe und ihre Wurzel. Muss aus einer nur für Administratoren beschreibbaren Quelle stammen.</summary>
public sealed class Vertrauensanker
{
    private Vertrauensanker(Guid kundengruppe, byte[] wurzel, OeffentlicherSchluessel schluessel)
    {
        Kundengruppe = kundengruppe;
        Wurzel = wurzel;
        Schluessel = schluessel;
    }

    public Guid Kundengruppe { get; }

    internal byte[] Wurzel { get; }

    internal OeffentlicherSchluessel Schluessel { get; }

    /// <param name="wurzelDer">Selbst signiertes Wurzelzertifikat (DER).</param>
    /// <exception cref="CryptographicException">Das Zertifikat taugt nicht als Kundenwurzel.</exception>
    public static Vertrauensanker Lade(Guid kundengruppe, byte[] wurzelDer)
    {
        if (kundengruppe == Guid.Empty)
        {
            throw new ArgumentException("Die Kundengruppe fehlt.", nameof(kundengruppe));
        }

        try
        {
            return LadeWurzel(kundengruppe, wurzelDer);
        }
        catch (ArgumentException ex)
        {
            // .NET wirft sie unter Windows bei einer Erweiterung mit unlesbarer OID.
            throw new CryptographicException("Das Wurzelzertifikat ist beschädigt.", ex);
        }
    }

    internal bool IstGleich(Vertrauensanker anderer) =>
        Kundengruppe == anderer.Kundengruppe && Wurzel.AsSpan().SequenceEqual(anderer.Wurzel);

    private static Vertrauensanker LadeWurzel(Guid kundengruppe, byte[] wurzelDer)
    {
        using var zertifikat = Zertifikate.Lade(wurzelDer);
        var schluessel = Zertifikate.Schluessel(zertifikat);
        if (!Zertifikate.IstStelle(zertifikat, out var pfadlaenge) || pfadlaenge == 0
            || !zertifikat.SubjectName.RawData.AsSpan().SequenceEqual(zertifikat.IssuerName.RawData)
            || !Zertifikate.IstSigniertVon(wurzelDer, schluessel))
        {
            throw new CryptographicException("Das Zertifikat ist keine Kundenwurzel.");
        }

        return new Vertrauensanker(kundengruppe, (byte[])wurzelDer.Clone(), schluessel);
    }
}
