using System.Text.Json.Nodes;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

/// <summary>Bestand, wie ihn der InstallCreator bis Schema 1 gespeichert hat. Alle Werte sind erfunden.</summary>
public class SchemaV1Tests
{
    private static readonly Guid Kreis = new("3f1f6f0e-6f0b-4c55-9d25-0e8c8a2d7a11");

    private const string V1 = """
        {
          "Version": 1, "Revision": 7, "SchreibId": "0a52b7de-3b0f-4a4e-8d0a-6c1a5b1f2c33",
          "Produktiv": {
            "NaechsteKundennummer": 10042,
            "Kunden": [{"Kundennummer":10007,"CustomerGroupId":"3f1f6f0e-6f0b-4c55-9d25-0e8c8a2d7a11","Kundenname":"Musterwerk","ErstelltAm":"2026-01-02T03:04:05","Kontakt":null}],
            "Lizenzen": [{"LizenzId":"5d0b8f5c-88a1-4f43-b0f3-2c8f0b8c9a01","CustomerGroupId":"3f1f6f0e-6f0b-4c55-9d25-0e8c8a2d7a11","Tier":2,"UserLimit":75,"ErstelltAm":"2026-02-01T00:00:00Z","Ablaufdatum":"2027-02-01T00:00:00","KeyText":"erfunden"}],
            "Schluesselpaare": [{"CustomerGroupId":"3f1f6f0e-6f0b-4c55-9d25-0e8c8a2d7a11","PrivateKeyBase64":"ZXJmdW5kZW4=","PublicKeyHex":"AB","ErstelltAm":"2026-01-02T03:04:05"}],
            "Builds": [{"CustomerGroupId":"3f1f6f0e-6f0b-4c55-9d25-0e8c8a2d7a11","Version":"0.46.1","Datum":"2026-03-01T00:00:00","LizenzId":"5d0b8f5c-88a1-4f43-b0f3-2c8f0b8c9a01"}]
          },
          "Test": {"NaechsteKundennummer": 4, "Kunden": [], "Lizenzen": [], "Schluesselpaare": [], "Builds": []}
        }
        """;

    [Fact]
    public void Uebernahme_AendertAusserDerVersionNichts()
    {
        var erwartet = JsonNode.Parse(V1)!;
        erwartet["Version"] = 2;
        erwartet["Produktiv"]!["Vertrauen"] = new JsonArray();
        erwartet["Test"]!["Vertrauen"] = new JsonArray();

        var uebernommen = JsonNode.Parse(KundenDaten.AusJson(V1).AlsJson());

        Assert.True(JsonNode.DeepEquals(erwartet, uebernommen), uebernommen!.ToJsonString());
    }

    [Fact]
    public void ErsterBuild_BehaeltKundengruppeUndLizenzschluessel_UndErgaenztDieKundenwurzel()
    {
        var daten = KundenDaten.AusJson(V1);

        var erster = daten.KundenkreisSichern(false, 10007, "Musterwerk", Kreis, DateTime.Now);
        var zweiter = daten.Kopie().KundenkreisSichern(false, 10007, "Musterwerk", Kreis, DateTime.Now);

        Assert.Equal((Kreis, "AB"), (erster.CustomerGroupId, erster.PublicKeyHex));
        Assert.False(erster.KundeNeu || erster.SchluesselNeu);
        Assert.True(erster.VertrauenNeu);
        Assert.Equal("ZXJmdW5kZW4=", Assert.Single(daten.Produktiv.Schluesselpaare).PrivateKeyBase64);
        Assert.Single(daten.Produktiv.Lizenzen);
        Assert.Empty(daten.Test.Vertrauen);

        Assert.False(zweiter.VertrauenNeu);
        Assert.Equal(erster.Beitritt.Kundenwurzel, zweiter.Beitritt.Kundenwurzel);
        Assert.Equal(erster.Beitritt.Vertrauensliste, zweiter.Beitritt.Vertrauensliste);
        Assert.Equal(erster.Beitritt.User.Privat, zweiter.Beitritt.User.Privat);
        Assert.Equal(erster.Beitritt.Admin.Privat, zweiter.Beitritt.Admin.Privat);
    }
}
