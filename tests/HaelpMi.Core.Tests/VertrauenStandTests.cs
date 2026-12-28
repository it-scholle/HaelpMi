using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Replay: Ein alter, echt signierter Stand darf nie einen neueren ersetzen.</summary>
public class VertrauenStandTests
{
    private static readonly DateTimeOffset Mittag = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid KleineId = Guid.ParseExact("00000000-0000-0000-0000-000000000001", "D");
    private static readonly Guid GrosseId = Guid.ParseExact("f0000000-0000-0000-0000-000000000000", "D");

    private readonly Vertrauensliste _epoche2 = new VertrauenTestUmgebung().Liste(epoche: 2);

    private static KonfigurationsStand Konfiguration(long epoche, long zaehler, DateTimeOffset? zeit = null, Guid? id = null) =>
        new(epoche, zaehler, zeit ?? Mittag, id ?? KleineId);

    [Fact]
    public void Konfiguration_NurEinHoehererStandGilt()
    {
        var bekannt = Konfiguration(1, 10);
        Ablehnungsgrund? Pruefe(KonfigurationsStand neu) => neu.PruefeUebernahme(bekannt, _epoche2);

        Assert.Null(Konfiguration(1, 1).PruefeUebernahme(null, _epoche2));
        Assert.Null(Pruefe(Konfiguration(1, 11, Mittag.AddYears(-20))));
        Assert.Equal(Ablehnungsgrund.Veraltet, Pruefe(Konfiguration(1, 9, Mittag.AddYears(20))));
        Assert.Equal(Ablehnungsgrund.Veraltet, Pruefe(bekannt));
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Pruefe(Konfiguration(1, 0)));
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Pruefe(Konfiguration(0, 99)));
    }

    [Fact]
    public void Konfiguration_GleichstandEntscheidenZeitpunktUndGeraeteId_AufAllenGeraetenGleich()
    {
        var a = Konfiguration(1, 10, Mittag, GrosseId);
        var spaeter = Konfiguration(1, 10, Mittag.AddSeconds(1), KleineId);
        var b = Konfiguration(1, 10, Mittag, KleineId);

        Assert.Null(spaeter.PruefeUebernahme(a, _epoche2));
        Assert.Equal(Ablehnungsgrund.Veraltet, a.PruefeUebernahme(spaeter, _epoche2));
        Assert.Null(a.PruefeUebernahme(b, _epoche2));
        Assert.Equal(Ablehnungsgrund.Veraltet, b.PruefeUebernahme(a, _epoche2));
    }

    [Fact]
    public void Konfiguration_NeueEpocheUeberholtExtremHochgezaehltenStand()
    {
        var hochgezaehlt = Konfiguration(1, long.MaxValue);

        Assert.Null(Konfiguration(2, 1).PruefeUebernahme(hochgezaehlt, _epoche2));
        Assert.Equal(Ablehnungsgrund.EpocheZuHoch, Konfiguration(3, 1).PruefeUebernahme(hochgezaehlt, _epoche2));
    }

    [Fact]
    public void Freigabe_EpocheMussGenauStimmen()
    {
        Assert.Null(new FreigabeStand(2, 1, false).PruefeInstallation(null, _epoche2));
        Assert.Equal(Ablehnungsgrund.EpocheZuHoch, new FreigabeStand(3, 1, false).PruefeInstallation(null, _epoche2));
        Assert.Equal(Ablehnungsgrund.EpocheVeraltet, new FreigabeStand(1, long.MaxValue, false).PruefeInstallation(null, _epoche2));
        Assert.Null(new FreigabeStand(2, 1, false).PruefeInstallation(new FreigabeStand(1, long.MaxValue, true), _epoche2));
    }

    [Fact]
    public void Freigabe_GleicheNummerNochEinmalJa_NiedrigereNie()
    {
        var hoechster = new FreigabeStand(2, 5, false);

        Assert.Null(new FreigabeStand(2, 5, false).PruefeInstallation(hoechster, _epoche2));
        Assert.Null(new FreigabeStand(2, 6, false).PruefeInstallation(hoechster, _epoche2));
        Assert.Equal(Ablehnungsgrund.Veraltet, new FreigabeStand(2, 4, false).PruefeInstallation(hoechster, _epoche2));
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, new FreigabeStand(2, 0, false).PruefeInstallation(null, _epoche2));
    }

    [Fact]
    public void Freigabe_BeiGleichstandGewinntGestoppt()
    {
        var frei = new FreigabeStand(2, 5, false);
        var gestoppt = new FreigabeStand(2, 5, true);

        Assert.Null(gestoppt.PruefeUebernahme(frei, _epoche2));
        Assert.Equal(Ablehnungsgrund.Gestoppt, gestoppt.PruefeInstallation(frei, _epoche2));
        Assert.Equal(Ablehnungsgrund.Veraltet, frei.PruefeInstallation(gestoppt, _epoche2));
        Assert.Null(new FreigabeStand(2, 6, false).PruefeInstallation(gestoppt, _epoche2));
    }
}
