using System.Buffers.Binary;
using System.Text;

// Diese Datei hat keine Abhängigkeit zu anderen Teilen von HaelpMi.Core: Install-Creator und UpdateSigner binden sie als
// Quelle ein (Compile Include ... Link), damit alle drei dasselbe Byteformat schreiben und lesen, ohne ein ProjectReference.
namespace HaelpMi.Core.Updates;

public enum UpdateArchitektur : ushort
{
    X64 = 1,
    Arm64 = 2,
}

public enum UpdateKanal : ushort
{
    Produktiv = 1,
    Test = 2,
}

/// <summary>
/// Signierte Angaben zu einem Update-Paket. Alles steht in der Signatur: Wer Version, Architektur, Kanal oder Hash ändert,
/// macht sie ungültig. Ein altes echtes Paket lässt sich so nicht als neue Version ausgeben.
/// </summary>
/// <param name="Version">Dreiteilig, z. B. <c>1.0.1</c>.</param>
/// <param name="KleinsteAusgangsversion">Älter installierte PCs müssen erst eine Zwischenversion (Brückenversion) holen.</param>
/// <param name="Groesse">Größe des Pakets in Byte.</param>
/// <param name="PaketSha256">SHA-256 des Pakets, 32 Byte.</param>
public sealed record UpdateManifest(
    string Produkt,
    string Version,
    string KleinsteAusgangsversion,
    UpdateArchitektur Architektur,
    UpdateKanal Kanal,
    long Groesse,
    byte[] PaketSha256)
{
    public const string ProduktName = "HaelpMi";

    public bool Equals(UpdateManifest? other) =>
        other is not null && Produkt == other.Produkt && Version == other.Version
        && KleinsteAusgangsversion == other.KleinsteAusgangsversion && Architektur == other.Architektur && Kanal == other.Kanal
        && Groesse == other.Groesse && PaketSha256.AsSpan().SequenceEqual(other.PaketSha256);

    public override int GetHashCode() => HashCode.Combine(Produkt, Version, Architektur, Kanal, Groesse);
}

/// <param name="Schluesselkennung">Kennung des Anbieterschlüssels, 8 Byte (<see cref="UpdateManifestFormat.KennungVon"/>).</param>
/// <param name="Signatur">Ed25519, 64 Byte, über die signierten Bytes des Manifests.</param>
public sealed record ManifestSignatur(byte[] Schluesselkennung, byte[] Signatur);

/// <summary>
/// Byteformat der Manifest-Datei (Formatversion 2; Version 1 war nur der Hash des Pakets). Jedes Feld steht als Länge
/// (4 Byte, Big Endian) und Inhalt, in fester Reihenfolge:
/// Kennung, Formatversion, Produkt, Version, kleinste Ausgangsversion, Architektur, Kanal, Größe, Hash,
/// danach die Liste der Signaturen (Anzahl, dann je Schlüsselkennung und Signatur).
/// Signiert sind die Bytes aller Felder bis einschließlich Hash samt Längen. Die Datei bleibt dauerhaft in diesem Format
/// lesbar (Plan Abschnitt A): Ein neues Format schreibt erst, wer sicher ist, dass alle Geräte es verstehen.
/// </summary>
public static class UpdateManifestFormat
{
    public const ushort AktuelleFormatversion = 2;
    public const int SignaturLaenge = 64;
    public const int KennungLaenge = 8;
    public const int HashLaenge = 32;

    /// <summary>Mehr Signaturen sind weder nötig (Update, Reserve, ein Nachfolger) noch erlaubt.</summary>
    public const int MaxSignaturen = 8;

    /// <summary>Obergrenze der ganzen Datei; ein Manifest ist wenige hundert Byte groß.</summary>
    public const int MaxDatei = 4096;

    private const int MaxText = 64;

    private static ReadOnlySpan<byte> Kennung => "HaelpMi.UpdateManifest"u8;

