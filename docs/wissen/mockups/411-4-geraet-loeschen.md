# #411 Punkt 4: Gerät löschen mit Bestätigung, die die Folgen nennt

Wer nutzt das: **Admin**, Reiter „Geräte“. Heute löscht der Papierkorb-Knopf („Gerät endgültig löschen (deaktiviert, Neuinstallation nötig)“) sofort, ohne Frage. Das eigene Gerät kann nicht gelöscht werden (Knopf gesperrt, bleibt so).

## Bestätigungsdialog

```
┌─ Gerät endgültig löschen? ─────────────────────────────────────────┐
│                                                                    │
│  Dieses Gerät wird gelöscht und kann nicht zurückgeholt werden:   │
│                                                                    │
│      Büro 204          (Raum 204)                                  │
│      PC-0417, Nutzer m.beispiel                                    │
│                                                                    │
│  Das passiert sofort:                                              │
│   • Der PC bekommt keine Alarme mehr und kann keine auslösen.     │
│   • Er verschwindet aus allen Gruppen und Empfängerlisten.        │
│   • Er kann nur durch eine Neuinstallation wieder dabei sein.     │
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
- Kurze Statusmeldung unten im Reiter (kein Toast, der verschwindet): „Gerät „Büro 204“ gelöscht.“ Bleibt 8 Sekunden, ohne „Rückgängig“ (es gibt keinen Weg zurück; den Satz ehrlich lassen).

## Fehlerfall
Klappt das Löschen nicht, erscheint die Meldung aus `411-3` mit „Das Löschen hat nicht geklappt. Das Gerät ist unverändert.“ und Lösungsweg „Klicken Sie ‚Erneut versuchen‘“.

## Annahmen, vor dem Bauen mit der Entwicklung klären
- ANNAHME: Die drei Folgen oben stimmen so (Code: `DeleteDevice` im Kontext; Tooltip sagt „deaktiviert, Neuinstallation nötig“). Ob Gruppen- und Empfänger-Einträge automatisch bereinigt werden, steht nicht im Tooltip und muss im Code geprüft werden; sonst Zeile 2 streichen.
- ANNAHME: Es gibt zu „Als deinstalliert markieren“ (bestehender Knopf) wirklich einen Weg zurück („Markierung aufheben“): ja, laut Code.

## Tastatur
Papierkorb-Knopf per Tab erreichbar, Name „Gerät löschen: {Raum}“ (Raum im Namen, damit man in der Knopfliste unterscheiden kann). Enter im Dialog = fokussierter Knopf (Nichts löschen).
