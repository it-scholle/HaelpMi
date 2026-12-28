using System.Security.Cryptography;
using System.Text;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>
/// bw liest Anhänge nur aus einer Datei. Damit dort nie Klartext steht, wird der Inhalt vorher mit AES-256-GCM
/// aus .NET verschlüsselt. Der Schlüssel gilt für genau einen Anhang und liegt nur im Tresor-Eintrag.
/// </summary>
internal static class AnhangVerschluesselung
{
    private const int SchluesselLaenge = 32;
    private static readonly int NonceLaenge = AesGcm.NonceByteSizes.MaxSize;
    private static readonly int TagLaenge = AesGcm.TagByteSizes.MaxSize;

    /// <returns>Inhalt als Base64-Text (Nonce, Prüfwert, Daten), damit bw ihn beim Lesen unverändert ausgeben kann.</returns>
    public static (string Inhalt, string Schluessel) Verschluesseln(string klartext)
    {
        var schluessel = RandomNumberGenerator.GetBytes(SchluesselLaenge);
        var daten = Encoding.UTF8.GetBytes(klartext);
        var paket = new byte[NonceLaenge + TagLaenge + daten.Length];
        var (nonce, tag, verschluesselt) = Aufteilen(paket);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(schluessel, TagLaenge);
        aes.Encrypt(nonce, daten, verschluesselt, tag);
        return (Convert.ToBase64String(paket), Convert.ToBase64String(schluessel));
    }

    /// <returns>null, wenn Inhalt oder Schlüssel beschädigt sind oder nicht zusammengehören.</returns>
    public static string? Entschluesseln(string inhalt, string schluessel)
    {
        try
        {
            var paket = Convert.FromBase64String(inhalt);
            if (paket.Length < NonceLaenge + TagLaenge)
            {
                return null;
            }
            var (nonce, tag, verschluesselt) = Aufteilen(paket);
            var daten = new byte[verschluesselt.Count];
            using var aes = new AesGcm(Convert.FromBase64String(schluessel), TagLaenge);
            aes.Decrypt(nonce, verschluesselt, tag, daten);
            return Encoding.UTF8.GetString(daten);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            return null;
        }
    }

    private static (ArraySegment<byte> Nonce, ArraySegment<byte> Tag, ArraySegment<byte> Daten) Aufteilen(byte[] paket)
    {
        var alles = new ArraySegment<byte>(paket);
        return (alles[..NonceLaenge], alles.Slice(NonceLaenge, TagLaenge), alles[(NonceLaenge + TagLaenge)..]);
    }
}
