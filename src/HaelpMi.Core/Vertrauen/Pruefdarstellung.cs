using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Ein Prüf-Emoji mit dem festen Wortnamen, der für Screenreader und am Telefon vorgelesen wird.</summary>
public readonly record struct PruefEmoji(string Symbol, string Name);

/// <summary>Die drei Darstellungen, in denen ein Admin zwei Prüfnummern vergleicht.</summary>
public enum PruefAnsicht
{
    Woerter,
    Emojis,
    Zeichen,
}

/// <summary>
/// Leitet aus der vollständigen Prüfnummer (<see cref="Fingerabdruck"/>) kurze, sprechbare Prüfwörter und Prüf-Emojis ab.
/// Die Ableitung ist deterministisch und wird nie gespeichert. Die Versionskennung (v1) steckt im Hash; eine geänderte Liste
/// bekommt eine neue Kennung, v1 bleibt unverändert, solange Geräte dieser Version im Umlauf sind.
/// </summary>
public static class Pruefdarstellung
{
    public const string KennungWoerter = "HaelpMi-Pruefwoerter-v1";
    public const string KennungEmojis = "HaelpMi-Pruefemojis-v1";
    public const int AnzahlWoerter = 6;
    public const int AnzahlEmojis = 8;
    public const int ListenGroesse = 2048;
    public const int EmojiTabellenGroesse = 64;

    /// <summary>SHA-256 der Wortliste v1 (Datei <c>Pruefwoerter.v1.txt</c>, UTF-8, LF); schützt vor stillen Änderungen der Liste.</summary>
    public const string WortlistePruefsumme = "5f9d82484f0da8eabd748aee440d3c724b14baeaafdb7fa220fe942c670df796";

    private const string WortlistenRessource = "HaelpMi.Core.Vertrauen.Pruefwoerter.v1.txt";

    private static readonly Lazy<string[]> WortListe = new(LadeWortliste);

    /// <summary>Die Wortliste v1; Index = Zeilennummer − 1.</summary>
    public static IReadOnlyList<string> Wortliste => WortListe.Value;

    /// <summary>Die Emoji-Tabelle v1; Reihenfolge von links nach rechts, oben nach unten.</summary>
    public static IReadOnlyList<PruefEmoji> EmojiTabelle { get; } = new PruefEmoji[]
    {
        new("🐶", "Hund"), new("🐱", "Katze"), new("🐟", "Fisch"), new("🐦", "Vogel"), new("🐴", "Pferd"), new("🐮", "Kuh"), new("🦋", "Schmetterling"), new("🐝", "Biene"),
        new("🐢", "Schildkröte"), new("🐸", "Frosch"), new("🦉", "Eule"), new("🐧", "Pinguin"), new("🐘", "Elefant"), new("🐌", "Schnecke"), new("🦀", "Krebs"), new("🦔", "Igel"),
        new("🌳", "Baum"), new("🌸", "Blume"), new("🌵", "Kaktus"), new("🍄", "Pilz"), new("☀️", "Sonne"), new("🌙", "Mond"), new("⭐", "Stern"), new("☁️", "Wolke"),
        new("☂️", "Regenschirm"), new("❄️", "Schneeflocke"), new("🔥", "Flamme"), new("💧", "Tropfen"), new("⚡", "Blitz"), new("🌈", "Regenbogen"), new("⛰️", "Berg"), new("🌊", "Welle"),
        new("🍎", "Apfel"), new("🍌", "Banane"), new("🍒", "Kirsche"), new("🍋", "Zitrone"), new("🥕", "Karotte"), new("🍞", "Brot"), new("🧀", "Käse"), new("🍰", "Kuchen"),
        new("☕", "Kaffeetasse"), new("🍇", "Traube"), new("🏠", "Haus"), new("🚗", "Auto"), new("🚲", "Fahrrad"), new("🚢", "Schiff"), new("✈️", "Flugzeug"), new("🚆", "Zug"),
        new("🚀", "Rakete"), new("⚓", "Anker"), new("🔔", "Glocke"), new("🔑", "Schlüssel"), new("⏰", "Uhr"), new("📖", "Buch"), new("✏️", "Stift"), new("✂️", "Schere"),
        new("🔨", "Hammer"), new("🔍", "Lupe"), new("💡", "Lampe"), new("🎸", "Gitarre"), new("🎈", "Ballon"), new("🎁", "Geschenk"), new("🚩", "Flagge"), new("📷", "Kamera"),
    };

    /// <summary>6 Wörter aus der Liste v1: die ersten 66 Bit des Hashs, je 11 Bit.</summary>
    public static IReadOnlyList<string> Woerter(Fingerabdruck fingerabdruck)
    {
        var hash = Hash(KennungWoerter, fingerabdruck);
        var liste = Wortliste;
        return Enumerable.Range(0, AnzahlWoerter).Select(i => liste[Bits(hash, i * 11, 11)]).ToArray();
    }

