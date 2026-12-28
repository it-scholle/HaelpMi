# #411 Punkt 1: Auswahl und Zustand nicht nur über Farbe (#157, #271)

Wer nutzt das: **Admin** im Reiter „Alarm-Profile“ des Dashboards (Sender wählen, Empfänger zuordnen) und bei Gruppen („Mitglied“). Wer Farben schlecht unterscheidet oder einen Screenreader nutzt, muss jeden Zustand erkennen können.

## Heute (nur Farbe oder schwache Zeichen)
| Stelle | Zustand | heute |
|---|---|---|
| Empfängerliste | zugeordnet | grüner Zeilenhintergrund |
| Senderliste | wird gerade bearbeitet | blauer Zeilenhintergrund |
| Senderliste | hat schon Empfänger | fett + blauer Zähler (Zahl) |
| Übertragen-Modus | als Ziel gewählt | derselbe blaue Hintergrund |
| Gruppen / Mitglied | Mitglied | grün |
| Überschrift | „(grün = zugeordnet)“ | Erklärung über Farbe |

## Vorschlag

Jeder Zustand bekommt **ein Zeichen vor dem Namen** und eine **Form** (Rahmen/Balken); die Farbe bleibt als zusätzliche Hilfe. Das Zeichen steht immer an der gleichen Stelle (links, 16 px breit).

### Empfängerliste (zuordnen ja/nein)

```
Empfänger für den gewählten Sender (Haken = zugeordnet)
┌───────────────────────────────┐
│ [✔] Empfang                   │  ← zugeordnet: Haken im Kästchen, hellgrüner Hintergrund
│ [ ] Büro 204                  │  ← nicht zugeordnet: leeres Kästchen
│ [✔] Büro 205                  │
│ [ ] Sitzungsraum              │
└───────────────────────────────┘
```

- Kästchen 16 × 16 px, Rahmen 2 px `TextSecondary` (5,07 : 1 auf Weiß), Haken = bestehendes Icon `Icon.Check`.
- Screenreader: `AutomationProperties.Name` bleibt der Name, `ItemStatus` = „zugeordnet“ bzw. „nicht zugeordnet“. Liest: „Büro 205, zugeordnet“.
- Hintergrund hellgrün bleibt (Zusatz, nicht Träger). Die Überschrift nennt nur den Haken; Farben werden im Fenster nirgends erklärt.
- Listenname für den Screenreader: „Empfänger, 3 von 8 zugeordnet“.

### Senderliste (wählen, bearbeiten, hat Empfänger)

Drei Zustände unabhängig voneinander. Die Form unterscheidet sie:

```
Sender
┌───────────────────────────────┐
│ ▸ ③ Empfang                   │  ← wird bearbeitet: Pfeil ▸, 3 px Balken links, fett, Rahmen 2 px
│   ② Büro 204                  │  ← hat 2 Empfänger: Zähler, fett
│     Büro 205                  │  ← ohne Empfänger: nichts
└───────────────────────────────┘
Darunter (kleine Legende, immer sichtbar):
▸ wird bearbeitet     ③ Zahl = so viele Empfänger
```

- „Wird bearbeitet“: Pfeil nach rechts (neues Icon Lucide `chevron-right`, einmal aus der Bibliothek in `design/icons` übernehmen und im Katalog eintragen), 2-px-Rahmen in `Accent` um die Zeile, blauer Hintergrund bleibt. Beschriftung für Screenreader: `ItemStatus` = „wird bearbeitet“.
- Der Zähler ist eine Zahl (3) auf blauem Punkt (4,7 : 1, ok); in der Skizze steht ③ nur als Zeichen dafür. Er bekommt `ItemStatus` = „3 Empfänger“ bzw. „keine Empfänger“.
- Wichtig: Textfarbe auf dem hellblauen Hintergrund bleibt `TextPrimary` (13,5 : 1). Blaue Schrift (`Accent`) darauf würde nur 3,8 : 1 erreichen und wird nicht benutzt.

### Übertragen-Modus („Empfängerliste übertragen“)

Dieselbe blaue Markierung bedeutete hier „als Ziel gewählt“. Das bekommt **das Kästchen** (statt des Pfeils ▸), damit Pfeil nur „wird bearbeitet“ und Kästchen nur „ausgewählt“ heißt:

```
Sender anklicken, die dieselbe Empfängerliste bekommen sollen, dann übernehmen.   2 von 5 gewählt
┌───────────────────────────────┐
│ [✔] Büro 204                  │  ← als Ziel gewählt
│ [ ] Büro 205                  │
│ [ ] Sitzungsraum              │
└───────────────────────────────┘
        [ Abbrechen ]*   [ Auswahl übernehmen ]
```

- Einstieg: Knopf „Empfängerliste übertragen“ (per Tab erreichbar, Enter). Er ist nur aktiv, wenn ein Sender mit Empfängern gewählt ist.
- Folge zuerst, in der Zeile über der Liste: „Die vorhandene Empfängerliste der gewählten Sender wird ersetzt.“ (ANNAHME: ersetzt, nicht ergänzt; im Code prüfen.) Der Knopf „Auswahl übernehmen“ nennt die Zahl: „2 Sender übernehmen“.

- Der Sender, dessen Liste übertragen wird (Quelle), steht oben mit dem Text „Quelle: Empfang“ und ohne Kästchen.
- Der Zähler „2 von 5 gewählt“ ist Text in `TextSecondary`; er ändert sich bei jedem Klick und wird als Statusmeldung vorgelesen.

### Gruppen („Mitglied“, #157)

Gleiches Muster wie bei den Empfängern: `[✔] Mitglied` / `[ ] kein Mitglied`, Überschrift „(Haken = Mitglied)“.

### Tastatur
- Pfeil hoch/runter bewegt die Auswahl, **Leertaste** schaltet das Kästchen (Empfänger, Mitglied, Ziel). Enter wählt den Sender zum Bearbeiten.
- Fokusrahmen 2 px `Accent` zusätzlich außen (sichtbar auch auf dem blauen Bearbeitungs-Rahmen: der Fokus ist gestrichelt, der Bearbeitungsrahmen durchgezogen).

### Test (für Ticket)
UI-Automation liest den Zustand aus `ItemStatus` („zugeordnet“, „wird bearbeitet“, „als Ziel gewählt“); die Prüfung läuft ohne Farben.

### Überschrift-Texte (Vorschlag)
| Heute | Neu |
|---|---|
| Empfänger für den gewählten Sender (grün = zugeordnet) | Empfänger für den gewählten Sender (Haken = zugeordnet) |
