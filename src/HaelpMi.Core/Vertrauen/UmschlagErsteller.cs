using System.Security.Cryptography;

namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Signiert Inhalte dieses Geräts. Welcher Schlüssel unterschreibt, folgt allein aus der Art des Umschlags.
/// Vertrauenslisten signiert nur der Anbieter mit der Kundenwurzel, nie ein Gerät.
/// </summary>
public sealed class UmschlagErsteller(Vertrauensanker anker, ISchluesselablage ablage)
{
    /// <param name="ausweis">Ausweis zum Schlüssel der jeweiligen Art: Admin-Ausweis für Konfiguration und Freigabe, sonst Geräteausweis.</param>
    /// <exception cref="CryptographicException">Schlüssel nicht nutzbar, oder der Ausweis passt nicht zu Schlüssel und Art.</exception>
    public byte[] Erstelle(UmschlagArt art, ReadOnlySpan<byte> inhalt, Ausweis ausweis)
    {
        var rolle = Unterzeichnerregeln.Rolle(art)
            ?? throw new ArgumentException("Diese Art signiert kein Gerät.", nameof(art));
        if (inhalt.Length > UmschlagFormat.MaxInhalt(art))
        {
            throw new ArgumentException($"Der Inhalt ist größer als {UmschlagFormat.MaxInhalt(art)} Byte.", nameof(inhalt));
        }

        var geprueft = AusweisPruefer.Pruefe(ausweis, anker);
        if (geprueft is null || geprueft.Rolle != rolle)
        {
            throw new CryptographicException($"Der Ausweis berechtigt nicht zum Signieren von {art}.");
        }

        var signiert = UmschlagFormat.SchreibeSigniertenTeil(art, anker.Kundengruppe, inhalt);
        using var schluessel = ablage.Oeffne(Unterzeichnerregeln.Zweck(rolle));
        var signatur = schluessel.SignData(signiert, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        if (!geprueft.Schluessel.Prueft(signiert, signatur))
        {
            throw new CryptographicException("Der gespeicherte Schlüssel gehört nicht zum Ausweis.");
        }

        return UmschlagFormat.Schreibe(signiert, ausweis, signatur);
    }
}
