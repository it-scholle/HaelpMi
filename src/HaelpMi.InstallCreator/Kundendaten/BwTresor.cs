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
/// Kundendaten als Anhang eines Eintrags (sichere Notiz) in Vaultwarden, ausschließlich über die Bitwarden-CLI.
/// Jeder Stand ist ein neuer Anhang. Der Eintrag nennt den gültigen Stand und dessen Schlüssel; erst seine
/// Änderung macht den neuen Anhang gültig. Begründung: docs/entscheidungen/0011-kundendaten-in-vaultwarden.md.
/// </summary>
internal sealed class BwTresor(IBwProzess bw) : IKundenTresor, Updates.IUpdateSchluesselQuelle
{
    public const string EintragName = "HälpMi InstallCreator – Kundendaten";
    public const string UpdateSchluesselEintragName = "HälpMi InstallCreator – Update-Schlüssel";
    private const string UpdateSchluesselFeld = "privat";
    private const string UpdateOeffentlichFeld = "oeffentlich";

    private const string PasswortVariable = "HAELPMI_BW_PASSWORT";
    private const string StandFeld = "stand";
    private const string SchluesselFeld = "schluessel";
    private const string VorgaengerVorsilbe = "vorgaenger-";
    private const int TypSichereNotiz = 2;

    // Kein verborgenes Feld (1): bw übernimmt deren alte Werte bei jeder Änderung in den Passwortverlauf.
    private const int TypTextfeld = 0;

    // Ein Anhang braucht einen vorhandenen Eintrag. Bis der erste gespeichert ist, gilt der Bestand als leer.
    private const string NochLeer = "leer";
    private const string AnhangVorsilbe = "kundendaten-";

