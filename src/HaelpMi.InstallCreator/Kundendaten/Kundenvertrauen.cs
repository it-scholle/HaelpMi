using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <param name="Zertifikat">X.509 (DER), Base64.</param>
/// <param name="Privat">Geheimer ECDSA-P-256-Schlüssel (PKCS#8, DER), Base64.</param>
internal sealed record Zertifikatsstelle(string Zertifikat, string Privat)
{
    /// <summary>Ohne privaten Schlüssel, damit er nicht über eine Ausgabe oder Meldung nach außen gelangt.</summary>
    public override string ToString() => nameof(Zertifikatsstelle);
}

/// <summary>Geheimer Beitrittsschlüssel mit seinem Zertifikat, wie er in einen Installer kommt (DER).</summary>
internal sealed class Beitrittsschluessel(byte[] zertifikat, byte[] privat)
{
    public byte[] Zertifikat => zertifikat;
    public byte[] Privat => privat;
}

/// <summary>Was die Installer eines Kunden enthalten. Der geheime Schlüssel der Kundenwurzel gehört nie dazu.</summary>
internal sealed class Beitrittsdaten(byte[] kundenwurzel, byte[] vertrauensliste, Beitrittsschluessel user, Beitrittsschluessel admin)
{
    public byte[] Kundenwurzel => kundenwurzel;
    public byte[] Vertrauensliste => vertrauensliste;
    public Beitrittsschluessel User => user;
    public Beitrittsschluessel Admin => admin;
}

