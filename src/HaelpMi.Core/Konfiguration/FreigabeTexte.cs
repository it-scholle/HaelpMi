using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>
/// Alle Bildschirmtexte rund um Zulassen, Sperren und die Erstbestätigung. Wortlaut nach dem freigegebenen Mockup
/// (<c>docs/wissen/mockup-signierte-konfiguration.md</c>); die Fenster binden nur an diese Texte, damit Tests den Wortlaut festhalten
/// können. Laiensprache: kein „Konfiguration“, „Signatur“, „Schlüssel“ oder „Fingerabdruck“ außerhalb von „Technische Details“.
/// </summary>
public static class FreigabeTexte
{
    public const string TechnischeDetails = "Technische Details (für die IT)";

    public const string Protokollzeile = "Wird in den Änderungen vermerkt.";

    public const string Sorgfalt = "Bestätigen Sie nur, was stimmt: Sonst könnte ein fremder PC Alarme empfangen.";

    public const string SpaeterEntscheiden = "Später entscheiden";

    public const string WasBedeutetDas = "Was bedeutet das?";

    public const string EinleitungBestaetigen =
        "Bestätigen heißt: Sie sagen „Diese Einstellungen sind in Ordnung, so soll es gelten.“ " +
        "Verifizieren heißt: Sie sagen „Diesen PC kenne ich, er gehört zu uns.“ Im Zweifel verifizieren Sie nichts – der Alarm funktioniert trotzdem.";

    public const string EinleitungSorgfalt =
        "Warum die Sorgfalt? Wenn Sie hier etwas bestätigen, das nicht stimmt, kann ein fremder PC Einstellungen oder Alarme empfangen.";

    public const string NurMitAdminRechten = "Verifizieren und Sperren geht nur an einem PC mit Admin-Rechten.";

    public const string KennenSieDiesePcs =
        "Vergleichen Sie die Prüfwörter mit der Anzeige am PC:";

    public const string SpalteVerifiziert = "Verifiziert";

    /// <summary>Kleine Erklärung zur Spalte (fokussierbarer Hinweis); ersetzt die frühere Sorgfalt-Erklärung im Fenster. ANNAHME: Wortlaut Platzhalter.</summary>
    public const string SpalteVerifiziertErklaerung =
        "Verifiziert: PC mit den Codes am Bildschirm abgeglichen. Der Alarm funktioniert auch ohne Verifizierung.";

    public const string GeraetVerifizieren = "Gerät verifizieren";

    /// <summary>ANNAHME: Wortlaut Platzhalter; sagt nur, wo die Codes stehen.</summary>
    public const string AmPcStehenDiePruefwoerter = "Die Codes finden Sie am PC: HälpMi-Symbol unten rechts neben der Uhr → „Gerät verifizieren“.";

    /// <summary>ANNAHME: Wortlaut Platzhalter (Nutzertester); sagt der Person am PC, wozu die Codes da sind.</summary>
    public const string VerifizierenHinweisAmPc = "Nur nötig, wenn Ihre IT danach fragt. Lesen Sie ihr die Wörter vor. Hier ändert sich nichts.";

    public const string Bestaetigen = "Bestätigen";

    public const string Schliessen = "Schließen";

    public const string VollstaendigePruefsumme = "Vollständige Prüfsumme";

    /// <summary>ANNAHME: Wortlaut Platzhalter.</summary>
    public const string CodesNochNichtSichtbar = "Bestätigen geht erst, wenn die Codes angezeigt werden.";

    /// <summary>ANNAHME: Wortlaut Platzhalter.</summary>
    public const string VerifizierenOhneAusweis = "Für diesen PC gibt es noch keine Codes. Der Alarm funktioniert unverändert. Bitte wenden Sie sich an Ihre IT.";

    public const string ErneutVersuchen = "Erneut versuchen";

    public const string NeuAufgesetztBestaetigung = "Ich habe geprüft, dass dieser PC neu aufgesetzt wurde.";

    public const string PcAdresseHilfe = "Damit findet das Netz diesen PC. Sie müssen sie nicht kennen; Ihre IT erkennt den PC daran.";

    public const string PcAntwortetNicht =
        "Dieser PC antwortet gerade nicht. Der Alarm ist davon nicht betroffen. Bitte versuchen Sie es erneut, wenn der PC eingeschaltet ist.";

