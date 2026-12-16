# #396 Rest: Link zu den Lizenzen der Fremdsoftware im Info-Fenster

Wer nutzt das: **Admin und Mitarbeiter**, selten: Wer prüfen will, welche fremde Software in HälpMi steckt (Pflicht aus Lizenzen wie MIT/BSD/Apache). Zweck: Lizenztexte und Urhebervermerke einsehen.

## Welches Fenster?
Im Code gibt es zwei: **„Über HälpMi“** (`AboutWindow`: Version, Kundennummer, Hersteller) und **„Info zu diesem PC“** (`InfoWindow`: Geräteprüfung/Prüfnummer, technisch). Der Ticket-Text sagt „Info-Fenster“. Empfehlung: **„Über HälpMi“**, weil dort Herkunft und Hersteller stehen und es für Mitarbeiter gedacht ist; „Info zu diesem PC“ ist für die IT. Entscheidung für Hannes (zwei Skizzen unten, eine genügt).

## Skizze A: „Über HälpMi“ (empfohlen)

```
┌─ Über HälpMi ────────────────────────┐
│              HälpMi                  │
│          Version 1.0.1               │
│ ──────────────────────────────────── │
│ KUNDENNUMMER                         │
│ 12345 (Beispiel)                     │
│ ──────────────────────────────────── │
│ Eine Software von IT-Scholle         │
│ Hannes Scholz                        │
│                                      │
│ Hinweise zu Fremdsoftware           │  ← Link (unterstrichen, Akzentblau), zweiter Tab-Stopp
│                                      │
│                     [ Schließen ]*   │
└──────────────────────────────────────┘
```

## Skizze B: „Info zu diesem PC“
Unter dem Bereich „Technische Details (für die IT)“, vor „Schließen“: derselbe Link in derselben Form.

Das Wort „Lizenzen“ allein wäre doppelt belegt (HälpMi-Lizenz des Kunden); deshalb „Fremdsoftware“. Der Link steht unter einem kleinen Erklärtext (`About.Licenses.Hint`). „Über HälpMi“ erreicht man über das Tray-Symbol und das Dashboard-Menü „Über HälpMi“ (Zugang laut bestehender Oberfläche).

## Verhalten
- Link: unterstrichen und mit Textform (nicht nur blau), Name für Screenreader „Lizenzen der verwendeten Software anzeigen“, mit Tab erreichbar, Enter/Leertaste öffnet. Kontrast: Akzentblau #0071E3 auf Weiß 4,70 : 1.
- Klick öffnet die Datei `{Programmordner}\Lizenzen\THIRD-PARTY-NOTICES.txt` im Standard-Textprogramm (Editor). Kein eigenes Fenster (nichts Neues zu bauen und zu pflegen).
- ANNAHME: Die Datei wird als `.txt` ausgeliefert, damit jeder PC sie öffnen kann. Sonst Endung anpassen.
- Fokus nach dem Klick bleibt im Fenster; unter dem Link erscheint kurz „Wird geöffnet…“ (nur wenn es länger als eine Sekunde dauert).

## Fehlerfall: Datei fehlt oder lässt sich nicht öffnen
Unter dem Link, nicht als Dialog (der Link-Klick ist harmlos). Er wird als Statusmeldung für Screenreader vorgelesen (`LiveSetting` = Polite). Er weicht bewusst vom Aufbau aus `411-3` ab, weil keine Aktion mit Folgen scheitert:

```
Die Datei konnte nicht geöffnet werden.
Wenden Sie sich bitte an Ihre IT.
```
(Endgültiger Text unten in der Tabelle: nur „Wenden Sie sich an Ihre IT“, kein „neu installieren“, das können Mitarbeiter nicht.) Text in `TextPrimary` mit Symbol „Achtung“, nicht nur rot.

## Texte
| Schlüssel | Text |
|---|---|
| `About.Licenses.Link` | Hinweise zu Fremdsoftware |
| `About.Licenses.Hint` | Zeigt, welche fremden Programmteile in HälpMi stecken und unter welcher Lizenz. Sie müssen nichts tun. Die Datei ist auf Englisch. |
| `About.Licenses.Name` | Hinweise zu Fremdsoftware und ihren Lizenzen anzeigen |
| `About.Licenses.Missing` | Die Datei konnte nicht geöffnet werden. Wenden Sie sich bitte an Ihre IT. (Für die IT: Sie liegt im Ordner „Lizenzen“ im Programmordner.) |

## Hinweise für Entwickler
- Der Link ist ein `Button` im Link-Stil (kein `Hyperlink` in einem `TextBlock`, der per Tab schlecht erreichbar ist).
- Die Dateiinstallation und die Installerprüfung gehören zu #396 selbst (nicht Teil dieser Skizze).
