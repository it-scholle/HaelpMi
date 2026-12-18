# #411 Punkt 4: Gerät löschen mit Bestätigung, die die Folgen nennt

Wer nutzt das: **Admin**, Reiter „Geräte“. Heute löscht der Papierkorb-Knopf („Gerät endgültig löschen (deaktiviert, Neuinstallation nötig)“) sofort, ohne Frage. Das eigene Gerät kann nicht gelöscht werden (Knopf gesperrt, bleibt so).

## Bestätigungsdialog

```
┌─ Gerät endgültig löschen? ─────────────────────────────────────────┐
│                                                                    │
│  Dieses Gerät wird gelöscht. Das lässt sich nicht rückgängig machen:   │
│                                                                    │
│      Raum 204 · Büro                                               │
│      Gerätename PC-0417, Nutzer m.beispiel                         │
│                                                                    │
│  Das passiert sofort:                                              │
│   • Der PC bekommt keine Alarme mehr und kann keine auslösen.     │
│   • Er verschwindet aus allen Gruppen und Empfängerlisten.        │
│   • Zum Wiedereintritt muss HälpMi auf dem PC neu installiert werden. │
│                                                                    │
│  Ist der PC nur außer Betrieb oder wird er ersetzt? Dann         │
│  besser „Als deinstalliert markieren“. Das lässt sich zurücknehmen.│
│                                                                    │
│  Wird in der Liste aller Änderungen festgehalten.                 │
│                                                                    │
│      [ Nichts löschen ]*                 [ Gerät löschen ]         │
└────────────────────────────────────────────────────────────────────┘
* Fokus beim Öffnen. Esc = Nichts löschen. Der rechte Knopf in Gefahr-Rot #C62828 (5,62 : 1) mit weißer Schrift, Symbol Papierkorb/X zusätzlich zum Text.
```

- Der Name des Geräts steht prominent (Raum und Raumnummer), Nutzername klein (Datenschutz-Regel des Projekts).
- Der rechte Knopf heißt wie die Folge, nie „OK“. Er ist **nicht** der Standardknopf.
- Kein Haken „Ich bin sicher“ und keine Tipp-Bestätigung: Ein Gerät ist kein ganzer Bestand, und die Neuinstallation ist der Rückweg. Bei einem ganzen Gerätestapel (mehrfach löschen) wäre das neu zu bewerten; es gibt keine Mehrfachauswahl.

## Nach dem Löschen
- Zeile verschwindet, Fokus springt auf die nächste Zeile (sonst auf die Liste), Screenreader: „Büro 204 wurde gelöscht.“
- Statusmeldung unten im Reiter: „Gerät „Raum 204“ gelöscht.“ Sie bleibt stehen, bis die nächste Aktion erfolgt (kein Zeitablauf, wegen Screenreader und langsamer Leser), ohne „Rückgängig“ (es gibt keinen Weg zurück). Zusätzlich steht der Eintrag in der Liste aller Änderungen.

## Fehlerfall
Klappt das Löschen nicht, erscheint die Meldung aus `411-3` mit „Das Löschen hat nicht geklappt. Das Gerät ist unverändert.“ und Lösungsweg „Klicken Sie ‚Erneut versuchen‘“.

## Annahmen, vor dem Bauen mit der Entwicklung klären
- ANNAHME: Die drei Folgen oben stimmen so (Code: `DeleteDevice` im Kontext; Tooltip sagt „deaktiviert, Neuinstallation nötig“). Ob Gruppen- und Empfänger-Einträge automatisch bereinigt werden, steht nicht im Tooltip und muss im Code geprüft werden; sonst Zeile 2 streichen.
- Geklärt (Code): „Als deinstalliert markieren“ ist der bestehende Knopf in derselben Zeile; „Markierung aufheben“ macht es rückgängig.
- Offen: Was passiert, wenn das Gerät gerade online ist oder einen Alarm empfängt, oder ein anderer Admin dieselbe Zeile bearbeitet? Die Entwicklung klärt das; der Dialog bleibt gleich, bei einem Fehler greift `411-3`.

## Tastatur
Papierkorb-Knopf per Tab erreichbar, Name „Gerät löschen: {Raum}“ (Raum im Namen, damit man in der Knopfliste unterscheiden kann). Enter im Dialog = fokussierter Knopf (Nichts löschen).