    public const string SammelNurBisFuenf = "Bei mehr als 5 Geräten bitte einzeln verifizieren – so prüfen Sie jedes Gerät.";

    public const int MaxSammelzulassung = 5;

    public const string TitelErstbestaetigung = "Vorhandene Einstellungen bestätigen (einmalig)";

    public const string ErstbestaetigungAblauf =
        "Danach gelten Ihre Einstellungen nur noch, wenn ein PC mit Admin-Rechten sie bestätigt hat. Der Alarm funktioniert während und nach der Bestätigung " +
        "unverändert weiter. Diese Bestätigung brauchen Sie nur dieses eine Mal; danach bestätigt dieser PC Ihre Änderungen von selbst.";

    public const string ErstbestaetigungListenHinweis = "Was Sie jetzt bestätigen (jede Liste einmal aufklappen):";

    public const string ErstbestaetigungKennenSie =
        "Kommen Ihnen diese Zahlen bekannt vor? Wenn nicht, fragen Sie vor dem Übernehmen Ihre IT.";

    public const string NichtsAendern = "Nichts ändern";

    public const string EinstellungenUebernehmen = "Diese Einstellungen übernehmen";

    public const string KeineEintraege = "Keine Einträge";

    public const string TitelGeraetVeraendert = "Gerät hat sich verändert";

    public const string GeraetSperren = "Gerät sperren";

    public const string NeuesGeraetZulassen = "Neues Gerät verifizieren …";

    public const string WarnungAnsehen = "Warnung ansehen";

    public const string TitelWiederZulassen = "Gesperrten PC wieder verifizieren";

    public const string IrgendwoVeraendertErklaerung =
        "Das ist normal, wenn der PC neu aufgesetzt wurde. Es kann aber auch ein fremdes Gerät sein, das sich als dieser PC ausgibt. " +
        "Fragen Sie im Zweifel Ihre IT, bevor Sie etwas verifizieren.";

    public const string ImZweifelSperren = "Im Zweifel: sperren – Sie können es später wieder verifizieren.";

    public const string SperrRueckfrage = "Dieser PC bekommt keine Alarme und keine Einstellungen mehr, bis Sie ihn wieder verifizieren.";

    public static string Anzeigename(FreigabeZustand zustand) => zustand switch
    {
        FreigabeZustand.Zugelassen => "verifiziert",
        FreigabeZustand.NochNichtZugelassen => "noch nicht verifiziert",
        FreigabeZustand.GeraetVeraendert => "Gerät hat sich verändert",
        FreigabeZustand.Gesperrt => "gesperrt",
        _ => "Admin-PC",
    };

    /// <summary>Name für den Screenreader; ersetzt das Symbol (Haken, Ausrufezeichen, Kreuz), das nie allein Information trägt.</summary>
    public static string Symbolname(FreigabeZustand zustand) => zustand switch
    {
        FreigabeZustand.Zugelassen or FreigabeZustand.AdminGeraet => "bestätigt",
        FreigabeZustand.NochNichtZugelassen => "noch nicht bestätigt",
        FreigabeZustand.GeraetVeraendert => "Gerät hat sich verändert",
        _ => "gesperrt",
    };

    /// <summary>Beschriftung des Knopfs in der Spalte „Verifiziert“; leer, wenn es für den Zustand keinen gibt.</summary>
    public static string Aktionsknopf(FreigabeZustand zustand, string geraetename) => zustand switch
    {
        FreigabeZustand.NochNichtZugelassen => $"{geraetename} verifizieren …",
        FreigabeZustand.GeraetVeraendert => WarnungAnsehen,
        FreigabeZustand.Gesperrt => $"{geraetename} wieder verifizieren …",
        _ => string.Empty,
    };

    /// <summary>Kurzfassung des Knopftexts für die Liste (der Gerätename steht schon in der Zeile); <see cref="Aktionsknopf"/> bleibt der Name für Screenreader.</summary>
    public static string AktionsknopfKurz(FreigabeZustand zustand) => zustand switch
    {
        FreigabeZustand.NochNichtZugelassen => "Verifizieren …",
        FreigabeZustand.GeraetVeraendert => WarnungAnsehen,
        FreigabeZustand.Gesperrt => "Wieder verifizieren …",
        _ => string.Empty,
    };

