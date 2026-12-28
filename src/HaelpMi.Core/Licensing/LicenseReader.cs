using System.Text.Json;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Storage;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace HaelpMi.Core.Licensing;

/// <summary>
/// Liest die mitgelieferte Lizenzdatei (<see cref="AppPaths.LicenseFilePath"/>) und prüft
/// sie gegen die eigene <see cref="License.CustomerGroupId"/> - eine gültig signierte
/// Lizenz einer anderen Kundengruppe wird genauso als <see cref="LicenseStatus.Invalid"/>
/// abgelehnt wie eine manipulierte Datei (#18-Diskussion zu #31: ein reines Ablaufdatum
/// ließe sich sonst einfach bei einer anderen Installation einspielen). Kein Hard-Lock bei
/// Ablauf oder Fehlern (CLAUDE.md "Lizenz &amp; Secrets") - jedes Ergebnis außer
/// <see cref="LicenseStatus.Valid"/> ist für den Aufrufer ein reiner Informationsstand,
/// kein Abbruchgrund.
/// </summary>
public static class LicenseReader
{
    /// <summary>Kurz (rund 0,2 s), weil die Prüfung im laufenden Betrieb auf dem UI-Thread liest.</summary>
    internal const int DefaultReadAttempts = 5;

    private static readonly TimeSpan ReadRetryDelay = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Issue #56: der Prüfschlüssel ist seit der Umstellung auf ein Schlüsselpaar PRO
    /// Kundengruppe kein fest einkompilierter Wert mehr, sondern kommt aus
    /// <see cref="Models.DeploymentInfo.LicensePublicKeyHex"/> - der Aufrufer liest ihn dort
    /// und reicht ihn hier durch (siehe HaelpMi.Agent/HaelpMi.Config App.xaml.cs).
    /// </summary>
    public static LicenseCheckResult Load(Guid ownCustomerGroupId, byte[] publicKeyBytes) =>
        Load(AppPaths.LicenseFilePath, ownCustomerGroupId, publicKeyBytes);

    /// <summary>
    /// Issue #94: dieselbe Prüfung wie <see cref="Load(Guid, byte[])"/>, nur für eine wegen
    /// eines Downgrades vorgemerkte, noch nicht aktive Lizenz (siehe
    /// <see cref="PendingLicenseSwitch"/>) statt für die gerade aktive.
    /// </summary>
    public static LicenseCheckResult LoadPending(Guid ownCustomerGroupId, byte[] publicKeyBytes) =>
        Load(AppPaths.PendingLicenseFilePath, ownCustomerGroupId, publicKeyBytes);

    /// <summary>
    /// Dateipfad als zusätzlicher Parameter (statt fest verdrahtet), damit Tests mit einer
    /// temporären Datei arbeiten können - gleiches Prinzip wie
    /// <c>UpdatePackageVerifier.Verify</c>.
    /// </summary>
    internal static LicenseCheckResult Load(string filePath, Guid ownCustomerGroupId, byte[] publicKeyBytes, int readAttempts = DefaultReadAttempts)
    {
        if (!File.Exists(filePath))
        {
            return new LicenseCheckResult(LicenseStatus.Missing, null);
        }

        License? license;
        try
        {
            license = JsonSerializer.Deserialize<License>(ReadWithRetry(filePath, readAttempts));
        }
        catch (JsonException)
        {
            return new LicenseCheckResult(LicenseStatus.Invalid, null);
        }
        catch (FileNotFoundException)
        {
            return new LicenseCheckResult(LicenseStatus.Missing, null);
        }
        catch (Exception ex) when (IsReadFailure(ex))
        {
            BetriebsLog.Warnung(LicenseCheckLog.Modul, $"Lizenzdatei {Path.GetFileName(filePath)} nach {readAttempts} Versuchen nicht lesbar.", ex);
            return new LicenseCheckResult(LicenseStatus.Missing, null) { ReadFailedSinceUtc = DateTime.UtcNow };
        }

        if (license is null || !HasValidSignature(license, publicKeyBytes))
        {
            return new LicenseCheckResult(LicenseStatus.Invalid, null);
        }

        return Classify(license, ownCustomerGroupId);
    }

