# Skizze: Stilles Update – zwei Toasts (Ticket 445)

Status: Skizze des UX/UI-Planers, umgesetzt in #445. Gebaut sind die Texte aus `UpdateTexts.resx` (Hannes' Wortlaut „Neue Version wird eingespielt“ / „Aktualisiert“, Platzhalter bis zur Freigabe); die Tabellentexte unten sind die ausführlichere Variante zur Auswahl.

## Wer, wann, wo
- Nutzer: Mitarbeitende an Windows-Arbeitsplätzen (User-Geräte), auch Admin-PCs. Kein Handy (WPF-Desktop-App); Desktop-Breite ist die einzige Form.
- Zweck: nur Information, dass kurz etwas passiert. Es gibt nichts zu bedienen, kein Klick nötig, kein Dialog.
- Ablauf: Toast 1 kurz vor dem Beenden des Agents, ca. 30 s Pause, Toast 2 nach dem Neustart.

## Elemente (Bestand wiederverwenden: `UpdateResultToastWindow`)
| Name | Inhalt (Platzhalter) | Symbol | Dauer |
|---|---|---|---|
| `ToastStart` | „HälpMi wird aktualisiert. Kurze Pause, etwa 30 Sekunden.“ | Icon.RefreshCw (neu aus Lucide, Katalog ergänzen) | 8 s, bleibt sichtbar bis der Agent endet |
| `ToastDone` | „HälpMi wurde aktualisiert.“ (Version nur im Log) | Icon.Check | 8 s |
| `ToastFailed` | „Update nicht möglich. HälpMi läuft wie bisher.“ | Icon.TriangleAlert | 10 s |
- Position: unten rechts im Arbeitsbereich, 16 px Rand, Einblenden 280 ms, Ausblenden 200 ms, wie heute.
- Kein Schließen-Button nötig (Hannes: kein Klick); bleibt als Option, falls Tastatur/Maus-Nutzer es wünschen. Fenster nimmt keinen Fokus (`ShowActivated=False`).
- Nie zwei Toasts gleichzeitig; ToastStart wird durch ToastDone/ToastFailed ersetzt, wenn er noch steht.

## Zustände
| Zustand | Verhalten |
|---|---|
| Kein Nutzer angemeldet | Kein Toast (niemand sieht ihn); Ergebnis nur im Log. |
| Alarm aktiv oder Sperrzeit | Kein Toast, nie über dem Alarm-Popup. Toast 1 entfällt dann; das Update beginnt ohnehin erst nach dem Alarm. Toast 2 wird bis Alarmende zurückgehalten, danach 1x gezeigt, wenn nicht älter als 10 Minuten. |
| Erfolg | ToastStart, danach ToastDone. |
| Rollback / Fehler | Nur Log. ToastFailed nur, wenn der Nutzer vorher ToastStart gesehen hat (sonst keine Meldung ohne Anlass). Der Lösungsweg „IT informieren“ steht im Dashboard, nicht im Toast. |
| Mehrere Monitore | Primärer Monitor, unten rechts. |
| RDP-Sitzung | Toast in der eigenen Sitzung des Nutzers; Agent läuft pro Sitzung, daher kein Toast in fremden Sitzungen. |
| Agent startet nicht nach 30 s | Kein Toast von Agent möglich; Dienst schreibt Log. |

## Barrierefreiheit
- Symbol plus Text, nie nur Farbe; weißer Text auf Toastfarbe, Kontrast mindestens 4,5:1 prüfen (Akzent `#0071E3` mit Weiß ca. 4,0:1, also dunklere Variante oder `ToastSuccessBackgroundBrush` verwenden).
- Screenreader: `AutomationProperties.Name` = Text, `LiveSetting=Polite` (kein Unterbrechen).
- Kein Fokusklau, kein Ton, keine Tastaturfalle; Fenster nicht in der Taskleiste.
- Animation respektiert „Animationen reduzieren“ (Windows-Einstellung): dann ohne Bewegung, nur Einblenden.
- Kurze Sätze, kein Fachbegriff, keine Zeit relativ („vor 2 Min.“).

## Design-System
- Farben nur aus `design/xaml/Design.xaml` (Toast-Brushes vorhanden); Ecken: Toast heute 14 px, Stil sagt 8 px (angleichen oder Ausnahme vermerken).
- Icons nur aus `design/` (Lucide): Check, TriangleAlert, X vorhanden; RefreshCw neu übernehmen und in `design/KATALOG.md` eintragen.

## Offene Fragen an Hannes
1. Texte der drei Toasts freigeben (Platzhalter oben).
2. Fehler-Toast: nur wenn Toast 1 gezeigt wurde (Empfehlung), oder nie?
3. Toast 2 nach Alarm nachholen (Empfehlung) oder verwerfen?
4. Version im Toast nennen oder nur im Log (Empfehlung: nur Log)?
5. Schließen-Button behalten (Empfehlung) oder ganz weglassen?