    /// <summary>Hinweis über der Geräteliste; der erste Satz nennt immer die Auswirkung auf den Alarm. <c>null</c>, wenn nichts zu sagen ist.</summary>
    public static FreigabeHinweis? Hinweis(int offen, int veraendert)
    {
        if (veraendert > 0)
        {
            var geraete = veraendert == 1 ? "1 Gerät hat sich verändert" : $"{veraendert} Geräte haben sich verändert";
            return new FreigabeHinweis(
                true,
                $"Achtung: {geraete}. Der Alarm funktioniert dort weiter, bis Sie das Gerät sperren. {ImZweifelSperren}");
        }

        if (offen > 0)
        {
            var geraete = offen == 1 ? "1 Gerät ist" : $"{offen} Geräte sind";
            return new FreigabeHinweis(
                false,
                $"Der Alarm funktioniert auf allen Geräten. {geraete} noch nicht verifiziert.");
        }

        return null;
    }

    public static string SammelKnopf(int anzahl) => $"Alle angezeigten verifizieren ({anzahl})";

    public static string SammelTitel(int anzahl) => anzahl == 1 ? "1 PC verifizieren" : $"{anzahl} PCs verifizieren";

    public static string SammelBestaetigen(int anzahl) => anzahl == 1 ? "Diesen PC verifizieren" : $"Diese {anzahl} PCs verifizieren";

    public static string ZulassenTitel(string geraetename) => $"{geraetename} verifizieren";

    public static string WiederZulassenKnopf(string geraetename) => $"{geraetename} wieder verifizieren";

    /// <summary>Kontaktzeile für Kunden ohne eigene IT; ohne hinterlegten Kontakt der Verweis auf die Installationsunterlagen.</summary>
    public static string OhneEigeneIt(string? kontakt) =>
        string.IsNullOrWhiteSpace(kontakt)
            ? "Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation."
            : $"Haben Sie keine eigene IT, wenden Sie sich an {kontakt.Trim()}.";

    public static string ZulassenFehlgeschlagen(string geraetename, string? kontakt) =>
        $"Verifizieren ist fehlgeschlagen. {geraetename} ist noch nicht verifiziert. Der Alarm funktioniert unverändert. Bitte versuchen Sie es noch einmal. " +
        $"Klappt es wieder nicht, wenden Sie sich an Ihre IT. {OhneEigeneIt(kontakt)}";

    public static string WiederZulassenFehlgeschlagen(string geraetename) =>
        $"Verifizieren ist fehlgeschlagen. {geraetename} bleibt gesperrt.";

    public static string SperrenFehlgeschlagen(string geraetename, string? kontakt) =>
        $"Sperren ist fehlgeschlagen. {geraetename} ist noch nicht gesperrt. Bitte versuchen Sie es noch einmal. " +
        $"Klappt es wieder nicht, wenden Sie sich an Ihre IT. {OhneEigeneIt(kontakt)}";

    public static string SammelFehlgeschlagen(IReadOnlyList<string> fehlgeschlagen, IReadOnlyList<string> zugelassen)
    {
        var text = $"Verifizieren ist fehlgeschlagen für: {string.Join(", ", fehlgeschlagen)}.";
        if (zugelassen.Count > 0)
        {
            text += $" {string.Join(", ", zugelassen)} {(zugelassen.Count == 1 ? "wurde" : "wurden")} verifiziert.";
        }

        return text + " Der Alarm funktioniert unverändert.";
    }

    public static string SammelErneutKnopf(IReadOnlyList<string> fehlgeschlagen) => $"Für {string.Join(", ", fehlgeschlagen)} erneut versuchen";

    public static string GesperrtVon(string geraetename, string raum, DateTimeOffset? seit, string? admin)
    {
        var wann = seit is { } z ? $" am {z.ToLocalTime():dd.MM.yyyy}" : string.Empty;
        var wer = string.IsNullOrWhiteSpace(admin) ? string.Empty : $" von {admin}";
        var ort = string.IsNullOrWhiteSpace(raum) ? string.Empty : $" ({raum})";
        return $"{geraetename}{ort} wurde{wann}{wer} gesperrt.";
    }

    /// <summary>Meldungen nach Mockup Abschnitt 5; jede nennt zuerst die Auswirkung auf den Alarm und dann einen Weg.</summary>
    public static string KannNichtSpeichern(string? kontakt) =>
        "Ihre Änderung wurde nicht gespeichert. Der Alarm funktioniert unverändert. Bitte wenden Sie sich an Ihre IT. " + OhneEigeneIt(kontakt);

