using System.Text;
using System.Text.Json.Nodes;
using HaelpMi.InstallCreator.Kundendaten;

namespace HaelpMi.InstallCreator.Tests.Kundendaten;

/// <summary>Gemeinsamer „Vaultwarden-Server“ für mehrere <see cref="BwAttrappe"/>-Rechner.</summary>
internal sealed class TresorServer
{
    private long _uhr;

    public const string Adresse = "https://tresor.example";
    public const string Email = "name@example.org";
    public const string Passwort = "Erfundenes Passwort 1";
    public const string Code = "123456";

    public List<JsonObject> Eintraege { get; } = [];
    public List<JsonObject> Papierkorb { get; } = [];
    public List<JsonObject> Archiv { get; } = [];

    /// <summary>Inhalt je Anhang-Kennung, wie ihn bw aus der Datei gelesen hat.</summary>
    public Dictionary<string, string> Dateien { get; } = [];
    public bool Erreichbar { get; set; } = true;

    /// <summary>Meldet beim Hochladen Erfolg, speichert aber nur einen Teil.</summary>
    public bool SpeicherDefekt { get; set; }
    public bool ZweiterFaktorNoetig { get; set; }
    public string CodeFehler { get; set; } = "Two-step token is invalid. Try again.";

    public string NaechsteRevision() => DateTime.UnixEpoch.AddMinutes(++_uhr).ToString("O");
}

/// <summary>
/// Bildet die Teile der Bitwarden-CLI nach, auf die sich BwTresor verlässt: lokaler Stand bis zum
/// nächsten sync, JSON über stdin, Ablehnung veralteter Stände durch den Server. Anhänge ändern wie bei
/// Vaultwarden das Änderungsdatum des Eintrags nicht.
/// </summary>
internal sealed class BwAttrappe(TresorServer server) : IBwProzess
{
    private const string Sitzung = "erfundene-sitzung";

    private List<JsonObject> _lokal = [];
    private string? _adresse;
    private bool _adresseBestaetigt;
    private bool _angemeldet;

    public List<IReadOnlyList<string>> Aufrufe { get; } = [];

    /// <summary>Befehle, die das Netz erreichen konnten, bevor die Adresse des Servers feststand.</summary>
    public List<string> OhneNetzsperre { get; } = [];

    /// <summary>Läuft vor jedem schreibenden Aufruf, z. B. um einen zweiten Rechner dazwischenfunken zu lassen.</summary>
    public Func<Task>? VorSchreiben { get; set; }

    /// <summary>Wie <see cref="VorSchreiben"/>, aber erst nach dem Hochladen, unmittelbar vor der Änderung des Eintrags.</summary>
    public Func<Task>? VorAendern { get; set; }

    /// <summary>Überschreibt die Antwort auf einen Befehl (erstes Argument).</summary>
    public Dictionary<string, BwErgebnis> FesteAntworten { get; } = [];

    public void Abbrechen()
    {
    }

    public Task ZustandVerwerfenAsync()
    {
        (_adresse, _adresseBestaetigt, _angemeldet, _lokal) = (null, false, false, []);
        return Task.CompletedTask;
    }

    public async Task<BwErgebnis> AusfuehrenAsync(
        IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim = null, string? eingabe = null, BwAnhang? anhang = null)
    {
        Aufrufe.Add(argumente);
        if (!_adresseBestaetigt && geheim?.GetValueOrDefault("http_proxy") is null)
        {
            OhneNetzsperre.Add(argumente[0]);
        }
        _adresseBestaetigt |= argumente[0] == "status";
        if (FesteAntworten.TryGetValue(argumente[0], out var fest))
        {
            return fest;
        }
        switch (argumente[0])
        {
            case "logout":
                var warAngemeldet = _angemeldet;
                _angemeldet = false;
                _lokal = [];
                return warAngemeldet ? Ok("You have logged out.") : Fehler("You are not logged in.");
            case "config":
                _adresse = argumente[2];
                return Ok("Saved setting `config`.");
            case "status":
                return Ok(new JsonObject { ["serverUrl"] = _adresse, ["status"] = "unauthenticated" }.ToJsonString());
            case "login":
                return Anmelden(argumente, geheim!);
        }

        if (!_angemeldet || geheim?["BW_SESSION"] != Sitzung)
        {
            return Fehler("You are not logged in.");
        }
        switch (argumente[0])
        {
            case "sync":
                if (!server.Erreichbar)
                {
                    return Fehler("FetchError: request failed");
                }
                _lokal = server.Eintraege.Select(Kopie).ToList();
                return Ok("Syncing complete.");
            case "list":
                var quelle = argumente.Contains("--trash") ? server.Papierkorb : argumente.Contains("--archived") ? server.Archiv : _lokal;
                return Ok(new JsonArray(quelle.Select(e => (JsonNode)Kopie(e)).ToArray()).ToJsonString());
            case "create" or "edit":
                if (VorSchreiben is { } stoerung)
                {
                    VorSchreiben = null;
                    await stoerung();
                }
                if (argumente[0] == "edit" && VorAendern is { } spaeteStoerung)
                {
                    VorAendern = null;
                    await spaeteStoerung();
                }
                return argumente[1] == "attachment" ? Hochladen(argumente, anhang!) : Schreiben(argumente, eingabe!);
            case "get":
                return server.Erreichbar && server.Dateien.TryGetValue(argumente[2], out var inhalt)
                    ? Ok(inhalt)
                    : Fehler("A 404 error occurred while downloading the attachment.");
            case "delete":
                return Loeschen(argumente[2], argumente[4]);
            default:
                return Fehler($"Unbekannter Befehl {argumente[0]}");
        }
    }