    /// <summary>8 Symbole aus der Tabelle v1: die ersten 48 Bit des Hashs, je 6 Bit.</summary>
    public static IReadOnlyList<PruefEmoji> Emojis(Fingerabdruck fingerabdruck)
    {
        var hash = Hash(KennungEmojis, fingerabdruck);
        return Enumerable.Range(0, AnzahlEmojis).Select(i => EmojiTabelle[Bits(hash, i * 6, 6)]).ToArray();
    }

    /// <summary>Das Ende der vollständigen Prüfnummer: 12 Zeichen in drei Vierergruppen, groß geschrieben (z. B. <c>9A11 C3F8 55D2</c>).</summary>
    public static string Zeichen(Fingerabdruck fingerabdruck)
    {
        var hex = Voll(fingerabdruck).ToUpperInvariant();
        var ende = hex[^12..];
        return string.Join(' ', Enumerable.Range(0, 3).Select(i => ende.Substring(i * 4, 4)));
    }

    /// <summary>Die vollständige Prüfnummer in Vierergruppen, groß geschrieben (<c>3F9A 07C1 B2D4 …</c>); für „Technische Details“.</summary>
    public static string VollGruppiert(Fingerabdruck fingerabdruck)
    {
        var hex = Voll(fingerabdruck).ToUpperInvariant();
        return string.Join(' ', Enumerable.Range(0, hex.Length / 4).Select(i => hex.Substring(i * 4, 4)));
    }

    /// <summary>
    /// Der Anzeigetext der gewählten Ansicht. Wörter getrennt durch „ · “; Emojis mit Wortnamen darunter bzw. dahinter
    /// (<see cref="PruefEmoji.Name"/>), hier als „Symbol Name“ durch „ · “ getrennt.
    /// </summary>
    public static string Text(Fingerabdruck fingerabdruck, PruefAnsicht ansicht) => ansicht switch
    {
        PruefAnsicht.Emojis => string.Join(" · ", Emojis(fingerabdruck).Select(e => $"{e.Symbol} {e.Name}")),
        PruefAnsicht.Zeichen => Zeichen(fingerabdruck),
        _ => string.Join(" · ", Woerter(fingerabdruck)),
    };

    /// <summary>Der Satz, den ein Screenreader statt der Symbole liest.</summary>
    public static string Sprechtext(Fingerabdruck fingerabdruck, PruefAnsicht ansicht) => ansicht switch
    {
        PruefAnsicht.Emojis => string.Join(", ", Emojis(fingerabdruck).Select(e => e.Name)),
        PruefAnsicht.Zeichen => string.Join(", ", Zeichen(fingerabdruck).Replace(" ", string.Empty).Select(c => c.ToString())),
        _ => string.Join(", ", Woerter(fingerabdruck)),
    };

    private static string Voll(Fingerabdruck fingerabdruck)
    {
        var hex = fingerabdruck.ToString();
        if (hex.Length != 64)
        {
            throw new ArgumentException("Es liegt keine gültige Prüfnummer vor.", nameof(fingerabdruck));
        }

        return hex;
    }

    private static byte[] Hash(string kennung, Fingerabdruck fingerabdruck)
    {
        var bytes = Convert.FromHexString(Voll(fingerabdruck));
        var kennungBytes = Encoding.ASCII.GetBytes(kennung);
        var eingabe = new byte[kennungBytes.Length + 1 + bytes.Length];
        kennungBytes.CopyTo(eingabe, 0);
        eingabe[kennungBytes.Length] = 0;
        bytes.CopyTo(eingabe, kennungBytes.Length + 1);
        return SHA256.HashData(eingabe);
    }

    /// <summary>Liest <paramref name="anzahl"/> Bit ab Bitposition <paramref name="start"/>, höchstwertiges Bit zuerst.</summary>
    private static int Bits(byte[] daten, int start, int anzahl)
    {
        var wert = 0;
        for (var i = 0; i < anzahl; i++)
        {
            var bit = start + i;
            wert = (wert << 1) | ((daten[bit / 8] >> (7 - bit % 8)) & 1);
        }

        return wert;
    }

    private static string[] LadeWortliste()
    {
        using var strom = Assembly.GetExecutingAssembly().GetManifestResourceStream(WortlistenRessource)
            ?? throw new InvalidOperationException("Die Wortliste der Prüfwörter fehlt in der Programmdatei. Bitte HälpMi neu installieren.");
        using var puffer = new MemoryStream();
        strom.CopyTo(puffer);
        var daten = puffer.ToArray();
        if (!Convert.ToHexStringLower(SHA256.HashData(daten)).Equals(WortlistePruefsumme, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Die Wortliste der Prüfwörter wurde verändert. Bitte HälpMi neu installieren.");
        }

        var woerter = Encoding.UTF8.GetString(daten).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (woerter.Length != ListenGroesse)
        {
            throw new InvalidOperationException("Die Wortliste der Prüfwörter hat nicht die erwartete Länge. Bitte HälpMi neu installieren.");
        }

        return woerter;
    }
}