    public static string KannNichtSpeichernTechnik(string? erwartetesKonto) =>
        "Dieser PC kann nicht signieren. Dashboard mit dem Windows-Konto öffnen, das bei der Installation als Admin bestätigt wurde" +
        (string.IsNullOrWhiteSpace(erwartetesKonto) ? string.Empty : $" (erwartet: {erwartetesKonto})") +
        ", oder den Admin-Installer erneut ausführen (Reparatur).";

    public static string VonGesperrtemPc(string pcName, DateTimeOffset? zuletzt) =>
        "Der Alarm funktioniert unverändert. Die aktuellen Einstellungen wurden an einem PC gespeichert, der inzwischen gesperrt ist " +
        $"({pcName}, zuletzt am {(zuletzt is { } z ? z.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "unbekannt")}). " +
        "Dieser PC darf keine Einstellungen mehr ändern. Schauen Sie sich die Änderungen an, die von ihm stammen, bevor Sie neu speichern.";

    public const string VonGesperrtemPcKnopf = "Änderungen ansehen";

    public const string VonGesperrtemPcTechnik = "Auf einem gültigen PC mit Admin-Rechten speichern, damit die Einstellungen neu signiert werden.";

    public static string NochNichtAktualisiert(int anzahl) =>
        "PCs, die noch nicht auf die neue Version aktualisiert sind, bekommen diese Änderung erst nach ihrem Update. " +
        $"Der Alarm funktioniert dort mit dem bisherigen Stand weiter. Betroffen: {anzahl} {(anzahl == 1 ? "PC" : "PCs")}.";

    public const string NochNichtAktualisiertTechnik =
        "Die Einstellungen überschreiten 8 KiB für Geräte mit Version 0.46.1; diese behalten ihren alten Stand, bis sie aktualisiert sind.";

    /// <summary>Titel einer Zeile in der Liste aller Änderungen für Zulassen und Sperren.</summary>
    public static string Aktionstext(DeviceApprovalAction aktion) => aktion switch
    {
        DeviceApprovalAction.Approve => "PC verifiziert",
        DeviceApprovalAction.Block => "PC gesperrt",
        DeviceApprovalAction.Unblock => "PC wieder verifiziert",
        DeviceApprovalAction.ApproveNewKey => "Neues Gerät verifiziert",
        DeviceApprovalAction.Delete => "PC endgültig gelöscht",
        _ => "Änderung",
    };
}

/// <summary>Hinweis über der Geräteliste. <paramref name="Achtung"/> heißt: eigene Warnung, ganz oben und nicht wegklickbar.</summary>
public sealed record FreigabeHinweis(bool Achtung, string Text);

/// <summary>Zustand eines Geräts in der Spalte „Verifiziert“.</summary>
public enum FreigabeZustand
{
    Zugelassen,
    NochNichtZugelassen,
    GeraetVeraendert,
    Gesperrt,

    /// <summary>PCs mit Admin-Rechten werden nicht über das Verzeichnis zugelassen; ihre Rolle folgt aus dem Ausweis.</summary>
    AdminGeraet,
}

/// <summary>Texte der Prüfanzeige (Umschalter „Wörter | Emojis | Zeichen“) im Agent.</summary>
public static class PruefanzeigeTexte
{
    public const string Umschalter = "Darstellung der Prüfwörter";

    public const string Woerter = "Wörter";

    public const string Emojis = "Emojis";

    public const string Zeichen = "Zeichen";

    public const string Pruefwoerter = "Prüfwörter";

    public const string Version = "Version";

    public const string Kopieren = "Kopieren";

    public static string Beschriftung(PruefAnsicht ansicht) => ansicht switch
    {
        PruefAnsicht.Emojis => Emojis,
        PruefAnsicht.Zeichen => Zeichen,
        _ => Woerter,
    };

    /// <summary>Name der Anzeige für den Screenreader, z. B. „Prüfwörter: Birne, Wolke, …“.</summary>
    public static string Lesename(Fingerabdruck fingerabdruck, PruefAnsicht ansicht) =>
        $"{(ansicht == PruefAnsicht.Zeichen ? "Vollständige Prüfsumme, Ende" : Pruefwoerter)}: {Pruefdarstellung.Sprechtext(fingerabdruck, ansicht)}";
}