    /// <summary>Die Bytes, die jede Signatur abdeckt.</summary>
    public static byte[] SignierterTeil(UpdateManifest manifest)
    {
        using var ziel = new MemoryStream();
        Span<byte> zahl = stackalloc byte[sizeof(ulong)];

        SchreibeFeld(ziel, Kennung);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, AktuelleFormatversion);
        SchreibeFeld(ziel, zahl[..sizeof(ushort)]);
        SchreibeFeld(ziel, Encoding.UTF8.GetBytes(manifest.Produkt));
        SchreibeFeld(ziel, Encoding.UTF8.GetBytes(manifest.Version));
        SchreibeFeld(ziel, Encoding.UTF8.GetBytes(manifest.KleinsteAusgangsversion));
        BinaryPrimitives.WriteUInt16BigEndian(zahl, (ushort)manifest.Architektur);
        SchreibeFeld(ziel, zahl[..sizeof(ushort)]);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, (ushort)manifest.Kanal);
        SchreibeFeld(ziel, zahl[..sizeof(ushort)]);
        BinaryPrimitives.WriteUInt64BigEndian(zahl, (ulong)manifest.Groesse);
        SchreibeFeld(ziel, zahl);
        SchreibeFeld(ziel, manifest.PaketSha256);
        return ziel.ToArray();
    }

    public static byte[] Schreibe(UpdateManifest manifest, IReadOnlyList<ManifestSignatur> signaturen)
    {
        if (signaturen.Count is 0 or > MaxSignaturen)
        {
            throw new ArgumentException($"Ein Manifest braucht 1 bis {MaxSignaturen} Signaturen.", nameof(signaturen));
        }

        using var ziel = new MemoryStream();
        ziel.Write(SignierterTeil(manifest));
        Span<byte> anzahl = stackalloc byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16BigEndian(anzahl, (ushort)signaturen.Count);
        SchreibeFeld(ziel, anzahl);
        foreach (var signatur in signaturen)
        {
            SchreibeFeld(ziel, signatur.Schluesselkennung);
            SchreibeFeld(ziel, signatur.Signatur);
        }
        return ziel.ToArray();
    }

    /// <summary>Kennung eines Anbieterschlüssels: die ersten 8 Byte von SHA-256 über den öffentlichen Schlüssel.</summary>
    public static byte[] KennungVon(ReadOnlySpan<byte> oeffentlicherSchluessel) =>
        System.Security.Cryptography.SHA256.HashData(oeffentlicherSchluessel)[..KennungLaenge];

    /// <summary>Zerlegt nur den Rahmen; ob die Signaturen stimmen, prüft <c>UpdateManifestPruefer</c>.</summary>
    /// <returns><c>null</c> bei beschädigter, abgeschnittener, verlängerter oder unbekannter Datei.</returns>
    public static GelesenesManifest? Lese(ReadOnlyMemory<byte> bytes)
    {
        if (bytes.Length > MaxDatei)
        {
            return null;
        }

        var rest = bytes;
        if (!LeseFeld(ref rest, Kennung.Length, out var kennung) || !kennung.Span.SequenceEqual(Kennung)
            || !LeseFeld(ref rest, sizeof(ushort), out var version) || version.Length != sizeof(ushort)
            || BinaryPrimitives.ReadUInt16BigEndian(version.Span) != AktuelleFormatversion
            || !LeseFeld(ref rest, MaxText, out var produkt)
            || !LeseFeld(ref rest, MaxText, out var paketVersion)
            || !LeseFeld(ref rest, MaxText, out var ausgang)
            || !LeseFeld(ref rest, sizeof(ushort), out var architektur) || architektur.Length != sizeof(ushort)
            || !LeseFeld(ref rest, sizeof(ushort), out var kanal) || kanal.Length != sizeof(ushort)
            || !LeseFeld(ref rest, sizeof(ulong), out var groesse) || groesse.Length != sizeof(ulong)
            || !LeseFeld(ref rest, HashLaenge, out var hash) || hash.Length != HashLaenge)
        {
            return null;
        }

        var signierterTeil = bytes[..(bytes.Length - rest.Length)];
        var arch = (UpdateArchitektur)BinaryPrimitives.ReadUInt16BigEndian(architektur.Span);
        var art = (UpdateKanal)BinaryPrimitives.ReadUInt16BigEndian(kanal.Span);
        var groesseWert = BinaryPrimitives.ReadUInt64BigEndian(groesse.Span);
        if (!Enum.IsDefined(arch) || !Enum.IsDefined(art) || groesseWert > long.MaxValue
            || !TryUtf8(produkt.Span, out var produktText) || !TryUtf8(paketVersion.Span, out var versionText)
            || !TryUtf8(ausgang.Span, out var ausgangText))
        {
            return null;
        }

        if (!LeseFeld(ref rest, sizeof(ushort), out var anzahlFeld) || anzahlFeld.Length != sizeof(ushort))
        {
            return null;
        }
        var anzahl = BinaryPrimitives.ReadUInt16BigEndian(anzahlFeld.Span);
        if (anzahl is 0 or > MaxSignaturen)
        {
            return null;
        }

        var signaturen = new List<ManifestSignatur>(anzahl);
        for (var i = 0; i < anzahl; i++)
        {
            if (!LeseFeld(ref rest, KennungLaenge, out var schluessel) || schluessel.Length != KennungLaenge
                || !LeseFeld(ref rest, SignaturLaenge, out var signatur) || signatur.Length != SignaturLaenge)
            {
                return null;
            }
            signaturen.Add(new ManifestSignatur(schluessel.ToArray(), signatur.ToArray()));
        }

        // Nichts darf hinter der letzten Signatur stehen: Sonst ließe sich an eine echte Datei beliebiges anhängen.
        if (rest.Length != 0)
        {
            return null;
        }

        var manifest = new UpdateManifest(produktText, versionText, ausgangText, arch, art, (long)groesseWert, hash.ToArray());
        return new GelesenesManifest(manifest, signierterTeil, signaturen);
    }

    private static bool TryUtf8(ReadOnlySpan<byte> bytes, out string text)
    {
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            return true;
        }
        catch (ArgumentException)
        {
            text = "";
            return false;
        }
    }

    private static void SchreibeFeld(Stream ziel, ReadOnlySpan<byte> inhalt)
    {
        Span<byte> laenge = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(laenge, inhalt.Length);
        ziel.Write(laenge);
        ziel.Write(inhalt);
    }

    private static bool LeseFeld(ref ReadOnlyMemory<byte> rest, int maxLaenge, out ReadOnlyMemory<byte> inhalt)
    {
        inhalt = default;
        if (rest.Length < sizeof(int))
        {
            return false;
        }
        var laenge = BinaryPrimitives.ReadInt32BigEndian(rest.Span);
        if (laenge < 0 || laenge > maxLaenge || rest.Length - sizeof(int) < laenge)
        {
            return false;
        }
        inhalt = rest.Slice(sizeof(int), laenge);
        rest = rest[(sizeof(int) + laenge)..];
        return true;
    }
}

/// <param name="SignierterTeil">Die Original-Bytes, über die die Signaturen laufen.</param>
public sealed record GelesenesManifest(UpdateManifest Manifest, ReadOnlyMemory<byte> SignierterTeil, IReadOnlyList<ManifestSignatur> Signaturen);
