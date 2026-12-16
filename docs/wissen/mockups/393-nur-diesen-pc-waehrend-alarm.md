# #393: „Nur diesen PC aktualisieren“ während eines Alarms

Wer nutzt das: ein **Admin** (Person, die Einstellungen pflegt) am eigenen Admin-PC, Reiter „Updates“, Schritt 2. Selten, bewusst ausgelöst. Mitarbeiter sehen davon nichts, spüren aber die Folge: Läuft an diesem PC ein Alarm, endet er.

## Das Problem in einem Satz

Beim Einspielen werden alle HälpMi-Programme dieses PCs beendet. Ein laufender Alarm (Absender-Fenster, „Bin unterwegs“-Antworten, Popup) geht verloren, danach ist der PC etwa 10 bis 40 Sekunden nicht alarmbereit.

## Empfehlung: a und b zusammen

| | Was es leistet | Was bleibt offen |
|---|---|---|
| **a** Während eines Alarms sperren/verschieben | Verhindert den Fehler, der wehtut: einen laufenden Alarm abzuwürgen. | Ein Alarm kann auch genau in den 10 bis 40 Sekunden beginnen. |
| **b** Warnung im Dialog | Sagt ehrlich, dass der PC kurz keinen Alarm auslösen kann. | Verhindert nichts; wer „Ja“ klickt, kann trotzdem einen Alarm beenden. |

Begründung: Ein Alarm ist sicherheitsrelevant (Bedrohung, Notfall im Büro). Ein reiner Hinweis (b) verlässt sich darauf, dass jemand in der Hektik liest. Eine Sperre (a) schützt die Person davor. Das kurze Zeitfenster ohne Alarm bleibt aber, deshalb gehört die Warnung (b) **immer** in den Dialog. Der Text dafür steht schon in `UpdateTexts.resx` (`ThisPc.Lead`: „…kann er keinen Alarm auslösen“), ebenso `ThisPc.AlarmNow` („Auf diesem PC läuft gerade ein Alarm. Das Update wird danach eingespielt.“). Beides lässt sich übernehmen; der Text zu „danach eingespielt“ muss dann auch stimmen (siehe Zustand 2).

Für 1.0 bleibt der Handbuch-Hinweis (`admin-updates.md`). Umsetzung a+b: 1.0.1.

**Voraussetzung für a (Entscheidung vor dem Bauen):** Das Dashboard muss zuverlässig wissen, dass **an diesem PC** ein Alarm läuft (selbst ausgelöst **oder** empfangen). Ist das nicht belegbar, wird nur b umgesetzt und im Handbuch steht, dass keine Sperre existiert. Eine halbzuverlässige Sperre ist schlimmer als keine, weil Admins sich darauf verlassen.

## Zustand 1: kein Alarm, Dialog „Zuerst nur diesen PC aktualisieren“ (mit Warnung b)

```
┌─ Zuerst nur diesen PC aktualisieren ───────────────────────────────┐
│                                                                    │
│  ⚠  Dieser PC kann dabei etwa 10 bis 40 Sekunden keinen Alarm     │
│     auslösen. Ein Alarm, der gerade läuft, wird beendet.          │
│                                                                    │
│  Der Alarm bleibt auf allen anderen PCs unverändert in Betrieb.   │
│  Klappt etwas nicht, stellt dieser PC den alten Zustand selbst    │
│  wieder her.                                                       │
│                                                                    │
│  Wählen Sie einen ruhigen Zeitpunkt und sagen Sie den Kollegen    │
│  vorher Bescheid.                                                  │
│                                                                    │
│  Danach gibt es noch keine Freigabe für andere PCs.               │
│                                                                    │
│  [+] Technische Details (für die IT)                                │
│                                                                    │
│  Wird in der Liste aller Änderungen festgehalten.                 │
│                                                                    │
│          [ Nichts ändern ]*        [ Nur diesen PC aktualisieren ]│
└────────────────────────────────────────────────────────────────────┘
* Fokus beim Öffnen. Esc = Nichts ändern.
```

- Das Warnsymbol hat den Namen „Achtung“; die Warnung steht im Text, die Farbe ist nur Verstärkung.
- Der Warntext steht **oberhalb** des Knopfes, an erster Stelle (Folge zuerst).

## Zustand 2: ein Alarm läuft (Option a)

Der Knopf „Nur diesen PC aktualisieren“ im Reiter bleibt anklickbar (ein ausgegrauter Knopf ohne Grund ist unverständlich), öffnet aber diesen Dialog:

```
┌─ Jetzt nicht möglich ──────────────────────────────────────────────┐
│                                                                    │
│  Auf diesem PC läuft gerade ein Alarm. Das Update würde ihn        │
│  beenden und wird deshalb jetzt nicht eingespielt.                 │
│  Alle anderen PCs alarmieren unverändert weiter.                   │
│                                                                    │
│  Wenn Sie „Nach dem Alarm einspielen“ wählen, erscheint nach dem   │
│  Ende des Alarms ein Hinweis mit 60 Sekunden Wartezeit. Wenn Sie   │
│  dann nichts tun, wird das Update eingespielt; Sie können vorher   │
│  abbrechen. Wählen Sie „Nichts ändern“, starten Sie das Update     │
│  später selbst.                                                    │
│                                                                    │
│       [ Nichts ändern ]*        [ Nach dem Alarm einspielen ]      │
└────────────────────────────────────────────────────────────────────┘
```



