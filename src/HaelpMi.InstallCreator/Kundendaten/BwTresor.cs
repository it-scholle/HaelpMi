using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Werte wie in „bw login --method“.</summary>
internal enum ZweiterFaktor
{
    AuthenticatorApp = 0,
    EMail = 1,
    YubiKey = 3,
}

/// <summary>
/// Kundendaten als ein Eintrag (sichere Notiz) in Vaultwarden, ausschließlich über die Bitwarden-CLI.
/// Das JSON liegt in Textfeldern statt in der Notiz oder einem Anhang: Notizen sind auf 10.000 Zeichen
/// begrenzt, und für Anhänge braucht bw eine Klartextdatei auf der Platte. Begründung:
/// docs/entscheidungen/0011-kundendaten-in-vaultwarden.md.
/// </summary>
internal sealed class BwTresor(IBwProzess bw) : IKundenTresor
{
    public const string EintragName = "HälpMi InstallCreator – Kundendaten";

    private const string PasswortVariable = "HAELPMI_BW_PASSWORT";
    private const string TeileFeld = "teile";
    private const int TypSichereNotiz = 2;

    // Kein verborgenes Feld (1): bw übernimmt deren alte Werte bei jeder Änderung in den Passwortverlauf.
    private const int TypTextfeld = 0;

    // Verschlüsselt und Base64-kodiert unter 5.000 Zeichen, der Grenze für Feldwerte bei Bitwarden.
    private const int TeilLaenge = 3000;

    private const string LesenFehlgeschlagen = "Die Kundendaten ließen sich nicht lesen";

    // Antworten von bw und Vaultwarden (App, E-Mail, YubiKey) auf einen falschen oder abgelaufenen Code.
    private static readonly string[] CodeFehlertexte =
        ["two-step", "two factor", "totp", "login failed", "token is invalid", "token has expired", "no token available", "yubikey"];
    private static readonly string[] ListeBefehl = ["list", "items", "--search", "InstallCreator"];

    /// <summary>
    /// Solange die Adresse nicht bestätigt ist, kann bw bei jedem Befehl Einstellungen von bitwarden.com holen.
    /// Ein Proxy, hinter dem nichts lauscht, verhindert das; config und status brauchen kein Netz.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> NetzGesperrt = new Dictionary<string, string>
    {
        ["http_proxy"] = "http://127.0.0.1:9",
        ["https_proxy"] = "http://127.0.0.1:9",
    };

    private string? _sitzung;

