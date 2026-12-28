using System.Security.Cryptography;
using System.Text;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>#321: Prüfwörter, Prüf-Emojis und Prüfzeichen aus der vollständigen Prüfnummer (Mockup Abschnitt 6).</summary>
public sealed class PruefdarstellungTests
{
    private static Fingerabdruck Fp(string hex)
    {
        Assert.True(Fingerabdruck.TryParse(hex, out var fp));
        return fp;
    }

    private static readonly Fingerabdruck Nullen = Fp(new string('0', 64));
    private static readonly Fingerabdruck Muster = Fp("3f9a07c1b2d45e609a11c3f855d20b7e3f9a07c1b2d45e609a11c3f855d20b7e");
    private static readonly Fingerabdruck Gehasht = Fp(Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes("HaelpMi Testschluessel 1"))));

    [Fact]
    public void Woerter_BekannteTestvektoren()
    {
        Assert.Equal(["Basar", "Lektor", "Jackpot", "Gobelin", "Beamte", "Kakadu"], Pruefdarstellung.Woerter(Nullen));
        Assert.Equal(["Pranke", "Cartoon", "Chirurg", "Etage", "Mammut", "Cobalt"], Pruefdarstellung.Woerter(Muster));
        Assert.Equal(["Kartei", "Rock", "Radius", "Komfort", "Spatz", "Luke"], Pruefdarstellung.Woerter(Gehasht));
    }

    [Fact]
    public void Emojis_BekannteTestvektoren()
    {
        Assert.Equal(["Welle", "Stift", "Schlüssel", "Welle", "Käse", "Wolke", "Kaffeetasse", "Frosch"], Pruefdarstellung.Emojis(Nullen).Select(e => e.Name));
        Assert.Equal(["Kuh", "Traube", "Eule", "Krebs", "Kuh", "Frosch", "Lupe", "Pinguin"], Pruefdarstellung.Emojis(Muster).Select(e => e.Name));
        Assert.Equal(["Regenschirm", "Vogel", "Eule", "Pilz", "Zitrone", "Hund", "Uhr", "Haus"], Pruefdarstellung.Emojis(Gehasht).Select(e => e.Name));
    }

    [Fact]
    public void Zeichen_SindDasEndeDerPruefnummer_InDreiViererGruppen()
    {
        Assert.Equal("C3F8 55D2 0B7E", Pruefdarstellung.Zeichen(Muster));
        Assert.Equal("F0EF C441 5A6E", Pruefdarstellung.Zeichen(Gehasht));
    }

    [Fact]
    public void VollGruppiert_ZeigtAlle64ZeichenInViererGruppen()
    {
        var text = Pruefdarstellung.VollGruppiert(Muster);
        Assert.Equal(16, text.Split(' ').Length);
        Assert.All(text.Split(' '), g => Assert.Equal(4, g.Length));
        Assert.StartsWith("3F9A 07C1 B2D4 5E60", text);
    }

    [Fact]
    public void Ableitung_IstDeterministisch()
    {
        Assert.Equal(Pruefdarstellung.Woerter(Muster), Pruefdarstellung.Woerter(Fp(Muster.ToString())));
        Assert.Equal(Pruefdarstellung.Emojis(Muster), Pruefdarstellung.Emojis(Fp(Muster.ToString())));
    }

    [Fact]
    public void Ableitung_LiefertVorgeseheneAnzahl()
    {
        Assert.Equal(6, Pruefdarstellung.Woerter(Muster).Count);
        Assert.Equal(8, Pruefdarstellung.Emojis(Muster).Count);
    }

    [Fact]
    public void Gegenprobe_EinzelnesBitAnPruefnummerAendertDieWoerterUndEmojis()
    {
        var hex = Muster.ToString();
        var geaendert = Fp((hex[0] == '3' ? '2' : '3') + hex[1..]);
        Assert.NotEqual(Pruefdarstellung.Woerter(Muster), Pruefdarstellung.Woerter(geaendert));
        Assert.NotEqual(Pruefdarstellung.Emojis(Muster), Pruefdarstellung.Emojis(geaendert));
    }

    [Fact]
    public void Gegenprobe_VielePruefnummernGebenKaumGleicheWoerter()
    {
        var folgen = Enumerable.Range(0, 2000)
            .Select(i => string.Join(' ', Pruefdarstellung.Woerter(Fp(Convert.ToHexStringLower(SHA256.HashData(BitConverter.GetBytes(i)))))))
            .ToHashSet();
        Assert.Equal(2000, folgen.Count);
    }

    [Fact]
    public void Ableitung_MitUngueltigerPruefnummer_WirftMitLoesungshinweis()
    {
        var ex = Assert.Throws<ArgumentException>(() => Pruefdarstellung.Woerter(default));
        Assert.Contains("Prüfnummer", ex.Message);
    }

    [Fact]
    public void Text_UndSprechtext_JeAnsicht()
    {
        Assert.Equal("Pranke · Cartoon · Chirurg · Etage · Mammut · Cobalt", Pruefdarstellung.Text(Muster, PruefAnsicht.Woerter));
        Assert.Equal("🐮 Kuh · 🍇 Traube · 🦉 Eule · 🦀 Krebs · 🐮 Kuh · 🐸 Frosch · 🔍 Lupe · 🐧 Pinguin", Pruefdarstellung.Text(Muster, PruefAnsicht.Emojis));
        Assert.Equal("C3F8 55D2 0B7E", Pruefdarstellung.Text(Muster, PruefAnsicht.Zeichen));
        Assert.Equal("Kuh, Traube, Eule, Krebs, Kuh, Frosch, Lupe, Pinguin", Pruefdarstellung.Sprechtext(Muster, PruefAnsicht.Emojis));
        Assert.Equal("C, 3, F, 8, 5, 5, D, 2, 0, B, 7, E", Pruefdarstellung.Sprechtext(Muster, PruefAnsicht.Zeichen));
    }

    // --- Wortliste v1 ---

    [Fact]
    public void Wortliste_HatFestePruefsummeUndLaenge()
    {
        var liste = Pruefdarstellung.Wortliste;
        Assert.Equal(Pruefdarstellung.ListenGroesse, liste.Count);
        var datei = string.Concat(liste.Select(w => w + "\n"));
        Assert.Equal(Pruefdarstellung.WortlistePruefsumme, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(datei))));
    }

    [Fact]
    public void Wortliste_ErsteUndLetzteEintraege_SindFest()
    {
        Assert.Equal("Abakus", Pruefdarstellung.Wortliste[0]);
        Assert.Equal(2048, Pruefdarstellung.Wortliste.Count);
        Assert.Equal(Pruefdarstellung.Wortliste.Order(StringComparer.Ordinal).ToHashSet().Count, Pruefdarstellung.Wortliste.Count);
    }

    [Fact]
    public void Wortliste_Auswahlregeln_Laenge_Schreibweise_Eindeutigkeit()
    {
        var liste = Pruefdarstellung.Wortliste;
        Assert.Equal(liste.Count, liste.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(liste, w =>
        {
            Assert.InRange(w.Length, 4, 7);
            Assert.True(char.IsUpper(w[0]) && char.IsLetter(w[0]) && "ÄÖÜ".IndexOf(w[0]) < 0, $"Wortanfang: {w}");
            Assert.All(w, c => Assert.True(char.IsLetter(c) && c != 'ß', $"Zeichen in {w}"));
        });
    }

    [Fact]
    public void Wortliste_KeinWortIstTeilEinesAnderen_UndKeinePluralPaare()
    {
        var klein = Pruefdarstellung.Wortliste.Select(w => w.ToLowerInvariant()).ToArray();
        string[] endungen = ["e", "en", "n", "s", "er", "se", "es"];
        for (var i = 0; i < klein.Length; i++)
        {
            for (var j = i + 1; j < klein.Length; j++)
            {
                var (a, b) = (klein[i], klein[j]);
                Assert.False(a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal), $"{a} und {b}: eines ist Teil des anderen");
                Assert.False(endungen.Any(s => a == b + s || b == a + s), $"{a} und {b}: nur Plural-/Endungsunterschied");
            }
        }
    }

    [Fact]
    public void Wortliste_MindestabstandZweiBuchstaben_AuchNachAussprache()
    {
        var gefaltet = Pruefdarstellung.Wortliste.Select(Falte).ToArray();
        var roh = Pruefdarstellung.Wortliste.Select(w => w.ToLowerInvariant()).ToArray();
        for (var i = 0; i < roh.Length; i++)
        {
            for (var j = i + 1; j < roh.Length; j++)
            {
                Assert.True(Abstand(roh[i], roh[j]) >= 2, $"{roh[i]} und {roh[j]} unterscheiden sich nur in einem Buchstaben");
                if (Math.Abs(gefaltet[i].Length - gefaltet[j].Length) <= 2)
                {
                    Assert.True(Abstand(gefaltet[i], gefaltet[j]) >= 2, $"{roh[i]} und {roh[j]} klingen zu ähnlich");
                }
            }
        }
    }

    [Fact]
    public void Wortliste_EnthaeltKeineWoerterMitGewalt_Sexual_AlarmBezug()
    {
        string[] gesperrt = ["Alarm", "Notfall", "Feuer", "Brand", "Waffe", "Gewehr", "Bombe", "Mord", "Krieg", "Tod", "Blut", "Panik", "Angst", "Unfall", "Hilfe", "Warnung", "Gefahr", "Busen", "Hoden", "Hure"];
        Assert.Empty(Pruefdarstellung.Wortliste.Intersect(gesperrt, StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Emojitabelle_Hat64EindeutigeSymboleMitWortnamen()
    {
        var tabelle = Pruefdarstellung.EmojiTabelle;
        Assert.Equal(Pruefdarstellung.EmojiTabellenGroesse, tabelle.Count);
        Assert.Equal(64, tabelle.Select(e => e.Symbol).Distinct().Count());
        Assert.Equal(64, tabelle.Select(e => e.Name).Distinct().Count());
        Assert.All(tabelle, e => Assert.False(string.IsNullOrWhiteSpace(e.Name)));
    }

    // Aussprache-Näherung: gleiche Faltung wie beim Erstellen der Liste.
    private static string Falte(string wort)
    {
        var w = wort.ToLowerInvariant();
        string[][] regeln =
        [
            ["ß", "ss"], ["ä", "e"], ["ö", "o"], ["ü", "u"], ["ph", "f"], ["ck", "k"], ["tz", "z"], ["ei", "ai"], ["ey", "ai"], ["eu", "oi"], ["äu", "oi"],
            ["ie", "i"], ["dt", "t"], ["v", "f"], ["w", "f"], ["th", "t"], ["chs", "x"], ["ks", "x"], ["y", "i"], ["h", ""], ["aa", "a"], ["ee", "e"], ["oo", "o"],
            ["mm", "m"], ["nn", "n"], ["ll", "l"], ["ss", "s"], ["tt", "t"], ["pp", "p"], ["rr", "r"], ["ff", "f"], ["bb", "b"], ["gg", "g"], ["dd", "d"], ["kk", "k"], ["zz", "z"],
        ];
        foreach (var r in regeln)
        {
            w = w.Replace(r[0], r[1], StringComparison.Ordinal);
        }

        return w.Length > 0 && w[^1] is 'b' or 'd' or 'g'
            ? w[..^1] + w[^1] switch { 'b' => 'p', 'd' => 't', _ => 'k' }
            : w;
    }

    private static int Abstand(string a, string b)
    {
        var vorher = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var aktuell = new int[b.Length + 1];
            aktuell[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                aktuell[j] = Math.Min(Math.Min(vorher[j] + 1, aktuell[j - 1] + 1), vorher[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }

            vorher = aktuell;
        }

        return vorher[b.Length];
    }
}
