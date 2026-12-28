using HaelpMi.InstallCreator.Updates;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Updates;

public sealed class UpdatePaketEingabenTests
{
    [Theory]
    [InlineData("1.0.3")]
    [InlineData(" 0.48.67 ")]
    public void Dreiteilige_Version_wird_akzeptiert(string version) => Assert.Null(UpdatePaketEingaben.VersionPruefen(version));

    [Theory]
    [InlineData("")]
    [InlineData("1.0")]
    [InlineData("1.0.3.4")]
    [InlineData("v1.0.3")]
    [InlineData("1.0.x")]
    public void Falsche_Version_nennt_den_Weg(string version) => Assert.Contains("HAUPT.NEBEN.FIX", UpdatePaketEingaben.VersionPruefen(version));

    [Fact]
    public void Leere_Ausgangsversion_ist_Pflicht() => Assert.Contains("eintragen", UpdatePaketEingaben.AusgangsversionPruefen("  "));

    [Theory]
    [InlineData("1.0")]
    [InlineData("abc")]
    public void Falsche_Ausgangsversion_wird_abgelehnt(string text) => Assert.NotNull(UpdatePaketEingaben.AusgangsversionPruefen(text));

    [Fact]
    public void Gueltige_Ausgangsversion_wird_akzeptiert() => Assert.Null(UpdatePaketEingaben.AusgangsversionPruefen("1.0.0"));

    [Fact]
    public void Version_muss_zur_Programmversion_passen()
    {
        Assert.Null(UpdatePaketEingaben.MitProgrammversionPruefen("1.0.3", "1.0.3"));
        Assert.Contains("1.0.3", UpdatePaketEingaben.MitProgrammversionPruefen("1.0.4", "1.0.3"));
    }

    [Fact]
    public void Ausgangsversion_ueber_der_Version_wird_abgelehnt()
    {
        Assert.NotNull(UpdatePaketEingaben.AusgangsversionGroesserAlsVersion("1.0.3", "1.0.4"));
        Assert.Null(UpdatePaketEingaben.AusgangsversionGroesserAlsVersion("1.0.3", "1.0.3"));
    }
}