    /// <summary>Vereinheitlicht die Adresse; null, wenn sie ungültig oder unverschlüsselt ist.</summary>
    public static string? AdresseNormalisieren(string eingabe)
    {
        var text = eingabe.Trim();
        if (!text.Contains("://"))
        {
            text = "https://" + text;
        }
        var gueltig = Uri.TryCreate(text, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            && uri.Host.Length > 0 && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
        return gueltig ? uri!.AbsoluteUri.TrimEnd('/') : null;
    }

    /// <param name="faktor">null beim ersten Versuch; E-Mail ohne Code fordert die Nachricht mit dem Code an.</param>
    /// <exception cref="ZweiterFaktorException">Ein Code wird gebraucht.</exception>
    public async Task AnmeldenAsync(string serverAdresse, string email, string masterPasswort, ZweiterFaktor? faktor = null, string? code = null)
    {
        var adresse = AdresseNormalisieren(serverAdresse)
            ?? throw new TresorException("Die Server-Adresse ist ungültig. Sie muss mit https:// beginnen, z. B. https://tresor.example.");
        email = email.Trim();
        code = code?.Replace(" ", string.Empty);
        if (!email.Contains('@') || email.StartsWith('-'))
        {
            throw new TresorException("Bitte eine gültige E-Mail-Adresse eingeben.");
        }
        if (masterPasswort.Length == 0)
        {
            throw new TresorException("Bitte das Master-Passwort eingeben.");
        }
        if (!string.IsNullOrEmpty(code) && !Regex.IsMatch(code, "^[A-Za-z0-9]{4,64}$"))
        {
            throw new TresorException("Der Code darf nur aus Ziffern und Buchstaben bestehen.");
        }

        // Bei bestehender Anmeldung lässt bw den Server nicht ändern.
        await AbmeldenAsync();
        await ServerFestlegenAsync(adresse);

        List<string> argumente = ["login", email, "--passwordenv", PasswortVariable, "--raw"];
        if (faktor is { } f)
        {
            argumente.AddRange(["--method", ((int)f).ToString()]);
        }
        if (!string.IsNullOrEmpty(code))
        {
            // bw nimmt den Code nur als Argument an. Er gilt einmalig und ist danach verbraucht.
            argumente.AddRange(["--code", code]);
        }
        var ergebnis = await bw.AusfuehrenAsync(argumente, new Dictionary<string, string> { [PasswortVariable] = masterPasswort });
        if (!ergebnis.Ok)
        {
            throw AnmeldeFehler(ergebnis.Fehler, masterPasswort, code);
        }

        _sitzung = ergebnis.Ausgabe.Trim();
        if (_sitzung.Length == 0)
        {
            _sitzung = null;
            throw new TresorException("Die Bitwarden-CLI hat keine Sitzung geliefert. Bitte aktualisieren: winget upgrade Bitwarden.CLI");
        }
    }

    /// <summary>Verwirft die Sitzung und die verschlüsselte Tresor-Kopie der CLI.</summary>
    public async Task AbmeldenAsync()
    {
        var sitzung = _sitzung;
        _sitzung = null;
        try
        {
            // Ohne Anmeldung nicht aufrufen: Dann ist womöglich noch keine Adresse eingestellt (siehe NetzGesperrt).
            if (sitzung is not null)
            {
                await bw.AusfuehrenAsync(["logout"], new Dictionary<string, string> { ["BW_SESSION"] = sitzung });
            }
        }
        finally
        {
            await bw.ZustandVerwerfenAsync();
        }
    }

    /// <summary>Bricht den laufenden Befehl ab; der wartende Aufruf endet mit einer <see cref="TresorException"/>.</summary>
    public void Abbrechen() => bw.Abbrechen();

    /// <summary>Beim Beenden: wartet nicht auf einen laufenden Befehl, sondern bricht ihn ab.</summary>
    public Task SofortAbmeldenAsync()
    {
        bw.Abbrechen();
        return AbmeldenAsync();
    }

    public async Task<KundenDaten?> LadenAsync()
    {
        var eintrag = await EintragHolenAsync();
        return eintrag is null ? null : Auspacken(eintrag);
    }

    public async Task SpeichernAsync(KundenDaten daten, Guid? erwarteteSchreibId)
    {
        var eintrag = await EintragHolenAsync();
        if (eintrag is null && erwarteteSchreibId is not null)
        {
            throw new TresorException(
                "Der Eintrag mit den Kundendaten ist nicht mehr im Tresor. Bitte in Vaultwarden im Papierkorb nachsehen und ihn wiederherstellen.");
        }
        if (eintrag is not null && Auspacken(eintrag).SchreibId != erwarteteSchreibId)
        {
            throw new TresorKonfliktException();
        }

        await SchreibenAsync(eintrag, daten);

        var kontrolle = await LadenAsync();
        if (kontrolle is null || kontrolle.SchreibId != daten.SchreibId)
        {
            throw new TresorKonfliktException();
        }
        if (kontrolle.AlsJson() != daten.AlsJson())
        {
            throw new TresorException("Die gespeicherten Kundendaten stimmen nicht mit den gesendeten überein. Bitte „Neu laden“ und noch einmal versuchen.");
        }
    }

    private async Task ServerFestlegenAsync(string adresse)
    {
        var gesetzt = await bw.AusfuehrenAsync(["config", "server", adresse], NetzGesperrt);
        if (!gesetzt.Ok)
        {
            throw new TresorException($"Die Server-Adresse ließ sich nicht einstellen: {Bereinigt(gesetzt.Fehler)}");
        }

        // Ohne eingestellten Server spricht bw mit bitwarden.com; dorthin darf das Passwort nie gehen.
        var status = await bw.AusfuehrenAsync(["status"], NetzGesperrt);
        if (!status.Ok || ServerAusStatus(status.Ausgabe) != adresse)
        {
            throw new TresorException("Die Bitwarden-CLI verwendet nicht die eingetragene Server-Adresse. Die Anmeldung wurde abgebrochen.");
        }
    }

    private static string? ServerAusStatus(string json)
    {
        try
        {
            return JsonNode.Parse(json)?["serverUrl"]?.GetValue<string>() is { } url ? AdresseNormalisieren(url) : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<JsonObject?> EintragHolenAsync()
    {
        await MitSitzungAsync(["sync", "--force"], "Vaultwarden ist nicht erreichbar. Bitte Netzwerk bzw. VPN prüfen und noch einmal versuchen");
        var treffer = Eintraege(await MitSitzungAsync(ListeBefehl, LesenFehlgeschlagen));
        if (treffer.Count == 0)
        {
            await VerstecktenEintragMeldenAsync();
        }
        return treffer.Count <= 1
            ? treffer.FirstOrDefault()
            : throw new TresorException(
                $"Im Tresor gibt es {treffer.Count} Einträge „{EintragName}“. Bitte in Vaultwarden prüfen und den falschen umbenennen.");
    }

    /// <summary>Sonst entstünde ein zweiter Eintrag mit neuen Schlüsseln, zu denen keine ausgegebene Lizenz passt.</summary>
    private async Task VerstecktenEintragMeldenAsync()
    {
        var versteckt = Eintraege(await MitSitzungAsync([.. ListeBefehl, "--trash"], LesenFehlgeschlagen)).Count > 0;
        if (!versteckt)
        {
            try
            {
                versteckt = Eintraege(await MitSitzungAsync([.. ListeBefehl, "--archived"], LesenFehlgeschlagen)).Count > 0;
            }
            catch (TresorException ex) when (ex.Message.Contains("unknown option", StringComparison.OrdinalIgnoreCase))
            {
                // Ältere CLI ohne Archiv.
            }
        }
        if (versteckt)
        {
            throw new TresorException(
                $"Der Eintrag „{EintragName}“ liegt in Vaultwarden im Papierkorb oder Archiv. Bitte dort wiederherstellen und noch einmal versuchen.");
        }
    }

    private static List<JsonObject> Eintraege(BwErgebnis liste)
    {
        try
        {
            return JsonNode.Parse(liste.Ausgabe)!.AsArray().OfType<JsonObject>()
                .Where(e => e["name"]?.GetValue<string>() == EintragName).ToList();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NullReferenceException)
        {
            throw new TresorException("Die Antwort der Bitwarden-CLI ist nicht lesbar. Bitte aktualisieren: winget upgrade Bitwarden.CLI");
        }
    }

    private async Task SchreibenAsync(JsonObject? vorhanden, KundenDaten daten)
    {
        // Beim Ändern den geladenen Eintrag weiterverwenden: Sein revisionDate geht an den Server, der
        // damit einen inzwischen veralteten Stand ablehnt.
        var eintrag = vorhanden ?? new JsonObject
        {
            ["organizationId"] = null,
            ["folderId"] = null,
            ["type"] = TypSichereNotiz,
            ["name"] = EintragName,
            ["notes"] = "Wird vom HälpMi InstallCreator verwaltet. Bitte nicht von Hand ändern oder umbenennen.",
            ["favorite"] = false,
            ["secureNote"] = new JsonObject { ["type"] = 0 },
            ["reprompt"] = 0,
        };
        eintrag["fields"] = Einpacken(daten);

        List<string> argumente = vorhanden is null
            ? ["create", "item"]
            : ["edit", "item", vorhanden["id"]!.GetValue<string>()];
        var kodiert = Convert.ToBase64String(Encoding.UTF8.GetBytes(eintrag.ToJsonString()));
        await MitSitzungAsync(argumente, "Die Kundendaten ließen sich nicht in Vaultwarden speichern", kodiert);
    }

    private static JsonArray Einpacken(KundenDaten daten)
    {
        var teile = daten.AlsJson().Chunk(TeilLaenge).Select(t => new string(t)).ToList();
        var felder = new JsonArray(Feld(TeileFeld, teile.Count.ToString()));
        for (var i = 0; i < teile.Count; i++)
        {
            felder.Add(Feld(TeilName(i), teile[i]));
        }
        return felder;
    }

    private static JsonNode Feld(string name, string wert) =>
        new JsonObject { ["name"] = name, ["value"] = wert, ["type"] = TypTextfeld };

    private static string TeilName(int index) => $"daten-{index + 1:D4}";

    private static KundenDaten Auspacken(JsonObject eintrag)
    {
        var json = new StringBuilder();
        try
        {
            var felder = eintrag["fields"]!.AsArray().ToDictionary(
                f => f!["name"]!.GetValue<string>(), f => f!["value"]?.GetValue<string>() ?? string.Empty);
            var anzahl = int.Parse(felder[TeileFeld]);
            for (var i = 0; i < anzahl; i++)
            {
                json.Append(felder[TeilName(i)]);
            }
        }
        catch (Exception ex) when (ex is NullReferenceException or InvalidOperationException or ArgumentException
                                       or KeyNotFoundException or FormatException or OverflowException)
        {
            json.Clear();
        }
        // Leerer Text ergibt in AusJson dieselbe Meldung wie ein beschädigter Inhalt.
        return KundenDaten.AusJson(json.ToString());
    }

    private async Task<BwErgebnis> MitSitzungAsync(IReadOnlyList<string> argumente, string fehlertext, string? eingabe = null)
    {
        var sitzung = _sitzung ?? throw new TresorException("Nicht angemeldet. Bitte den InstallCreator neu starten und anmelden.");
        var ergebnis = await bw.AusfuehrenAsync(argumente, new Dictionary<string, string> { ["BW_SESSION"] = sitzung }, eingabe);
        if (ergebnis.Ok)
        {
            return ergebnis;
        }
        if (ergebnis.Fehler.Contains("out of date", StringComparison.OrdinalIgnoreCase))
        {
            throw new TresorKonfliktException();
        }
        throw new TresorException($"{fehlertext}. ({Bereinigt(ergebnis.Fehler, sitzung)})");
    }

    private static TresorException AnmeldeFehler(string fehler, string masterPasswort, string? code)
    {
        bool Enthaelt(string text) => fehler.Contains(text, StringComparison.OrdinalIgnoreCase);

        if (Enthaelt("code is required") || Enthaelt("no provider selected"))
        {
            return new ZweiterFaktorException();
        }
        if (Enthaelt("username or password is incorrect"))
        {
            return new TresorException("E-Mail oder Master-Passwort stimmt nicht.");
        }
        if (!string.IsNullOrEmpty(code) && CodeFehlertexte.Any(Enthaelt))
        {
            return new TresorException("Der Code stimmt nicht oder ist abgelaufen. Bitte einen neuen Code eingeben.");
        }
        return new TresorException($"Anmeldung fehlgeschlagen. Bitte Adresse, Netzwerk bzw. VPN prüfen. ({Bereinigt(fehler, masterPasswort, code)})");
    }

    private static string Bereinigt(string fehler, params string?[] geheimnisse)
    {
        foreach (var geheimnis in geheimnisse.Where(g => !string.IsNullOrEmpty(g)))
        {
            fehler = fehler.Replace(geheimnis!, "***");
        }
        var zeile = fehler.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "keine Angabe";
        return zeile.Length <= 200 ? zeile : zeile[..200];
    }
}
