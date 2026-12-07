using System.IO;
using System.Text.Json.Nodes;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public sealed class KeineKlartextAusgabeTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("haelpmi-einstellungen-").FullName;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    [Fact]
    public void Einstellungen_MerkenNurServerAdresseUndGeraetekennung()
    {
        var neu = Einstellungen.Laden(_ordner);
        Assert.Equal(string.Empty, neu.ServerAdresse);
        Assert.NotEqual(Guid.Empty, neu.GeraeteId);

        var gemerkt = neu with { ServerAdresse = TresorServer.Adresse };
        gemerkt.Speichern(_ordner);

        Assert.Equal(gemerkt, Einstellungen.Laden(_ordner));
        var gespeichert = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(_ordner))))!.AsObject();
        Assert.Equal(["ServerAdresse", "GeraeteId"], gespeichert.Select(e => e.Key));
    }

    [Fact]
    public void CrashLog_EnthaeltKeineMeldungenMitKundennamen()
    {
        var verschachtelt = new AggregateException(
            new InvalidOperationException("sichtbar", new TresorException("vergeben an Geheimkunde")),
            new AltdatenException("Geheimkunde"),
            new FileNotFoundException(@"C:\Output\HaelpMi-Setup-Admin-Test-Geheimkunde.exe"));

        var text = CrashLogger.Beschreiben(verschachtelt);

        Assert.DoesNotContain("Geheimkunde", text);
        Assert.Contains("sichtbar", text);
        Assert.Contains(nameof(TresorException), text);
    }

    [Fact]
    public void Schluesselpaar_GibtDenPrivatenSchluesselNichtAlsTextAus() =>
        Assert.DoesNotContain("geheim", new LicenseKeyPairEntry(Guid.NewGuid(), "geheim", "AA", DateTime.Now).ToString());
}
