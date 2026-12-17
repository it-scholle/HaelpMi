using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public sealed class InnoVersionPruefungTests
{
    [Theory]
    [InlineData("7.1.1.0", "7.1.1")]
    [InlineData("7.1.1", "7.1.1")]
    [InlineData("7.0.2-beta", "7.0.2")]
    [InlineData("7.1", "7.1.0")]
    public void Normalisieren_kuerzt_auf_drei_Teile(string roh, string erwartet) =>
        Assert.Equal(erwartet, InnoVersionPruefung.Normalisieren(roh));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("7")]
    public void Normalisieren_liefert_bei_Unlesbarem_null(string? roh) =>
        Assert.Null(InnoVersionPruefung.Normalisieren(roh));

    [Fact]
    public void Getestete_Version_wird_akzeptiert() =>
        Assert.Equal(InnoVersionPruefung.Ergebnis.Getestet, InnoVersionPruefung.Pruefen("7.1.1"));

    [Theory]
    [InlineData("7.0.2")]
    [InlineData("6.7.1")]
    [InlineData("7.2.0")]
    public void Andere_Version_ist_nicht_getestet(string version)
    {
        Assert.Equal(InnoVersionPruefung.Ergebnis.NichtGetestet, InnoVersionPruefung.Pruefen(version));
        var meldung = InnoVersionPruefung.Meldung(version);
        Assert.Contains(version, meldung);
        Assert.Contains("7.1.1", meldung);
    }

    [Fact]
    public void Unbekannte_Version_wird_gemeldet() =>
        Assert.Equal(InnoVersionPruefung.Ergebnis.Unbekannt, InnoVersionPruefung.Pruefen(null));
}