    private BwErgebnis Anmelden(IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string> geheim)
    {
        if (!server.Erreichbar || _adresse != TresorServer.Adresse)
        {
            return Fehler("FetchError: request failed");
        }
        var variable = argumente[argumente.ToList().IndexOf("--passwordenv") + 1];
        if (argumente[1] != TresorServer.Email || geheim[variable] != TresorServer.Passwort)
        {
            return Fehler("Username or password is incorrect. Try again.");
        }
        if (server.ZweiterFaktorNoetig)
        {
            var stelle = argumente.ToList().IndexOf("--code");
            if (stelle < 0)
            {
                return Fehler("Code is required.");
            }
            if (argumente[stelle + 1] != TresorServer.Code)
            {
                return Fehler(server.CodeFehler);
            }
        }
        _angemeldet = true;
        return Ok(Sitzung);
    }

    private BwErgebnis Hochladen(IReadOnlyList<string> argumente, BwAnhang anhang)
    {
        if (!server.Erreichbar)
        {
            return Fehler("FetchError: request failed");
        }
        var id = Guid.NewGuid().ToString("N");
        server.Dateien[id] = server.SpeicherDefekt ? anhang.Inhalt[..100] : anhang.Inhalt;
        Anhaenge(argumente[3]).Add((JsonNode)new JsonObject { ["id"] = id, ["fileName"] = anhang.Name });
        return Ok("{}");
    }

    private BwErgebnis Loeschen(string id, string eintragId)
    {
        if (!server.Erreichbar)
        {
            return Fehler("FetchError: request failed");
        }
        var anhaenge = Anhaenge(eintragId);
        anhaenge.Remove(anhaenge.Single(a => a!["id"]!.GetValue<string>() == id));
        server.Dateien.Remove(id);
        return Ok("{}");
    }

    private JsonArray Anhaenge(string eintragId)
    {
        var eintrag = server.Eintraege.Single(e => e["id"]!.GetValue<string>() == eintragId);
        if (eintrag["attachments"] is not JsonArray anhaenge)
        {
            eintrag["attachments"] = anhaenge = [];
        }
        return anhaenge;
    }

    private BwErgebnis Schreiben(IReadOnlyList<string> argumente, string eingabe)
    {
        if (!server.Erreichbar)
        {
            return Fehler("FetchError: request failed");
        }
        var neu = JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(eingabe)))!.AsObject();
        if (argumente[0] == "create")
        {
            neu["id"] = Guid.NewGuid().ToString();
        }
        else
        {
            var alt = server.Eintraege.Single(e => e["id"]!.GetValue<string>() == argumente[2]);
            if (alt["revisionDate"]!.GetValue<string>() != neu["revisionDate"]!.GetValue<string>())
            {
                return Fehler("The client copy of this cipher is out of date. Resync the client and try again.");
            }
            // Anhänge ändert nur „create/delete attachment“, nie die Änderung des Eintrags.
            neu["attachments"] = alt["attachments"]?.DeepClone();
            server.Eintraege.Remove(alt);
        }
        neu["revisionDate"] = server.NaechsteRevision();
        server.Eintraege.Add(neu);
        return Ok("{}");
    }

    private static JsonObject Kopie(JsonObject eintrag) => eintrag.DeepClone().AsObject();

    private static BwErgebnis Ok(string ausgabe) => new(0, ausgabe, string.Empty);

    private static BwErgebnis Fehler(string text) => new(1, string.Empty, text);
}

/// <summary>Ein angemeldeter InstallCreator samt Attrappe.</summary>
internal sealed class TestRechner(BwAttrappe bw, BwTresor tresor, KundenSpeicher speicher)
{
    public BwAttrappe Bw => bw;
    public BwTresor Tresor => tresor;
    public KundenSpeicher Speicher => speicher;

    public static async Task<TestRechner> AnmeldenAsync(TresorServer server)
    {
        var bw = new BwAttrappe(server);
        var tresor = new BwTresor(bw);
        await tresor.AnmeldenAsync(TresorServer.Adresse, TresorServer.Email, TresorServer.Passwort);
        var speicher = new KundenSpeicher(tresor);
        await speicher.LadenAsync();
        speicher.NeuanlageErlauben();
        return new TestRechner(bw, tresor, speicher);
    }

    public Task<Kundenkreis> KundeAnlegenAsync(int nummer, string name, bool istTest = false) =>
        speicher.AendernAsync(d => d.KundenkreisSichern(istTest, nummer, name, bekannterKreis: null, DateTime.Now));
}
