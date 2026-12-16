# #411 Punkt 2: Kontrast der Knöpfe (weiße Schrift mindestens 4,5 : 1)

Berechnet nach WCAG (relative Luminanz). Die Schrift ist Weiß (#FFFFFF). Quelle der heutigen Werte: `design/xaml/Design.xaml`. HälpMi-Blau (`AccentColor` #0071E3, 4,70 : 1) bleibt unverändert.

## Messung und Vorschlag

| Schlüssel | Verwendung (Beispiele) | heute | Kontrast | Vorschlag | Kontrast neu |
|---|---|---|---|---|---|
| `SuccessColor` | „Auswahl übernehmen“ | #34C759 | 2,22 | **#1D7A32** | 5,41 |
| `WarningColor` | Warnhinweise, Banner | #FF9500 | 2,20 | **#A85A00** (Variante B unten) | 5,09 |
| `OnMyWayButtonColor` | „Bin unterwegs“ im Alarm | #27AE60 | 2,87 | **#1E8449** (gleicher Wert wie `ToastSuccessAccentColor`) | 4,72 |
| `DangerColor` | Warnleiste Lizenz, Fehler-Toast | #FF3B30 | 3,55 | **#C62828** | 5,62 |
| `AlarmCloseButtonColor` | „Schließen“ im Alarm | #2E86C1 | 3,97 | **#1F6EA3** | 5,50 |
| `AccentColor` (bleibt) | Hauptknöpfe | #0071E3 | 4,70 | unverändert | 4,70 |

Bereits ausreichend und unverändert: `AlarmColor` #C0392B (5,44), `ExportButtonColor` #2471A3 (5,30), `SlateButtonColor` #2C3E50 (10,98), `AdminButtonColor` #8E44AD (5,87).

## Gedrückt/Hover
Die Zustände „gedrückt“ und „Maus darüber“ sollen dunkler sein als der Grundwert, nie heller. Vorschlag (alle mindestens 6,4 : 1):

| Grundfarbe | gedrückt | Kontrast |
|---|---|---|
| Erfolg #1D7A32 | #165F26 | 7,78 |
| Gefahr #C62828 | #A31F1F | 7,57 |
| Schließen #1F6EA3 | #185A85 | 7,39 |
| Warnung #A85A00 | #8A4A00 | 6,86 |
| Bin unterwegs #1E8449 | #1E6B2E | 6,57 |
| Akzent #0071E3 | #005BBF (besteht) | 6,46 |

„Maus darüber“ nimmt denselben dunkleren Wert wie „gedrückt“ (eine Stufe, kein dritter Farbton).

## Entscheidung für Hannes: Warnung (Orange)
Orange #FF9500 ist mit Weiß nicht lesbar. Zwei Wege:

- **A (empfohlen):** `WarningColor` wird #A85A00 (dunkles Bernstein, 5,09 : 1; wirkt bräunlicher als das heutige Orange, das Warnsymbol und der Text „Achtung“ tragen die Bedeutung). Eine Änderung, gilt überall (Knöpfe, Rahmen, Symbole auf Weiß erreichen so auch die 3 : 1 für Symbole; #FF9500 schafft auf Weiß nur 2,2 : 1).
- **B:** `WarningColor` bleibt Orange #FF9500, Schrift auf Orange wird **dunkel** (#1D1D1F, 7,65 : 1). Auffälliger, aber Rahmen und Symbole in Orange auf Weiß bleiben unter 3 : 1 und brauchen ohnehin einen dunkleren Wert. Zwei Werte statt einem.

## Wirkung auf andere Stellen (vor dem Bauen prüfen lassen)
Diese Schlüssel werden auch als Rahmen, Symbol oder Hintergrund benutzt (33 Fundstellen in `src`). Alle Vorschläge sind **dunkler**, also mindestens so gut lesbar wie vorher. Zu prüfen:
- Hellgrüne Zeilen (`SuccessLightColor` #D6F5DD) mit grüner Schrift: #1D7A32 darauf nur 4,63 : 1; dort bleibt die Schrift `TextPrimary` (14,4 : 1).
- Orange Rahmen im Updates-Reiter und im Fenster „Erstbestätigung“ werden dunkler; das reicht für 3 : 1.
- Zustände „deaktiviert“ sind vom 4,5-Kontrast ausgenommen, sollen aber nicht nur über Farbe erkennbar sein (graue Schrift **und** Knopf nicht fokussierbar, Tooltip/Hilfetext erklärt warum).

## Ähnliche Töne
Schließen-Blau #1F6EA3, Export-Blau #2471A3 und Akzent #0071E3 liegen nah beieinander, ebenso Gefahr-Rot #C62828 und Alarm-Rot #C0392B. Sie kommen nie im selben Fenster als Alternativen nebeneinander vor; die Knöpfe unterscheiden sich durch Beschriftung und Stellung. Die Auswahl in `411-1` hängt an Form, nicht an diesen Farben.

## Nicht nur Farbe
Auch Knöpfe bleiben über Beschriftung eindeutig („Bin unterwegs“, „Schließen“). Keine Knopfbedeutung hängt an der Farbe.

## Prüfung
Kontrastrechner im Test: Ein Unit-Test liest `Design.xaml` und prüft für jedes Paar „Hintergrund/Schriftfarbe“ eine Liste von mindestens 4,5 : 1.
