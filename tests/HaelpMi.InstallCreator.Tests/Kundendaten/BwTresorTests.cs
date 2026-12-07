using System.Text;
using System.Text.Json.Nodes;
using HaelpMi.InstallCreator.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

public class BwTresorTests
{
    private readonly TresorServer _server = new();

    [Theory]
    [InlineData("https://tresor.example/", "https://tresor.example")]
    [InlineData(" tresor.example ", "https://tresor.example")]
    [InlineData("https://tresor.example:8443/vw/", "https://tresor.example:8443/vw")]
    [InlineData("http://localhost:8080", "http://localhost:8080")]
    [InlineData("http://tresor.example", null)]
    [InlineData("ftp://tresor.example", null)]
    [InlineData("https://name:wort@tresor.example", null)]
    [InlineData("", null)]
    public void AdresseNormalisieren_ErlaubtNurVerschluesselteZiele(string eingabe, string? erwartet) =>
        Assert.Equal(erwartet, BwTresor.AdresseNormalisieren(eingabe));

    [Fact]
    public async Task Anmelden_MeldetVerstaendlich_WennPasswortFalsch()
    {
        var tresor = new BwTresor(new BwAttrappe(_server));

        var ex = await Assert.ThrowsAsync<TresorException>(() => tresor.AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, "falsch"));

