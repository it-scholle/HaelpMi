using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>#321: Texte der Prüfanzeige und des Info-Fensters; der Screenreader liest Wörter und Namen, nie nur Symbole.</summary>
public sealed class PruefanzeigeTexteTests
{
    private static Fingerabdruck Fp()
    {
        Assert.True(Fingerabdruck.TryParse(new string('3', 64), out var fp));
        return fp;
    }

    [Theory]
    [InlineData(PruefAnsicht.Woerter, "Wörter")]
    [InlineData(PruefAnsicht.Emojis, "Emojis")]
    [InlineData(PruefAnsicht.Zeichen, "Zeichen")]
    public void Umschalter_HatDieBeschriftungenDesMockups(PruefAnsicht ansicht, string text) =>
        Assert.Equal(text, PruefanzeigeTexte.Beschriftung(ansicht));

    [Fact]
    public void Lesename_NenntDieWoerterAusgeschrieben_BeiEmojisDieNamen()
    {
        var woerter = PruefanzeigeTexte.Lesename(Fp(), PruefAnsicht.Woerter);
        Assert.StartsWith("Prüfwörter: ", woerter);
        Assert.Contains(Pruefdarstellung.Woerter(Fp())[0], woerter);

        var emojis = PruefanzeigeTexte.Lesename(Fp(), PruefAnsicht.Emojis);
        Assert.Contains(Pruefdarstellung.Emojis(Fp())[0].Name, emojis);
        Assert.DoesNotContain(Pruefdarstellung.Emojis(Fp())[0].Symbol, emojis);
    }

    [Fact]
    public void VerifizierenOhneAusweis_NenntDenAlarmUndEinenWeg()
    {
        Assert.StartsWith("Für diesen PC gibt es noch keine Codes.", FreigabeTexte.VerifizierenOhneAusweis);
        Assert.Contains("Der Alarm funktioniert unverändert", FreigabeTexte.VerifizierenOhneAusweis);
        Assert.Contains("Ihre IT", FreigabeTexte.VerifizierenOhneAusweis);
    }
}
