using System.IO;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace HaelpMi.InstallCreator.Updates;

/// <param name="Version">Dreiteilig, z. B. <c>1.0.1</c>.</param>
/// <param name="Architektur">1 = x64, 2 = ARM64 (wie <c>UpdateArchitektur</c> im Programm).</param>
/// <param name="Kanal">1 = produktiv, 2 = Test (wie <c>UpdateKanal</c> im Programm).</param>
internal sealed record UpdateManifestDaten(
    string Produkt, string Version, string KleinsteAusgangsversion, ushort Architektur, ushort Kanal, long Groesse, byte[] PaketSha256);

/// <summary>
/// Schreibt das Update-Manifest v2 byteweise wie <c>UpdateManifestFormat</c> in HaelpMi.Core. Der Install-Creator hat bewusst
/// keinen Verweis auf Core (AGENTS.md), daher das Duplikat; ein Test liest die Ausgabe mit dem Programm-Code und hält beides gleich.
/// Beschreibung des Formats: docs/wissen/update-paket.md.
/// </summary>
internal static class UpdateManifestSchreiber
{
    public const ushort Formatversion = 2;
    public const int KennungLaenge = 8;
    public const int SignaturLaenge = 64;
    public const string ProduktName = "HaelpMi";
    public const ushort ArchitekturX64 = 1;
    public const ushort KanalProduktiv = 1;
    public const ushort KanalTest = 2;

    private static ReadOnlySpan<byte> Kennung => "HaelpMi.UpdateManifest"u8;

    public static byte[] SignierterTeil(UpdateManifestDaten manifest)
    {
        using var ziel = new MemoryStream();
        Span<byte> zahl = stackalloc byte[sizeof(ulong)];

        Feld(ziel, Kennung);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, Formatversion);
        Feld(ziel, zahl[..sizeof(ushort)]);
        Feld(ziel, Encoding.UTF8.GetBytes(manifest.Produkt));
        Feld(ziel, Encoding.UTF8.GetBytes(manifest.Version));
        Feld(ziel, Encoding.UTF8.GetBytes(manifest.KleinsteAusgangsversion));
        BinaryPrimitives.WriteUInt16BigEndian(zahl, manifest.Architektur);
        Feld(ziel, zahl[..sizeof(ushort)]);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, manifest.Kanal);
        Feld(ziel, zahl[..sizeof(ushort)]);
        BinaryPrimitives.WriteUInt64BigEndian(zahl, (ulong)manifest.Groesse);
        Feld(ziel, zahl);
        Feld(ziel, manifest.PaketSha256);
        return ziel.ToArray();
    }

    public static byte[] Schreibe(UpdateManifestDaten manifest, IReadOnlyList<(byte[] Kennung, byte[] Signatur)> signaturen)
    {
        using var ziel = new MemoryStream();
        ziel.Write(SignierterTeil(manifest));
        Span<byte> anzahl = stackalloc byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16BigEndian(anzahl, (ushort)signaturen.Count);
        Feld(ziel, anzahl);
        foreach (var (kennung, signatur) in signaturen)
        {
            Feld(ziel, kennung);
            Feld(ziel, signatur);
        }
        return ziel.ToArray();
    }

    /// <summary>Größe und SHA-256, ohne das Paket ganz in den Speicher zu laden.</summary>
    public static async Task<(long Groesse, byte[] Sha256)> PaketBeschreibenAsync(string pfad)
    {
        await using var datei = new FileStream(pfad, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true);
        return (datei.Length, await SHA256.HashDataAsync(datei));
    }

    private static void Feld(Stream ziel, ReadOnlySpan<byte> inhalt)
    {
        Span<byte> laenge = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(laenge, inhalt.Length);
        ziel.Write(laenge);
        ziel.Write(inhalt);
    }
}
