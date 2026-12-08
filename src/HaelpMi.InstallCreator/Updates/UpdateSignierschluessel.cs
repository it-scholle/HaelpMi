using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace HaelpMi.InstallCreator.Updates;

/// <summary>
/// Geheimer Ed25519-Schlüssel zum Signieren von Update-Manifesten. Lebt nur im Arbeitsspeicher und wird beim Freigeben
/// überschrieben; <see cref="ToString"/> nennt nie Schlüsselmaterial.
/// </summary>
internal sealed class UpdateSignierschluessel : IDisposable
{
    private const int SeedLaenge = 32;
    private readonly byte[] _seed;
    private bool _freigegeben;

    private UpdateSignierschluessel(byte[] seed)
    {
        _seed = seed;
        Oeffentlich = new Ed25519PrivateKeyParameters(seed, 0).GeneratePublicKey().GetEncoded();
        Kennung = SHA256.HashData(Oeffentlich)[..UpdateManifestSchreiber.KennungLaenge];
    }

    public byte[] Oeffentlich { get; }

    /// <summary>Wie <c>UpdateManifestFormat.KennungVon</c> im Programm: die ersten 8 Byte von SHA-256 über den öffentlichen Schlüssel.</summary>
    public byte[] Kennung { get; }

    /// <summary>Für die Meldung im Protokoll: Die Kennung verrät nichts über den geheimen Teil.</summary>
    public string KennungText => Convert.ToHexString(Kennung);

    /// <param name="seed">32 Byte; wird kopiert, der Aufrufer darf seine Kopie überschreiben.</param>
    public static UpdateSignierschluessel AusSeed(ReadOnlySpan<byte> seed) =>
        seed.Length == SeedLaenge
            ? new UpdateSignierschluessel(seed.ToArray())
            : throw new ArgumentException($"Ein Ed25519-Schlüssel hat {SeedLaenge} Byte.", nameof(seed));

    public byte[] Signiere(byte[] nachricht)
    {
        ObjectDisposedException.ThrowIf(_freigegeben, this);
        var signierer = new Ed25519Signer();
        signierer.Init(true, new Ed25519PrivateKeyParameters(_seed, 0));
        signierer.BlockUpdate(nachricht, 0, nachricht.Length);
        return signierer.GenerateSignature();
    }

    public void Dispose()
    {
        _freigegeben = true;
        CryptographicOperations.ZeroMemory(_seed);
    }

    public override string ToString() => $"Update-Signierschlüssel {KennungText}";
}

/// <summary>Woher der geheime Update-Schlüssel kommt: aus Vaultwarden, nie von der Platte.</summary>
internal interface IUpdateSchluesselQuelle
{
    /// <exception cref="Kundendaten.TresorException">Schlüssel nicht erreichbar oder nicht eindeutig.</exception>
    Task<UpdateSignierschluessel> HolenAsync();
}
