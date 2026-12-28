using System.IO.Compression;
using System.Text;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.UpdateDistribution;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateVerteilung;

/// <summary>Laufzeit und Fehlerzahl dieses PCs vor „Für alle PCs freigeben“: lokal berechnet, nur ein Hinweis.</summary>
public sealed class EigenerPcLaufzeitTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private readonly string _folder = Directory.CreateTempSubdirectory("hm-fehlerzaehler-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static UpdateResult Success(string version = "1.0.1") => new(version, true, "OK", Start);

    [Fact]
    public void MindestlaufzeitStehtAlsKonstanteAufDreissigMinuten() =>
        Assert.Equal(TimeSpan.FromMinutes(30), OwnPcRunStatus.MinimumRuntime);

    [Fact]
    public void ZuKurzeLaufzeit_RaetZurVorsicht_UndZeigtDieLaufzeit()
    {
        var status = OwnPcRunStatus.Build("1.0.1", Success(), Start.AddMinutes(12), _ => 0);

        Assert.Equal(TimeSpan.FromMinutes(12), status.Runtime);
        Assert.Equal(Start, status.RunningSince);
        Assert.False(status.MinimumReached);
        Assert.True(status.ShouldWarn);
    }

    [Fact]
    public void GenauDieMindestlaufzeit_ReichtUndOhneFehlerKeinHinweis()
    {
        var status = OwnPcRunStatus.Build("1.0.1", Success(), Start.AddMinutes(30), _ => 0);

        Assert.True(status.MinimumReached);
        Assert.False(status.ShouldWarn);
    }

    [Fact]
    public void EineMinuteVorDerMindestlaufzeit_ReichtNicht() =>
        Assert.False(OwnPcRunStatus.Build("1.0.1", Success(), Start.AddMinutes(29), _ => 0).MinimumReached);

    [Fact]
    public void FehlerSeitDemStart_WarnenAuchBeiLangerLaufzeit()
    {
        DateTimeOffset? since = null;
        var status = OwnPcRunStatus.Build("1.0.1", Success(), Start.AddHours(5), s => { since = s; return 2; });

        Assert.Equal(2, status.ErrorCount);
        Assert.Equal(Start, since);
        Assert.True(status.MinimumReached);
        Assert.True(status.ShouldWarn);
    }

    [Fact]
    public void EinstellbareMindestlaufzeit_GiltStattDerKonstante() =>
        Assert.True(OwnPcRunStatus.Build("1.0.1", Success(), Start.AddMinutes(5), _ => 0, TimeSpan.FromMinutes(5)).MinimumReached);

    [Theory]
    [InlineData(false, "1.0.1")]
    [InlineData(true, "1.0.0")]
    public void FremdesOderFehlgeschlagenesErgebnis_GiltAlsUnbekannt(bool success, string version)
    {
        var status = OwnPcRunStatus.Build("1.0.1", new UpdateResult(version, success, "X", Start), Start.AddHours(3), _ => 9);

        Assert.Null(status.Runtime);
        Assert.Null(status.RunningSince);
        Assert.Equal(0, status.ErrorCount);
        Assert.False(status.MinimumReached);
        Assert.True(status.ShouldWarn);
    }

    [Fact]
    public void KeinErgebnis_GiltAlsUnbekannt() =>
        Assert.True(OwnPcRunStatus.Build("1.0.1", null, Start.AddHours(3), _ => 0).ShouldWarn);

    [Fact]
    public void UhrVorDemErgebnis_ErgibtLaufzeitNull()
    {
        var status = OwnPcRunStatus.Build("1.0.1", Success(), Start.AddMinutes(-10), _ => 0);

        Assert.Equal(TimeSpan.Zero, status.Runtime);
        Assert.False(status.MinimumReached);
    }

    private static string Line(string level, DateTimeOffset time) =>
        $"{{\"zeit\":\"{time:yyyy-MM-dd'T'HH:mm:ss.fffzzz}\",\"stufe\":\"{level}\",\"prozess\":\"agent\",\"pid\":1,\"modul\":\"M\",\"meldung\":\"x\"}}";

    [Fact]
    public void Fehlerzaehler_ZaehltNurFehlerSeitDemZeitpunkt_UeberAlleProzesse()
    {
        File.WriteAllLines(Path.Combine(_folder, "agent.log"), [
            Line("FEHLER", Start.AddMinutes(-5)),
            Line("FEHLER", Start.AddMinutes(1)),
            Line("WARNUNG", Start.AddMinutes(2)),
            Line("INFO", Start.AddMinutes(3)),
            Line("FEHLER", Start.AddMinutes(4)),
        ]);
        File.WriteAllLines(Path.Combine(_folder, "config.log"), [Line("FEHLER", Start.AddMinutes(10))]);

        Assert.Equal(3, BetriebsLogFehlerZaehler.Zaehle(_folder, Start));
    }

    [Fact]
    public void Fehlerzaehler_LiestAuchKomprimierteArchive_UndUeberspringtKaputteZeilen()
    {
        using (var stream = File.Create(Path.Combine(_folder, "agent-2026-12-08.log.gz")))
        using (var gzip = new GZipStream(stream, CompressionLevel.Fastest))
        {
            gzip.Write(Encoding.UTF8.GetBytes(Line("FEHLER", Start.AddMinutes(1)) + "\n{halbe zeile"));
        }

        Assert.Equal(1, BetriebsLogFehlerZaehler.Zaehle(_folder, Start));
    }

    [Fact]
    public void Fehlerzaehler_FremdeDateienUndFehlenderOrdner_ErgebenNull()
    {
        File.WriteAllText(Path.Combine(_folder, "notiz.txt"), Line("FEHLER", Start.AddMinutes(1)));

        Assert.Equal(0, BetriebsLogFehlerZaehler.Zaehle(_folder, Start));
        Assert.Equal(0, BetriebsLogFehlerZaehler.Zaehle(Path.Combine(_folder, "gibt-es-nicht"), Start));
    }

    [Fact]
    public void Fehlerzaehler_LiestEineDateiDieEinProzessGeradeOffenHaelt()
    {
        var file = Path.Combine(_folder, "agent.log");
        using var writer = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read);
        writer.Write(Encoding.UTF8.GetBytes(Line("FEHLER", Start.AddMinutes(1)) + "\n"));
        writer.Flush();

        Assert.Equal(1, BetriebsLogFehlerZaehler.Zaehle(_folder, Start));
    }

    [Fact]
    public void Fehlerzaehler_KaputtesArchivBrichtDieZaehlungNichtAb()
    {
        File.WriteAllText(Path.Combine(_folder, "agent-2026-12-07.log.gz"), "kein gzip");
        File.WriteAllLines(Path.Combine(_folder, "config.log"), [Line("FEHLER", Start.AddMinutes(1))]);

        Assert.Equal(1, BetriebsLogFehlerZaehler.Zaehle(_folder, Start));
    }

    [Fact]
    public void Fehlerzaehler_VergleichtZeitenMitZeitzonenversatz()
    {
        // 11:30 +02:00 ist 09:30 UTC und damit vor dem Start um 10:00 UTC; 12:30 +02:00 ist 10:30 UTC und zählt.
        File.WriteAllLines(Path.Combine(_folder, "agent.log"), [
            Line("FEHLER", new DateTimeOffset(2026, 12, 8, 11, 30, 0, TimeSpan.FromHours(2))),
            Line("FEHLER", new DateTimeOffset(2026, 12, 8, 12, 30, 0, TimeSpan.FromHours(2))),
        ]);

        Assert.Equal(1, BetriebsLogFehlerZaehler.Zaehle(_folder, Start));
    }
}