## Zustand 3: Hinweis nach Ende des Alarms (nur wenn „Nach dem Alarm einspielen“ gewählt)

Kleines Fenster unten rechts, nimmt den Fokus nicht (es darf niemanden stören, der gerade nach dem Alarm aufräumt), liest sich per Screenreader aber automatisch vor. Es ist per Alt+Tab und Tab erreichbar; die Knöpfe haben die Zugriffstasten Alt+A (Abbrechen) und Alt+J (Jetzt einspielen), Esc im Fenster = Abbrechen. Es spielt einmal den normalen Hinweiston. „Jetzt einspielen“ ist nie der Standardknopf.

```
┌──────────────────────────────────────────────┐
│ Der Alarm ist vorbei.                        │
│ Wenn Sie nichts tun, wird das Update in 60   │
│ Sekunden eingespielt.                        │
│ Dieser PC kann dann etwa 10 bis 40 Sekunden  │
│ keinen Alarm auslösen.                       │
│                                              │
│ [ Abbrechen ]   [ Jetzt einspielen ]         │
└──────────────────────────────────────────────┘
```

- Der Zähler ist Text („in 60 Sekunden“) und wird alle 10 Sekunden aktualisiert, nicht jede Sekunde (Screenreader).
- Beginnt in den 60 Sekunden ein neuer Alarm, wird der Start wieder verschoben und der Hinweis erneuert. „Abbrechen“ lässt die Freigabe unverändert im Reiter stehen.
- Warum 60 Sekunden: Nach einem Alarm ist oft noch jemand mit der Auswertung beschäftigt.

## Zustand 4: Alarm beginnt während der Wartezeit
Der Zähler stoppt, der Hinweis ändert sich zu „Es läuft wieder ein Alarm. Das Update wird danach eingespielt.“ Knopf „Abbrechen“ bleibt. Nach „Abbrechen“ steht: „Das Update wurde nicht eingespielt. Sie können es im Reiter „Updates“ jederzeit selbst starten.“

## Zustand 5: Der Alarm beginnt genau im Zeitfenster der Installation
Nicht verhinderbar. Hier gilt nur die Warnung aus Zustand 1; im Handbuch steht derselbe Satz. Ersatzweg: Nach dem Einspielen erscheint wie bisher die Ergebnismeldung („Update eingespielt“ bzw. „nicht geklappt, alter Zustand wiederhergestellt“, Fenster `UpdateResultToast`); bis dahin Kollegen auf anderem Weg (Telefon, Zuruf) warnen. Der Grund für 10 bis 40 Sekunden: Der Update-Dienst beendet HälpMi, spielt ein und startet es neu; die Dauer hängt vom PC ab. Dauert es länger, bleibt der Hinweis „Das Update wird eingespielt“ im Reiter stehen. Auch das Dashboard wird dabei beendet und startet danach nicht von selbst; öffnen Sie es neu.

## Tastatur und Lesbarkeit
- Tab-Reihenfolge: Warnung (lesbar), Technische Details, linker Knopf, rechter Knopf. Enter = fokussierter Knopf, Esc = „Nichts ändern“.
- Knopfreihenfolge wie in `mockup-updates.md`: links ändert nichts, rechts hat die Folge.
- Kontrast: Text `TextPrimary` (#1D1D1F) auf Weiß 16 : 1; Warnsymbol und Rahmen mit dem neuen Warnwert aus `411-2` (mindestens 3 : 1).

## Neue Texte (Vorschlag, zur Freigabe)
| Schlüssel | Text |
|---|---|
| `ThisPc.Warn` | Dieser PC kann dabei etwa 10 bis 40 Sekunden keinen Alarm auslösen. Ein Alarm, der gerade läuft, wird beendet. |
| `ThisPc.Blocked.Title` | Jetzt nicht möglich |
| `ThisPc.Blocked.Text` | Auf diesem PC läuft gerade ein Alarm. Das Update würde ihn beenden und wird deshalb jetzt nicht eingespielt. Alle anderen PCs alarmieren unverändert weiter. |
| `ThisPc.Again` | Es läuft wieder ein Alarm. Das Update wird danach eingespielt. |
| `ThisPc.Cancelled` | Das Update wurde nicht eingespielt. Sie können es im Reiter „Updates“ jederzeit selbst starten. |
| Knöpfe | Nichts ändern · Nach dem Alarm einspielen · Abbrechen · Jetzt einspielen |
| `ThisPc.Blocked.Later` | Nach dem Alarm einspielen |
| `ThisPc.Afterwards.Text` | Der Alarm ist vorbei. Wenn Sie nichts tun, wird das Update in {0} Sekunden eingespielt. |
