# UX-Skizze Ticket 437, Punkte 5 bis 7: „Verifiziert“, „Gerät verifizieren“

Stand: umgesetzter Stand auf `feature/437-verifizieren`, geprüft gegen AGENTS.md Teil A „UI“ und „Design-System“. Ersetzt Abschnitt 3 und 4a von `docs/wissen/mockup-signierte-konfiguration.md`. Wortlaute mit ANNAHME in `FreigabeTexte.cs` sind Platzhalter.

## Wer nutzt was wofür

| Wer | Gerät | Aufgabe |
|---|---|---|
| Admin | Desktop (WPF, Maus und Tastatur) | Im Dashboard sehen, welche PCs verifiziert sind; einen PC verifizieren oder wieder verifizieren. |
| Mitarbeiter am PC (auch auf Zuruf des Admins) | Arbeitsplatz-PC, Tray | Dem Admin die Codes dieses PCs vorlesen oder zeigen. |

Es gibt keine Mobil- oder Web-Oberfläche (Teil B „Abweichungen“); Breite ist fest (460 bzw. 540 px).

## 1. Spalte „Verifiziert“ (Dashboard > Geräte / Lizenz)

```
Geräte                          Raum        Verifiziert (?)
[x] PC-Empfang  ...             Empfang     verifiziert
[ ] PC-Archiv   ...             Archiv      nicht verifiziert  [Verifizieren]
                                  (?) -> Popup: kurze Erklärung
```

- Element: `VerifiziertSpaltenkopf` (Text), `VerifiziertHilfeKnopf` (ToggleButton „?“), Popup mit `VerifiziertHilfeText`.
- Popup statt Tooltip, damit per Tab/Enter/Leertaste erreichbar. Schließt bei Klick daneben.
- Zustände: keine Geräte (leere Liste, Kopf bleibt), ein Gerät, viele Geräte (ScrollViewer). Status wird als Text gezeigt, nie nur als Farbe.

## 2. Tray-Menü am PC

```
HälpMi-Symbol
  Info                 -> Fenster: Rechnername, Version, [Schließen]
  Gerät verifizieren   -> Fenster "Gerät verifizieren"
```

Fenster `VerifizierenWindow` (Desktop, mittig, 460 px):

```
Gerät verifizieren
PC-NAME
------------------------------
[Prüfwörter / Codes  (Pruefanzeige, Ansicht umschaltbar)]
Vollständige Prüfsumme:
[ 1234 5678 ... ]  (schreibgeschützt, markierbar)
[Kopieren]   Kopiert.
                                   [Schließen]
```

- Zustände: mit Ausweis (Codes), ohne Ausweis (nur Hinweis `VerifizierenOhneAusweis` mit Lösungsweg „IT“, Codes und Prüfsumme ausgeblendet), Kopieren fehlgeschlagen (Hinweis Strg+C). Offline: unkritisch, alles lokal.
- „Schließen“ ist Standard, Abbruch und hat den Fokus.

## 3. Admin-Fenster „<Name> verifizieren“

```
[Fehlerrahmen, nur im Fehlerfall: ✖ Text]
Gerät: PC-Archiv / Raum: Archiv / Angemeldeter Nutzer: M. Muster
Die Codes finden Sie am PC: HälpMi-Symbol ... -> „Gerät verifizieren“.
[Prüfwörter / Codes]
Vollständige Prüfsumme: [....]  [Kopieren]
[Schließen]                               [Bestätigen]
```

- Wieder-Verifizieren eines gesperrten PCs, Ausweis geändert: zusätzlich Block „Der Ausweis dieses PCs hat sich seit dem Sperren geändert“ mit alten und neuen Codes und Haken „neu aufgesetzt“. „Bestätigen“ bleibt gesperrt, bis der Haken gesetzt ist.
- Keine Vorbelegung, keine Ja/Nein-Auswahl, keine Auswahl „Gerät nicht erreichbar“.
- Zustände: Codes sichtbar (Bestätigen aktiv), Codes nicht sichtbar (Bestätigen gesperrt, Grund `CodesNochNichtSichtbar`), läuft (Fenster nicht schließbar), Fehler (Rahmen oben, Knopf wird „Erneut versuchen“, technischer Text darunter), offline = derselbe Fehlerpfad.

## Barrierefreiheit