/// <summary>
/// Kundenwurzel, Beitrittsschlüssel und geltende Vertrauensliste einer Kundengruppe. Die Formate gibt HaelpMi.Core vor
/// (docs/wissen/vertrauenskern.md); sie stehen hier ein zweites Mal, weil dieses Projekt Core nicht referenziert.
/// KundenvertrauenTests prüft beides gegeneinander.
/// </summary>
/// <param name="Vertrauensliste">Signierter Umschlag, Base64.</param>
internal sealed record Kundenvertrauen(
    Guid CustomerGroupId,
    Zertifikatsstelle Wurzel,
    Zertifikatsstelle BeitrittUser,
    Zertifikatsstelle BeitrittAdmin,
    string Vertrauensliste,
    DateTime ErstelltAm)
{
    private const string RollenOid = "1.2.840.113556.1.8000.2554.58226.47213.26867.16941.33108.6763407.14651302.1";
    private const ushort ArtVertrauensliste = 5;
    private const ushort Formatversion = 1;
    private const int SignaturLaenge = 64;

    // Feste Zeiten: Die Zertifikate laufen nicht ab, sondern werden gesperrt, und die PC-Uhr darf keine Rolle spielen.
    private static readonly DateTimeOffset GueltigAb = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset GueltigBis = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static ReadOnlySpan<byte> LeereListe =>
        """{"nummer":1,"epoche":1,"gesperrteAusweise":[],"gesperrteBeitrittsschluessel":[],"gueltigeAdminAusweise":[],"pflicht":[]}"""u8;

    // DER-UTF8String „User“ bzw. „Admin“.
    private static byte[] RolleUser => [0x0C, 4, .. "User"u8];
    private static byte[] RolleAdmin => [0x0C, 5, .. "Admin"u8];

    public override string ToString() => $"{nameof(Kundenvertrauen)} {CustomerGroupId}";

    public static Kundenvertrauen Erzeugen(Guid customerGroupId, DateTime jetzt)
    {
        using var wurzelSchluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var wurzelName = new X500DistinguishedName($"CN=HaelpMi Kundenwurzel {customerGroupId}");
        var wurzel = Ausstellen(wurzelName, wurzelSchluessel, wurzelName, wurzelSchluessel, rolle: null);

        Zertifikatsstelle Beitritt(string art, byte[] rolle)
        {
            using var schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            // Eigene Kennung im Namen: Ein später neu ausgestellter Beitrittsschlüssel darf nicht gleich heißen.
            var name = new X500DistinguishedName($"CN=HaelpMi Beitritt {art} {Guid.NewGuid()}");
            return Ausstellen(name, schluessel, wurzelName, wurzelSchluessel, rolle);
        }

        return new Kundenvertrauen(
            customerGroupId, wurzel, Beitritt("User", RolleUser), Beitritt("Admin", RolleAdmin),
            Convert.ToBase64String(ListeSignieren(customerGroupId, LeereListe, wurzelSchluessel)), jetzt);
    }

    /// <summary>
    /// Prüft vor jedem Build, dass alles zusammenpasst: Ein Installer mit unpassenden Schlüsseln fiele erst beim
    /// Kunden auf und müsste an jedem PC ersetzt werden.
    /// </summary>
    /// <exception cref="TresorException">Unvollständig oder nicht zusammengehörig.</exception>
    public Beitrittsdaten FuerInstaller()
    {
        try
        {
            using var wurzel = Laden(Wurzel);
            var daten = new Beitrittsdaten(
                wurzel.RawData, Convert.FromBase64String(Vertrauensliste),
                BeitrittLaden(BeitrittUser, wurzel, RolleUser), BeitrittLaden(BeitrittAdmin, wurzel, RolleAdmin));
            ListePruefen(daten.Vertrauensliste, wurzel);
            return daten;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or ArgumentException)
        {
            // Ohne InnerException: Nichts aus dem Tresorinhalt darf über einen Stacktrace ins Crash-Log gelangen.
            throw new TresorException(
                $"Die Schlüssel der Kundengruppe {CustomerGroupId} im Tresor sind beschädigt. Bitte Vaultwarden (Datenbank und Anhänge) aus einer Sicherung wiederherstellen.");
        }
    }

    private static Zertifikatsstelle Ausstellen(
        X500DistinguishedName name, ECDsa schluessel, X500DistinguishedName aussteller, ECDsa ausstellerSchluessel, byte[]? rolle)
    {
        var antrag = new CertificateRequest(name, schluessel, HashAlgorithmName.SHA256);
        var istBeitritt = rolle is not null;
        antrag.CertificateExtensions.Add(new X509BasicConstraintsExtension(
            certificateAuthority: true, hasPathLengthConstraint: istBeitritt, pathLengthConstraint: 0, critical: true));
        antrag.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, critical: true));
        if (istBeitritt)
        {
            // Nicht kritisch: Windows lehnt unbekannte kritische Erweiterungen ab; die Prüfung im Core verlangt sie.
            antrag.CertificateExtensions.Add(new X509Extension(RollenOid, rolle!, critical: false));
        }

        var nummer = RandomNumberGenerator.GetBytes(16);
        nummer[0] = (byte)((nummer[0] & 0x3F) | 0x40); // positiv und ohne führende Null, wie DER es verlangt
        using var zertifikat = antrag.Create(
            aussteller, X509SignatureGenerator.CreateForECDsa(ausstellerSchluessel), GueltigAb, GueltigBis, nummer);
        return new Zertifikatsstelle(Convert.ToBase64String(zertifikat.RawData), Convert.ToBase64String(schluessel.ExportPkcs8PrivateKey()));
    }

    private static X509Certificate2 Laden(Zertifikatsstelle stelle)
    {
        var zertifikat = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(stelle.Zertifikat));
        using var privat = ECDsa.Create();
        privat.ImportPkcs8PrivateKey(Convert.FromBase64String(stelle.Privat), out _);
        if (!privat.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(zertifikat.PublicKey.ExportSubjectPublicKeyInfo()))
        {
            zertifikat.Dispose();
            throw new CryptographicException("Schlüssel und Zertifikat gehören nicht zusammen.");
        }
        return zertifikat;
    }

    private static Beitrittsschluessel BeitrittLaden(Zertifikatsstelle stelle, X509Certificate2 wurzel, byte[] rolle)
    {
        using var zertifikat = Laden(stelle);
        using var kette = new X509Chain();
        kette.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        kette.ChainPolicy.CustomTrustStore.Add(wurzel);
        kette.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        kette.ChainPolicy.DisableCertificateDownloads = true;
        kette.ChainPolicy.VerificationFlags = X509VerificationFlags.IgnoreNotTimeValid;
        // Vertauschte Beitrittsschlüssel gäben jedem User-Installer Admin-Rechte.
        var rollen = zertifikat.Extensions.Where(e => e.Oid?.Value == RollenOid).ToList();
        if (!kette.Build(zertifikat) || rollen.Count != 1 || !rollen[0].RawData.AsSpan().SequenceEqual(rolle))
        {
            throw new CryptographicException("Der Beitrittsschlüssel gehört nicht zur Kundenwurzel oder hat die falsche Rolle.");
        }
        return new Beitrittsschluessel(zertifikat.RawData, Convert.FromBase64String(stelle.Privat));
    }

    private static byte[] ListeSignieren(Guid kundengruppe, ReadOnlySpan<byte> inhalt, ECDsa wurzel)
    {
        using var ziel = new MemoryStream();
        ziel.Write(ListenKopf(kundengruppe));
        FeldSchreiben(ziel, inhalt);
        // Ausweis und Zwischenstelle bleiben leer: Die Liste signiert die Kundenwurzel selbst.
        FeldSchreiben(ziel, []);
        FeldSchreiben(ziel, []);
        var signatur = wurzel.SignData(ziel.ToArray(), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        FeldSchreiben(ziel, signatur);
        return ziel.ToArray();
    }

    private void ListePruefen(byte[] liste, X509Certificate2 wurzel)
    {
        using var schluessel = wurzel.GetECDsaPublicKey();
        var signiert = liste.AsSpan(0, Math.Max(0, liste.Length - SignaturLaenge - sizeof(int)));
        if (!signiert.StartsWith(ListenKopf(CustomerGroupId))
            || !schluessel!.VerifyData(signiert, liste.AsSpan(liste.Length - SignaturLaenge), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
        {
            throw new CryptographicException("Die Vertrauensliste gehört nicht zur Kundenwurzel.");
        }
    }

    /// <summary>Kennung, Art, Formatversion und Kundengruppe.</summary>
    private static byte[] ListenKopf(Guid kundengruppe)
    {
        using var ziel = new MemoryStream();
        Span<byte> zahl = stackalloc byte[sizeof(ushort)];
        FeldSchreiben(ziel, "HaelpMi.Umschlag"u8);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, ArtVertrauensliste);
        FeldSchreiben(ziel, zahl);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, Formatversion);
        FeldSchreiben(ziel, zahl);
        FeldSchreiben(ziel, kundengruppe.ToByteArray(bigEndian: true));
        return ziel.ToArray();
    }

    private static void FeldSchreiben(MemoryStream ziel, ReadOnlySpan<byte> feld)
    {
        Span<byte> laenge = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(laenge, feld.Length);
        ziel.Write(laenge);
        ziel.Write(feld);
    }
}