        Assert.Equal("E-Mail oder Master-Passwort stimmt nicht.", ex.Message);
    }

    [Fact]
    public async Task Anmelden_FragtNachDemZweitenFaktor_UndNimmtDenCodeAn()
    {
        _server.ZweiterFaktorNoetig = true;
        var tresor = new BwTresor(new BwAttrappe(_server));

        await Assert.ThrowsAsync<ZweiterFaktorException>(() =>
            tresor.AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort));
        var ex = await Assert.ThrowsAsync<TresorException>(() =>
            tresor.AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort, ZweiterFaktor.AuthenticatorApp, "999999"));
        Assert.Contains("Code stimmt nicht", ex.Message);

        await tresor.AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort, ZweiterFaktor.AuthenticatorApp, "123 456");
        Assert.Null(await tresor.LadenAsync());
    }

    /// <summary>Antworttexte von Vaultwarden.</summary>
    [Theory]
    [InlineData("Invalid TOTP code! Server time: 2026-01-02 03:04:05 UTC IP: 192.0.2.1")]
    [InlineData("Token is invalid! IP: 192.0.2.1")]
    [InlineData("Token has expired")]
    [InlineData("No token available")]
    [InlineData("Invalid Yubikey OTP")]
    public async Task Anmelden_FalscherCode_VerweistAufDenCode_NichtAufDasNetzwerk(string antwort)
    {
        _server.ZweiterFaktorNoetig = true;
        _server.CodeFehler = antwort;

        var ex = await Assert.ThrowsAsync<TresorException>(() => new BwTresor(new BwAttrappe(_server)).AnmeldenAsync(
            TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort, ZweiterFaktor.EMail, "999999"));

        Assert.Contains("Code stimmt nicht", ex.Message);
    }

    [Theory]
    [InlineData("""{"serverUrl":"https://vault.bitwarden.com"}""")]
    [InlineData("""{"serverUrl":null}""")]
    [InlineData("kein json")]
    public async Task Anmelden_SchicktKeinPasswort_WennDieCliEinenAnderenServerVerwendet(string status)
    {
        var bw = new BwAttrappe(_server);
        bw.FesteAntworten["status"] = new BwErgebnis(0, status, string.Empty);

        await Assert.ThrowsAsync<TresorException>(() =>
            new BwTresor(bw).AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort));

        Assert.DoesNotContain(bw.Aufrufe, a => a[0] == "login");
    }

    [Fact]
    public async Task Anmelden_ErreichtKeinNetz_BevorDieAdresseBestaetigtIst()
    {
        var bw = new BwAttrappe(_server);
        var tresor = new BwTresor(bw);

        await Assert.ThrowsAsync<TresorException>(() => tresor.AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, "falsch"));
        await tresor.AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort);
        await tresor.AbmeldenAsync();
        await tresor.AbmeldenAsync();

        Assert.Empty(bw.OhneNetzsperre);
        Assert.Equal(["config", "status", "login", "config", "status", "login", "logout"], bw.Aufrufe.Select(a => a[0]));
    }

    [Fact]
    public async Task Fehlermeldungen_EnthaltenNieDasPasswort()
    {
        var bw = new BwAttrappe(_server);
        bw.FesteAntworten["login"] = new BwErgebnis(1, string.Empty, $"Fehler bei {TresorServer.Passwort} und 654321");

        var ex = await Assert.ThrowsAsync<TresorException>(() => new BwTresor(bw).AnmeldenAsync(
            TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort, ZweiterFaktor.AuthenticatorApp, "654321"));

        Assert.DoesNotContain(TresorServer.Passwort, ex.ToString());
        Assert.DoesNotContain("654321", ex.ToString());
    }

    [Fact]
    public async Task Speichern_UebergibtWederPasswortNochDatenAlsArgument()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");

        var privat = rechner.Speicher.Daten.Produktiv.Schluesselpaare.Single().PrivateKeyBase64;
        var argumente = rechner.Bw.Aufrufe.SelectMany(a => a).ToList();
        Assert.DoesNotContain(argumente, a => a.Contains(TresorServer.Passwort) || a.Contains(privat) || a.Contains("Musterwerk"));
        Assert.DoesNotContain(argumente, a => a.Length > 100);
    }

    [Fact]
    public async Task Speichern_LegtGrosseBestaendeAlsAnhangAb_UndHaeltDenEintragKlein()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.Speicher.AendernAsync(d =>
        {
            for (var i = 0; i < 200; i++)
            {
                d.KundenkreisSichern(false, 10001 + i, $"Größe & „Prüfung“ {i}", null, DateTime.Now);
            }
            return true;
        });

        // MySQL und MariaDB fassen je Spalte nur 64 KiB; darüber liegt allein der Anhang.
        Assert.True(Assert.Single(_server.Dateien.Values).Length > 65_535);
        var eintrag = Assert.Single(_server.Eintraege);
        Assert.True(eintrag.ToJsonString().Length < 2_000);
        // Verborgene Felder (Typ 1) würde bw in den Passwortverlauf kopieren.
        Assert.All(eintrag["fields"]!.AsArray(), f => Assert.Equal(0, f!["type"]!.GetValue<int>()));

        var andererRechner = await TestRechner.AnmeldenAsync(_server);
        Assert.Equal(rechner.Speicher.Daten.AlsJson(), andererRechner.Speicher.Daten.AlsJson());
    }

    [Fact]
    public async Task Speichern_GibtDerCliNurVerschluesselteDateien_JedeMitEigenemSchluessel()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        var ersterSchluessel = Schluessel();
        await rechner.KundeAnlegenAsync(10002, "Beispielamt");

        Assert.NotEqual(ersterSchluessel, Schluessel());
        Assert.All(_server.Dateien.Values, inhalt =>
        {
            var bytes = Encoding.Latin1.GetString(Convert.FromBase64String(inhalt));
            Assert.DoesNotContain("Musterwerk", bytes);
            Assert.DoesNotContain("PrivateKeyBase64", bytes);
        });

        string Schluessel() => Feld("schluessel")["value"]!.GetValue<string>();
    }

    [Fact]
    public async Task Speichern_BehaeltNurDenVorgaenger_UndRuehrtFremdeAnhaengeNichtAn()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        Anhaenge().Add((JsonNode)new JsonObject { ["id"] = "fremd", ["fileName"] = "kundendaten-notizen.txt" });
        _server.Dateien["fremd"] = "von Hand angehängt";

        for (var nummer = 10002; nummer <= 10005; nummer++)
        {
            await rechner.KundeAnlegenAsync(nummer, $"Kunde {nummer}");
        }

        Assert.Equal(3, Anhaenge().Count);
        Assert.True(_server.Dateien.ContainsKey("fremd"));
        Assert.Equal(5, (await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Kunden.Count);
    }

    [Fact]
    public async Task Speichern_GiltAlsGelungen_WennNurDasLoeschenAlterAnhaengeScheitert()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        await rechner.KundeAnlegenAsync(10002, "Beispielamt");
        rechner.Bw.FesteAntworten["delete"] = new BwErgebnis(1, string.Empty, "FetchError: request failed");

        await rechner.KundeAnlegenAsync(10003, "Probeverein");
        Assert.Equal(3, Anhaenge().Count);

        rechner.Bw.FesteAntworten.Clear();
        await rechner.KundeAnlegenAsync(10004, "Beispielhaus");
        Assert.Equal(2, Anhaenge().Count);
    }

    [Fact]
    public async Task Speichern_LaesstDenAltenStandGueltig_WennDieAenderungNachDemHochladenScheitert()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        rechner.Bw.FesteAntworten["edit"] = new BwErgebnis(1, string.Empty, "FetchError: request failed");

        await Assert.ThrowsAsync<TresorException>(() => rechner.KundeAnlegenAsync(10002, "Beispielamt"));

        Assert.Single((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Kunden);
    }

    [Fact]
    public async Task Speichern_StelltNichtUm_WennDerAnhangAufDemServerBeschaedigtIst()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        _server.SpeicherDefekt = true;

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.KundeAnlegenAsync(10002, "Beispielamt"));

        Assert.Contains("gilt weiter der alte Stand", ex.Message);
        Assert.Single((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Kunden);
    }

    /// <summary>Der im Handbuch beschriebene Rückweg, wenn der gültige Anhang verloren ging.</summary>
    [Fact]
    public async Task Vorgaenger_LaesstSichMitDenFeldernDesEintragsWiederherstellen()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        await rechner.KundeAnlegenAsync(10002, "Beispielamt");

        foreach (var name in new[] { "stand", "schluessel" })
        {
            Feld(name)["value"] = Feld($"vorgaenger-{name}")["value"]!.GetValue<string>();
        }

        Assert.Equal("Musterwerk", Assert.Single((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Kunden).Kundenname);
        await (await TestRechner.AnmeldenAsync(_server)).KundeAnlegenAsync(10003, "Probeverein");
        Assert.Equal(2, (await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Kunden.Count);
    }

    [Fact]
    public async Task ErstesSpeichern_LaesstSichWiederholen_WennDasHochladenScheitert()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        rechner.Bw.VorSchreiben = () =>
        {
            // Trifft erst das Hochladen: Der leere Eintrag entsteht noch.
            rechner.Bw.VorSchreiben = () =>
            {
                _server.Erreichbar = false;
                return Task.CompletedTask;
            };
            return Task.CompletedTask;
        };
        await Assert.ThrowsAsync<TresorException>(() => rechner.KundeAnlegenAsync(10001, "Musterwerk"));
        _server.Erreichbar = true;

        var neuerStart = await TestRechner.AnmeldenAsync(_server);
        Assert.False(neuerStart.Speicher.EintragVorhanden);
        await neuerStart.KundeAnlegenAsync(10001, "Musterwerk");

        Assert.Single(_server.Eintraege);
        Assert.Single((await TestRechner.AnmeldenAsync(_server)).Speicher.Daten.Produktiv.Kunden);
    }

    [Theory]
    [InlineData("anhang")]
    [InlineData("inhalt")]
    [InlineData("schluessel")]
    [InlineData("stand")]
    public async Task Laden_BrichtAb_WennEtwasFehltOderBeschaedigtIst(string was)
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        var (id, inhalt) = _server.Dateien.Single();
        switch (was)
        {
            case "anhang":
                Anhaenge().Clear();
                break;
            case "inhalt":
                _server.Dateien[id] = inhalt[..(inhalt.Length / 8 * 4)];
                break;
            default:
                Feld(was)["value"] = "AAAA";
                break;
        }

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.Speicher.LadenAsync());

        Assert.Contains("beschädigt", ex.Message);
        Assert.Single(rechner.Speicher.Daten.Produktiv.Kunden);
    }

    private JsonArray Anhaenge() => _server.Eintraege.Single()["attachments"]!.AsArray();

    private JsonObject Feld(string name) =>
        _server.Eintraege.Single()["fields"]!.AsArray().Single(f => f!["name"]!.GetValue<string>() == name)!.AsObject();

    [Fact]
    public async Task Laden_BrichtAb_WennEsZweiEintraegeGibt()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        var kopie = _server.Eintraege.Single().DeepClone().AsObject();
        kopie["id"] = Guid.NewGuid().ToString();
        _server.Eintraege.Add(kopie);

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.Speicher.LadenAsync());

        Assert.Contains("2 Einträge", ex.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Laden_LegtNichtsNeuesAn_WennDerEintragImPapierkorbOderArchivLiegt(bool papierkorb)
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);
        await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        (papierkorb ? _server.Papierkorb : _server.Archiv).Add(_server.Eintraege.Single());
        _server.Eintraege.Clear();

        // Neuer Start: Das Programm weiß nichts mehr von dem früheren Eintrag.
        var ex = await Assert.ThrowsAsync<TresorException>(() => TestRechner.AnmeldenAsync(_server));

        Assert.Contains("wiederherstellen", ex.Message);
        Assert.Empty(_server.Eintraege);
    }

    [Fact]
    public async Task Abmelden_BeendetDieSitzung()
    {
        var rechner = await TestRechner.AnmeldenAsync(_server);

        await rechner.Tresor.AbmeldenAsync();

        Assert.Equal("logout", rechner.Bw.Aufrufe[^1][0]);
        await Assert.ThrowsAsync<TresorException>(() => rechner.Speicher.LadenAsync());
    }
}