- Tastatur: Tab-Reihenfolge von oben nach unten; Fokus startet auf „Schließen“ (sicher); Esc = Schließen.
- Screenreader: Fenstername, Wert-Zeilen („Raum: Archiv“), Prüfsummen-Feld und Kopieren-Knopf haben Namen; Fehlertext ist Live-Region (assertive).
- Nicht nur Farbe: Fehler = Rahmen + ✖ + Text.

## Abgleich AGENTS.md „UI“

- Schlicht, wenig Text, eine Stelle je Thema: erfüllt (Ticket-Vorgabe „nur wo die Codes stehen, dann Bestätigen oder Schließen“).
- Gefährliche Aktion mit klarer Bestätigung: „Bestätigen“ ist bewusst und nur mit sichtbaren Codes möglich; folgenloses „Schließen“ ist Standard: erfüllt.
- Rückmeldung jeder Aktion (Kopiert./Fehler): erfüllt, siehe Auffälligkeiten zu Live-Region.
- WCAG 2.2 AA: teilweise, siehe unten.
- Nur Bausteine aus dem Design-System: teilweise (Glyph „✖“, feste Größen).

## Auffälligkeiten / Empfehlungen

1. `AdminDashboardWindow.xaml`, `VerifiziertHilfeKnopf`: nur `AutomationId`, kein `AutomationProperties.Name`; Screenreader liest „?“. Name „Erklärung zur Spalte Verifiziert“ setzen.
2. Gleicher Knopf ist 20x20 px; WCAG 2.2 (2.5.8) verlangt mindestens 24x24 px.
3. Popup: Esc und Fokus-Rückgabe an den Knopf prüfen; der Inhalt ist nicht fokussierbar, Screenreader liest ihn ggf. nicht. Erklärung zusätzlich als `AutomationProperties.HelpText` am Knopf.
4. Kopfzeile der Spalte sitzt in eigenem Grid mit fester Breite (150 / MinWidth 230); Ausrichtung mit der Zeilenvorlage fragil, bei Schriftgrad- oder DPI-Änderung prüfen (Desktop-Screenshots).
5. `ZulassenWindow.xaml`: „Bestätigen“ gesperrt, Grund nur als `ToolTip` und HelpText. Per Tastatur nicht sichtbar. Grund (`CodesNochNichtSichtbar`, fehlender Haken „neu aufgesetzt“) als sichtbaren Text neben dem Knopf zeigen.
6. Fehler: Fokus wird beim Fehler nicht zum Fehlerrahmen bewegt; bei langem Inhalt im ScrollViewer kann er außerhalb des Sichtbereichs liegen. `BringIntoView` und Fokus auf „Erneut versuchen“.
7. `FehlerTechnik` zeigt rohe `ex.Message` (nicht lokalisiert, evtl. unverständlich); besser einklappbar „Technische Details“ oder ins Betriebs-Log, Nutzertext nennt schon den Lösungsweg.
8. Texte im Code statt in `FreigabeTexte`: „Kopiert.“, „Kopieren hat nicht geklappt …“ (in beiden Fenstern doppelt), „Bei der Sperre:“, „Jetzt gemeldet:“, „Gerät:“, „Raum:“, „Angemeldeter Nutzer:“, XAML-Text „Der Ausweis dieses PCs hat sich …“. Zentralisieren, Kopieren-Block als gemeinsames Steuerelement.
9. `VerifizierenWindow`: „Kopiert.“ ist keine Live-Region; Screenreader meldet die Rückmeldung nicht. `LiveSetting=Polite` setzen (auch in `ZulassenWindow`).
10. Glyph „✖“ im Fehlerrahmen ist kein Design-System-Icon (Lucide, `design/KATALOG.md`); durch katalogisiertes Icon (z. B. `circle-x`) ersetzen.
11. Wieder-Verifizieren mit geändertem Ausweis zeigt alte und neue Codes plus Haken: viel Text gegenüber der Ticket-Vorgabe; vertretbar, aber Texte kürzen und den Block nur bei geändertem Ausweis zeigen (so umgesetzt).
12. Alle Texte mit ANNAHME-Marker (`SpalteVerifiziertErklaerung`, `AmPcStehenDiePruefwoerter`, `CodesNochNichtSichtbar`, `VerifizierenOhneAusweis`) vor Release klären, in `docs/STATUS.md` unter „Offene Annahmen“ führen.
13. Nutzergruppen-Tester (AGENTS.md „Tests“) vor Release: Admin (Verifizieren verständlich?) und Mitarbeiter am PC (findet er „Gerät verifizieren“, weiß er, was vorzulesen ist?).