    private const string LesenFehlgeschlagen = "Die Kundendaten ließen sich nicht lesen";
    private const string SpeichernFehlgeschlagen = "Die Kundendaten ließen sich nicht in Vaultwarden speichern";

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
        if (eintrag is null || Stand(eintrag) is not { } stand)
        {
            return null;
        }
        var daten = KundenDaten.AusJson(await InhaltHolenAsync(eintrag, stand, FeldWert(eintrag, SchluesselFeld)) ?? throw KundenDaten.Beschaedigt());
        return daten.SchreibId == stand ? daten : throw KundenDaten.Beschaedigt();
    }

    /// <summary>
    /// Holt den geheimen Update-Schlüssel (Ed25519, Feld „privat“, Base64) aus der eigenen Notiz. Er wird nie gespeichert; wer
    /// ihn bekommt, gibt ihn nach dem Signieren frei. Das Feld „oeffentlich“ muss zum geheimen Teil passen.
    /// </summary>
    public async Task<Updates.UpdateSignierschluessel> HolenAsync()
    {
        const string Fehlt = "Der geheime Update-Schlüssel ist nicht in Vaultwarden. Bitte eine sichere Notiz „" + UpdateSchluesselEintragName +
            "“ mit den versteckten Feldern „privat“ und „oeffentlich“ anlegen (Anleitung: docs/wissen/anbieter-schluessel.md).";
        await MitSitzungAsync(["sync", "--force"], "Vaultwarden ist nicht erreichbar. Bitte Netzwerk bzw. VPN prüfen und noch einmal versuchen");
        var treffer = Eintraege(await MitSitzungAsync(ListeBefehl, LesenFehlgeschlagen), UpdateSchluesselEintragName);
        if (treffer.Count != 1)
        {
            throw new TresorException(treffer.Count == 0
                ? Fehlt
                : $"Im Tresor gibt es {treffer.Count} Einträge „{UpdateSchluesselEintragName}“. Bitte in Vaultwarden prüfen und den falschen umbenennen.");
        }

        byte[]? seed = null;
        try
        {
            seed = Convert.FromBase64String(FeldWert(treffer[0], UpdateSchluesselFeld) ?? throw new TresorException(Fehlt));
            var schluessel = Updates.UpdateSignierschluessel.AusSeed(seed);
            if (FeldWert(treffer[0], UpdateOeffentlichFeld) is not { } oeffentlich || Convert.ToBase64String(schluessel.Oeffentlich) != oeffentlich.Trim())
            {
                schluessel.Dispose();
                throw new TresorException(
                    $"Im Eintrag „{UpdateSchluesselEintragName}“ passt das Feld „oeffentlich“ nicht zum geheimen Schlüssel. Es wurde nicht signiert.");
            }
            return schluessel;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            throw new TresorException($"Das Feld „privat“ im Eintrag „{UpdateSchluesselEintragName}“ ist kein gültiger Ed25519-Schlüssel (32 Byte, Base64).");
        }
        finally
        {
            if (seed is not null)
            {
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(seed);
            }
        }
    }

    public async Task SpeichernAsync(KundenDaten daten, Guid? erwarteteSchreibId)
    {
        var vorher = await EintragHolenAsync();
        if (vorher is null && erwarteteSchreibId is null)
        {
            await EintragAnlegenAsync();
            vorher = await EintragHolenAsync();
        }
        StandPruefen(vorher, erwarteteSchreibId);

        var json = daten.AlsJson();
        var (inhalt, schluessel) = AnhangVerschluesselung.Verschluesseln(json);
        await MitSitzungAsync(["create", "attachment", "--itemid", Id(vorher!)], SpeichernFehlgeschlagen,
            anhang: new BwAnhang(AnhangName(daten.SchreibId), inhalt));

        // Das Hochladen ändert das Änderungsdatum des Eintrags nicht und prüft es auch nicht. Deshalb hier noch
        // einmal vergleichen; ab diesem Stand lehnt der Server eine zwischenzeitliche Änderung ab.
        var aktuell = await EintragHolenAsync();
        StandPruefen(aktuell, erwarteteSchreibId);
        // Vor dem Umstellen prüfen: Danach wäre ein unlesbarer Anhang der gültige Stand.
        if (await InhaltHolenAsync(aktuell!, daten.SchreibId, schluessel) != json)
        {
            throw new TresorException("Die Kundendaten kamen beschädigt in Vaultwarden an. Es gilt weiter der alte Stand. Bitte freien Speicherplatz auf dem Server prüfen und noch einmal versuchen.");
        }

        aktuell!["fields"] = Felder(daten.SchreibId, schluessel, aktuell, erwarteteSchreibId);
        await MitSitzungAsync(["edit", "item", Id(aktuell)], SpeichernFehlgeschlagen, Kodiert(aktuell));

        StandPruefen(await EintragHolenAsync(), daten.SchreibId);
        await AlteAnhaengeLoeschenAsync(vorher!, erwarteteSchreibId);
    }

    private static void StandPruefen(JsonObject? eintrag, Guid? erwartet)
    {
        if (eintrag is null)
        {
            throw new TresorException(
                "Der Eintrag mit den Kundendaten ist nicht mehr im Tresor. Bitte in Vaultwarden im Papierkorb nachsehen und ihn wiederherstellen.");
        }
        if (Stand(eintrag) != erwartet)
        {
            throw new TresorKonfliktException();
        }
    }

    /// <summary>
    /// Der unmittelbare Vorgänger bleibt als Rückweg, falls der gültige Anhang auf dem Server oder in einer Sicherung fehlt.
    /// Gelöscht wird nur, was schon vor dem Speichern da war. Lädt ein anderer Rechner gerade hoch, scheitert
    /// dessen Änderung am Stand dieses Speicherns; sein Anhang wird nicht mehr gebraucht.
    /// </summary>
    private async Task AlteAnhaengeLoeschenAsync(JsonObject vorher, Guid? vorgaenger)
    {
        foreach (var (name, id) in Anhaenge(vorher))
        {
            var eigener = name.StartsWith(AnhangVorsilbe, StringComparison.Ordinal) && Guid.TryParseExact(name[AnhangVorsilbe.Length..], "N", out _);
            if (!eigener || (vorgaenger is { } v && name == AnhangName(v)))
            {
                continue;
            }
            try
            {
                await MitSitzungAsync(["delete", "attachment", id, "--itemid", Id(vorher)], "Alter Anhang nicht gelöscht");
            }
            catch (TresorException)
            {
                // Die Daten sind gespeichert und geprüft; den alten Anhang löscht das nächste Speichern.
                return;
            }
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

    private static List<JsonObject> Eintraege(BwErgebnis liste, string name = EintragName)
    {
        try
        {
            return JsonNode.Parse(liste.Ausgabe)!.AsArray().OfType<JsonObject>()
                .Where(e => e["name"]?.GetValue<string>() == name).ToList();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NullReferenceException)
        {
            throw UnlesbareAntwort();
        }
    }

    private static TresorException UnlesbareAntwort() =>
        new("Die Antwort der Bitwarden-CLI ist nicht lesbar. Bitte aktualisieren: winget upgrade Bitwarden.CLI");

    private async Task EintragAnlegenAsync()
    {
        var eintrag = new JsonObject
        {
            ["organizationId"] = null,
            ["folderId"] = null,
            ["type"] = TypSichereNotiz,
            ["name"] = EintragName,
            ["notes"] = "Wird vom HälpMi InstallCreator verwaltet. Bitte weder den Eintrag noch seine Anhänge von Hand ändern.",
            ["favorite"] = false,
            ["secureNote"] = new JsonObject { ["type"] = 0 },
            ["reprompt"] = 0,
            ["fields"] = new JsonArray(Feld(StandFeld, NochLeer)),
        };
        await MitSitzungAsync(["create", "item"], SpeichernFehlgeschlagen, Kodiert(eintrag));
    }

    private static string Kodiert(JsonObject eintrag) => Convert.ToBase64String(Encoding.UTF8.GetBytes(eintrag.ToJsonString()));

    private static JsonNode Feld(string name, string wert) =>
        new JsonObject { ["name"] = name, ["value"] = wert, ["type"] = TypTextfeld };

    /// <summary>Der Schlüssel des Vorgängers bleibt mit im Eintrag, sonst wäre dessen Anhang nicht mehr lesbar.</summary>
    private static JsonArray Felder(Guid stand, string schluessel, JsonObject bisher, Guid? vorgaenger)
    {
        var felder = new JsonArray(Feld(StandFeld, stand.ToString()), Feld(SchluesselFeld, schluessel));
        if (vorgaenger is { } v && FeldWert(bisher, SchluesselFeld) is { } alterSchluessel)
        {
            felder.Add(Feld(VorgaengerVorsilbe + StandFeld, v.ToString()));
            felder.Add(Feld(VorgaengerVorsilbe + SchluesselFeld, alterSchluessel));
        }
        return felder;
    }

    private static string? FeldWert(JsonObject eintrag, string name) =>
        (eintrag["fields"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(f => Text(f, "name") == name) is { } feld ? Text(feld, "value") : null;

    private static string? Text(JsonObject objekt, string name) =>
        objekt[name] is JsonValue wert && wert.TryGetValue<string>(out var text) ? text : null;

    private static string Id(JsonObject eintrag) => Text(eintrag, "id") ?? throw UnlesbareAntwort();

    private static string AnhangName(Guid schreibId) => $"{AnhangVorsilbe}{schreibId:N}";

    /// <returns>Kennung je Dateiname.</returns>
    private static Dictionary<string, string> Anhaenge(JsonObject eintrag)
    {
        var anhaenge = new Dictionary<string, string>();
        foreach (var anhang in (eintrag["attachments"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (Text(anhang, "fileName") is { } name && Text(anhang, "id") is { } id)
            {
                anhaenge[name] = id;
            }
        }
        return anhaenge;
    }

    /// <returns>null, solange noch nie Kundendaten gespeichert wurden.</returns>
    private static Guid? Stand(JsonObject eintrag)
    {
        var wert = FeldWert(eintrag, StandFeld);
        if (wert == NochLeer)
        {
            return null;
        }
        return Guid.TryParse(wert, out var stand) ? stand : throw KundenDaten.Beschaedigt();
    }

    /// <returns>Das JSON oder null, wenn Anhang oder Schlüssel fehlen oder beschädigt sind.</returns>
    private async Task<string?> InhaltHolenAsync(JsonObject eintrag, Guid stand, string? schluessel)
    {
        if (!Anhaenge(eintrag).TryGetValue(AnhangName(stand), out var anhangId) || schluessel is null)
        {
            return null;
        }
        var antwort = await MitSitzungAsync(["get", "attachment", anhangId, "--itemid", Id(eintrag), "--raw"],
            "Der Anhang mit den Kundendaten ließ sich nicht herunterladen. Bitte in Vaultwarden im Browser prüfen, ob das dort gelingt");
        return AnhangVerschluesselung.Entschluesseln(antwort.Ausgabe, schluessel);
    }

    private async Task<BwErgebnis> MitSitzungAsync(IReadOnlyList<string> argumente, string fehlertext, string? eingabe = null, BwAnhang? anhang = null)
    {
        var sitzung = _sitzung ?? throw new TresorException("Nicht angemeldet. Bitte den InstallCreator neu starten und anmelden.");
        var ergebnis = await bw.AusfuehrenAsync(argumente, new Dictionary<string, string> { ["BW_SESSION"] = sitzung }, eingabe, anhang);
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