    /// <summary>
    /// Issue #54-Nacharbeit (01.09.2026): Lizenz als kompakter Text statt Datei-Anhang, siehe
    /// <see cref="LicenseKeyText"/>. Signatur wird direkt über die aus dem Text dekodierten
    /// Rohbytes geprüft (nicht über ein aus geparsten Feldern neu zusammengesetztes
    /// <see cref="License"/>), damit kein Rundungs-/Formatierungsdrift beim erneuten
    /// Zusammenbauen des Datums die Prüfung verfälschen kann.
    /// </summary>
    public static LicenseCheckResult LoadFromKeyText(string keyText, Guid ownCustomerGroupId, byte[] publicKeyBytes)
    {
        if (!LicenseKeyText.TryDecode(keyText, out var payloadBytes, out var signatureBytes))
        {
            return new LicenseCheckResult(LicenseStatus.Invalid, null);
        }

        if (!TryVerifySignature(payloadBytes, signatureBytes, publicKeyBytes))
        {
            return new LicenseCheckResult(LicenseStatus.Invalid, null);
        }

        var license = LicenseKeyText.ParsePayload(payloadBytes, Convert.ToBase64String(signatureBytes));
        return license is null ? new LicenseCheckResult(LicenseStatus.Invalid, null) : Classify(license, ownCustomerGroupId);
    }

    /// <summary>
    /// Nur Signaturprüfung, absichtlich OHNE die Kundengruppen-/Ablaufprüfung aus
    /// <see cref="Classify"/> - für <see cref="LicenseImporter"/>, der beim manuellen Import
    /// anders als der sonst überall genutzte <see cref="LoadFromKeyText"/> bewusst zwischen
    /// "falscher Kunde"/"abgelaufen" und "gar nicht als Lizenzschlüssel erkennbar"
    /// unterscheiden soll (Nutzervorgabe: unterschiedliche Meldungen je Fehlerart).
    /// Gibt <c>null</c> zurück, wenn der Text nicht dekodierbar ist oder die Signatur nicht
    /// zum eingebetteten öffentlichen Schlüssel passt - beides "kein echter Lizenzschlüssel".
    /// </summary>
    internal static License? TryVerifyKeyTextAuthenticity(string keyText, byte[] publicKeyBytes)
    {
        if (!LicenseKeyText.TryDecode(keyText, out var payloadBytes, out var signatureBytes))
        {
            return null;
        }

        if (!TryVerifySignature(payloadBytes, signatureBytes, publicKeyBytes))
        {
            return null;
        }

        return LicenseKeyText.ParsePayload(payloadBytes, Convert.ToBase64String(signatureBytes));
    }

    private static string ReadWithRetry(string filePath, int attempts)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(filePath);
            }
            catch (Exception ex) when (IsReadFailure(ex) && attempt < attempts)
            {
                Thread.Sleep(ReadRetryDelay);
            }
        }
    }

    private static bool IsReadFailure(Exception ex) => ex is IOException or UnauthorizedAccessException;

    internal static LicenseCheckResult Classify(License license, Guid ownCustomerGroupId)
    {
        if (license.CustomerGroupId != ownCustomerGroupId)
        {
            return new LicenseCheckResult(LicenseStatus.Invalid, null);
        }

        var status = license.ExpiryDateUtc < DateTime.UtcNow ? LicenseStatus.Expired : LicenseStatus.Valid;
        return new LicenseCheckResult(status, license);
    }

    private static bool HasValidSignature(License license, byte[] publicKeyBytes)
    {
        byte[] signature;
        try
        {
            signature = Convert.FromBase64String(license.SignatureBase64);
        }
        catch (FormatException)
        {
            return false;
        }

        return TryVerifySignature(license.GetSigningPayload(), signature, publicKeyBytes);
    }

    /// <summary>
    /// BouncyCastle's <see cref="Ed25519PublicKeyParameters"/>-Konstruktor prüft den
    /// öffentlichen Schlüssel bereits beim Erzeugen und wirft <see cref="ArgumentException"/>
    /// ("invalid public key"), statt erst bei der eigentlichen Signaturprüfung ein sauberes
    /// "ungültig" zurückzugeben - z. B. für den früheren, nie ersetzten 32-Nullbyte-
    /// Platzhalter (Issue #55) oder ein beschädigtes <c>deployment.json</c>. Ohne diesen
    /// Fang riss das bis zum globalen DispatcherUnhandledException-Handler der aufrufenden
    /// UI durch - der "Lizenz einspielen"-Button wirkte dadurch wirkungslos, ohne jede
    /// Fehlermeldung. Ein falsch konfigurierter Prüfschlüssel ist aus Sicht des Aufrufers
    /// dasselbe wie eine fehlgeschlagene Prüfung, kein Programmfehler.
    /// </summary>
    private static bool TryVerifySignature(byte[] payload, byte[] signature, byte[] publicKeyBytes)
    {
        try
        {
            var publicKey = new Ed25519PublicKeyParameters(publicKeyBytes, 0);
            var verifier = new Ed25519Signer();
            verifier.Init(false, publicKey);
            verifier.BlockUpdate(payload, 0, payload.Length);
            return verifier.VerifySignature(signature);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
