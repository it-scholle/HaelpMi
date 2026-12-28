using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace HaelpMi.InstallCreator.Vaultwarden.Tests;

/// <summary>
/// Erfundenes Konto im Wegwerf-Server. bw kann keine Konten anlegen, deshalb bildet dieser Test die Registrierung
/// des Web-Tresors nach. Das Produkt selbst spricht nie direkt mit der API.
/// </summary>
internal sealed record Testkonto(string Email, string Passwort)
{
    private const int KdfPbkdf2 = 0;
    private const int KdfDurchlaeufe = 600_000;

    public static async Task<Testkonto> AnlegenAsync(HttpClient http)
    {
        var konto = new Testkonto($"test-{Guid.NewGuid():N}@example.org", $"Erfunden {Guid.NewGuid():N}");

        var bestaetigung = await http.PostAsJsonAsync("identity/accounts/register/send-verification-email", new { email = konto.Email, name = "Erfunden" });
        await ErfolgPruefenAsync(bestaetigung);
        var nachweis = (await bestaetigung.Content.ReadAsStringAsync()).Trim('"');

        var hauptschluessel = Rfc2898DeriveBytes.Pbkdf2(konto.Passwort, Encoding.UTF8.GetBytes(konto.Email), KdfDurchlaeufe, HashAlgorithmName.SHA256, 32);
        var passwortHash = Rfc2898DeriveBytes.Pbkdf2(hauptschluessel, Encoding.UTF8.GetBytes(konto.Passwort), 1, HashAlgorithmName.SHA256, 32);
        var gestreckt = Ableiten(hauptschluessel, "enc").Concat(Ableiten(hauptschluessel, "mac")).ToArray();
        var kontoschluessel = RandomNumberGenerator.GetBytes(64);
        using var rsa = RSA.Create(2048);

        await ErfolgPruefenAsync(await http.PostAsJsonAsync("identity/accounts/register/finish", new
        {
            email = konto.Email,
            emailVerificationToken = nachweis,
            kdf = KdfPbkdf2,
            kdfIterations = KdfDurchlaeufe,
            masterPasswordHash = Convert.ToBase64String(passwortHash),
            userSymmetricKey = Verschluesselt(kontoschluessel, gestreckt),
            userAsymmetricKeys = new
            {
                publicKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo()),
                encryptedPrivateKey = Verschluesselt(rsa.ExportPkcs8PrivateKey(), kontoschluessel),
            },
        }));
        return konto;
    }

    private static byte[] Ableiten(byte[] schluessel, string zweck) =>
        HKDF.Expand(HashAlgorithmName.SHA256, schluessel, 32, Encoding.UTF8.GetBytes(zweck));

    /// <summary>Format „2.iv|daten|mac“ von Bitwarden: AES-256-CBC mit HMAC-SHA256.</summary>
    private static string Verschluesselt(byte[] daten, byte[] schluessel)
    {
        using var aes = Aes.Create();
        aes.Key = schluessel[..32];
        var iv = RandomNumberGenerator.GetBytes(16);
        var verschluesselt = aes.EncryptCbc(daten, iv);
        var mac = HMACSHA256.HashData(schluessel[32..], iv.Concat(verschluesselt).ToArray());
        return $"2.{Convert.ToBase64String(iv)}|{Convert.ToBase64String(verschluesselt)}|{Convert.ToBase64String(mac)}";
    }

    private static async Task ErfolgPruefenAsync(HttpResponseMessage antwort)
    {
        if (!antwort.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Testkonto nicht angelegt: {(int)antwort.StatusCode} {await antwort.Content.ReadAsStringAsync()}");
        }
    }
}
