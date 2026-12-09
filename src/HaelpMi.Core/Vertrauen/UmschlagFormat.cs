using System.Buffers.Binary;

namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Byteformat des signierten Umschlags. Jedes Feld steht als Länge (4 Byte, Big Endian) und Inhalt, in fester
/// Reihenfolge: Kennung, Art, Formatversion, Kundengruppe, Inhalt, Ausweis, Zwischenstelle, Signatur.
/// Signiert sind die Original-Bytes aller Felder vor der Signatur samt Längen, also auch der Ausweis: Sonst könnte ein
/// Inhaber des Beitrittsschlüssels einer echten Nachricht einen anderen Absender geben.
/// Beschreibung: docs/wissen/vertrauenskern.md.
/// </summary>
internal sealed record UmschlagFormat(
    ushort Art,
    ushort Formatversion,
    Guid Kundengruppe,
    ReadOnlyMemory<byte> Inhalt,
    Ausweis? Ausweis,
    ReadOnlyMemory<byte> Signatur,
    ReadOnlyMemory<byte> SignierteBytes)
{
    public const ushort AktuelleFormatversion = 1;
    public const int SignaturLaenge = 64;

    private const int FeldAnzahl = 8;
    private const int GuidLaenge = 16;

    private static ReadOnlySpan<byte> Kennung => "HaelpMi.Umschlag"u8;

    /// <summary>Größter Inhalt je Art. Teil des Formats: Ein kleinerer Wert würde ältere Dateien unlesbar machen.</summary>
    public static int MaxInhalt(UmschlagArt art) => art switch
    {
        UmschlagArt.Konfiguration => 1024 * 1024,
        UmschlagArt.Vertrauensliste => 256 * 1024,
        UmschlagArt.Freigabe => 64 * 1024,
        UmschlagArt.Aktualitaetsantwort or UmschlagArt.Updatemeldung or UmschlagArt.Abmeldung => 8 * 1024,
        _ => throw new ArgumentOutOfRangeException(nameof(art), art, "Unbekannte Umschlagart."),
    };

    public static int MaxGesamt(UmschlagArt art) =>
        FeldAnzahl * sizeof(int) + Kennung.Length + 2 * sizeof(ushort) + GuidLaenge
        + MaxInhalt(art) + 2 * Vertrauen.Ausweis.MaxZertifikat + SignaturLaenge;

    public static byte[] SchreibeSigniertenTeil(UmschlagArt art, Guid kundengruppe, ReadOnlySpan<byte> inhalt, Ausweis? ausweis)
    {
        using var ziel = new MemoryStream();
        Span<byte> zahl = stackalloc byte[sizeof(ushort)];
        Span<byte> gruppe = stackalloc byte[GuidLaenge];

        SchreibeFeld(ziel, Kennung);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, (ushort)art);
        SchreibeFeld(ziel, zahl);
        BinaryPrimitives.WriteUInt16BigEndian(zahl, AktuelleFormatversion);
        SchreibeFeld(ziel, zahl);
        kundengruppe.TryWriteBytes(gruppe, bigEndian: true, out _);
        SchreibeFeld(ziel, gruppe);
        SchreibeFeld(ziel, inhalt);
        SchreibeFeld(ziel, ausweis is null ? [] : ausweis.Geraet.Span);
        SchreibeFeld(ziel, ausweis is null ? [] : ausweis.Zwischenstelle.Span);
        return ziel.ToArray();
    }

    public static byte[] Schreibe(ReadOnlySpan<byte> signierterTeil, ReadOnlySpan<byte> signatur)
    {
        using var ziel = new MemoryStream();
        ziel.Write(signierterTeil);
        SchreibeFeld(ziel, signatur);
        return ziel.ToArray();
    }

    /// <summary>Zerlegt nur den Rahmen; der Inhalt wird dabei nicht angesehen.</summary>
    /// <returns><c>null</c> bei beschädigtem, abgeschnittenem oder verlängertem Umschlag.</returns>
    public static UmschlagFormat? Lese(ReadOnlyMemory<byte> bytes, int maxInhalt)
    {
        var rest = bytes;
        if (!LeseFeld(ref rest, Kennung.Length, out var kennung) || !kennung.Span.SequenceEqual(Kennung)
            || !LeseFeld(ref rest, sizeof(ushort), out var art) || art.Length != sizeof(ushort)
            || !LeseFeld(ref rest, sizeof(ushort), out var version) || version.Length != sizeof(ushort)
            || !LeseFeld(ref rest, GuidLaenge, out var gruppe) || gruppe.Length != GuidLaenge
            || !LeseFeld(ref rest, maxInhalt, out var inhalt)
            || !LeseFeld(ref rest, Vertrauen.Ausweis.MaxZertifikat, out var geraet)
            || !LeseFeld(ref rest, Vertrauen.Ausweis.MaxZertifikat, out var zwischenstelle)
            || geraet.IsEmpty != zwischenstelle.IsEmpty)
        {
            return null;
        }

        var signiert = bytes[..(bytes.Length - rest.Length)];
        if (!LeseFeld(ref rest, SignaturLaenge, out var signatur) || signatur.Length != SignaturLaenge || !rest.IsEmpty)
        {
            return null;
        }

        return new UmschlagFormat(
            BinaryPrimitives.ReadUInt16BigEndian(art.Span),
            BinaryPrimitives.ReadUInt16BigEndian(version.Span),
            new Guid(gruppe.Span, bigEndian: true),
            inhalt,
            geraet.IsEmpty ? null : new Ausweis(geraet, zwischenstelle),
            signatur,
            signiert);
    }

    private static void SchreibeFeld(MemoryStream ziel, ReadOnlySpan<byte> feld)
    {
        Span<byte> laenge = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(laenge, feld.Length);
        ziel.Write(laenge);
        ziel.Write(feld);
    }

    private static bool LeseFeld(ref ReadOnlyMemory<byte> rest, int max, out ReadOnlyMemory<byte> feld)
    {
        feld = default;
        if (rest.Length < sizeof(int))
        {
            return false;
        }

        var laenge = BinaryPrimitives.ReadInt32BigEndian(rest.Span);
        if (laenge < 0 || laenge > max || laenge > rest.Length - sizeof(int))
        {
            return false;
        }

        feld = rest.Slice(sizeof(int), laenge);
        rest = rest[(sizeof(int) + laenge)..];
        return true;
    }
}
