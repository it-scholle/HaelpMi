using System;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace HaelpMi.InstallCreator.Licensing;

/// <summary>
/// Signiert Lizenzen mit dem Kunden-Lizenzschlüssel (Ed25519, CLAUDE.md "Lizenz &amp;
/// Secrets" Schlüssel Nr. 1 - separat vom Update-Signaturschlüssel). Signiert direkt über
/// <see cref="License.GetSigningPayload"/> ohne SHA-256-Vorstufe - muss exakt zu
/// <c>HaelpMi.Core.Licensing.LicenseReader.HasValidSignature</c> (Issue #19) passen, sonst
/// verifiziert der Kunde eine hier erstellte Lizenz nicht. BouncyCastle statt Eigenbau:
/// bereits Projektabhängigkeit für exakt dieses Verfahren (siehe HaelpMi.UpdateSigner).
/// Private Schlüssel kommen aus dem Tresor (<see cref="Kundendaten.KundenSpeicher"/>) und bleiben im Arbeitsspeicher.
/// </summary>
internal static class LicenseFileSigner
{
    /// <summary>
    /// Issue #56: EIN eigenes Schlüsselpaar pro Kundengruppe statt eines globalen -
    /// automatisch erzeugt in demselben Moment, in dem die CustomerGroupId selbst entsteht
    /// (siehe BuildAdminInstallerAsync). Der öffentliche Teil wird ins jeweilige
    /// deployment.json eingebettet, der private liegt nur verschlüsselt im Tresor und
    /// verlässt den Anbieter nie.
    /// </summary>
    public static (byte[] PrivateKeyBytes, string PublicKeyHex) GenerateKeyPair()
    {
        var generator = new Ed25519KeyPairGenerator();
        generator.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));
        var keyPair = generator.GenerateKeyPair();
        var privateKey = (Ed25519PrivateKeyParameters)keyPair.Private;
        var publicKey = (Ed25519PublicKeyParameters)keyPair.Public;
        return (privateKey.GetEncoded(), Convert.ToHexString(publicKey.GetEncoded()));
    }

    public static License CreateSigned(License unsigned, byte[] privateKeyBytes)
    {
        var payload = unsigned.GetSigningPayload();

        var privateKey = new Ed25519PrivateKeyParameters(privateKeyBytes, 0);
        var signer = new Ed25519Signer();
        signer.Init(true, privateKey);
        signer.BlockUpdate(payload, 0, payload.Length);
        var signature = signer.GenerateSignature();

        return unsigned with { SignatureBase64 = Convert.ToBase64String(signature) };
    }

    /// <summary>Für Tests/Sanity-Checks in dieser Codebasis - die echte Prüfung beim Kunden übernimmt #19.</summary>
    public static bool Verify(License signed, byte[] publicKeyBytes)
    {
        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(signed.SignatureBase64);
        }
        catch (FormatException)
        {
            return false;
        }

        var payload = signed.GetSigningPayload();
        var publicKey = new Ed25519PublicKeyParameters(publicKeyBytes, 0);
        var verifier = new Ed25519Signer();
        verifier.Init(false, publicKey);
        verifier.BlockUpdate(payload, 0, payload.Length);
        return verifier.VerifySignature(signature);
    }
}
