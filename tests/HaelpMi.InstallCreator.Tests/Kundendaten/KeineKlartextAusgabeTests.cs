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
    public void Einstellungen_MerkenNurDieServerAdresse()
    {
        Assert.Equal(string.Empty, Einstellungen.Laden(_ordner).ServerAdresse);

        new Einstellungen(TresorServer.Adresse).Speichern(_ordner);

        Assert.Equal(TresorServer.Adresse, Einstellungen.Laden(_ordner).ServerAdresse);
        var gespeichert = JsonNode.Parse(File.ReadAllText(Assert.Single(Directory.GetFiles(_ordner))))!.AsObject();
        Assert.Equal(["ServerAdresse"], gespeichert.Select(e => e.Key));
    }

    [Fact]
    public void CrashLog_EnthaeltKeineMeldungenMitKundennamen()
    {
        var verschachtelt = new AggregateException(
            new InvalidOperationException("sichtbar", new TresorException("vergeben an Geheimkunde")),
            new AltdatenException("Geheimkunde"));

        var text = CrashLogger.Beschreiben(verschachtelt);

        Assert.DoesNotContain("Geheimkunde", text);
        Assert.Contains("sichtbar", text);
        Assert.Contains(nameof(TresorException), text);
    }

    [Fact]
    public void Schluesselpaar_GibtDenPrivatenSchluesselNichtAlsTextAus() =>
        Assert.DoesNotContain("geheim", new LicenseKeyPairEntry(Guid.NewGuid(), "geheim", "AA", DateTime.Now).ToString());
}
