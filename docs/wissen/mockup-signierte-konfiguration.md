# Entwurf der Oberfläche: Signierte Konfiguration (AP 4)

**Status: zur Abnahme.** Das Ticket #321 verlangt, dass die Oberfläche vorher als Mockup abgenommen wird. Gebaut ist bisher nur
die Logik (Kern, Agent, Dashboard-Anbindung); die Fenster unten werden erst nach der Abnahme umgesetzt. Alle Bausteine kommen aus
dem Design-System (`design/KATALOG.md`), nichts davon wird neu gestaltet. Information steht nie nur in der Farbe, alles ist per Tastatur
bedienbar.

## 1. Erste Signatur (einmalig, beim ersten Speichern nach dem Update auf 1.0)

Erscheint im Dashboard, sobald ein Admin nach dem Update die erste Änderung speichert und es noch keine signierte Konfiguration gibt
(`ConfigSyncService.ErsteSignaturAusstehend`). Der Admin soll nichts beglaubigen, was ein Altgerät unter 0.46.1 eingeschleust haben könnte.

```
┌─ Konfiguration jetzt beglaubigen ─────────────────────────────────────┐
│ Ab Version 1.0 gelten Gruppen, Alarm-Profile und Gerätestatus nur,    │
│ wenn ein Admin-PC sie unterschrieben hat. Dieser PC unterschreibt die │
│ vorhandene Konfiguration jetzt zum ersten Mal.                        │
│                                                                       │
│  Gruppen:            4        Alarm-Profile:     6                    │
│  Zugeordnete Geräte: 23       Deaktivierte Geräte: 2                  │
│  Änderungen der letzten 30 Tage (Namen siehe Änderungsverlauf):  12   │
│                                                                       │
│ Bitte prüfen, ob das stimmt. Stimmt etwas nicht, brechen Sie ab und   │
│ prüfen zuerst den Änderungsverlauf.                                   │
│                                                                       │
│              [ Änderungsverlauf öffnen ] [ Abbrechen ] [ Beglaubigen ]│
└───────────────────────────────────────────────────────────────────────┘
```

- „Abbrechen“ speichert nichts; die Änderung bleibt offen.
- Nach „Beglaubigen“ gilt die Änderung samt vorhandener Konfiguration als erste signierte Konfiguration.
- Schlägt das Signieren fehl, steht in der Meldung der Lösungsweg („Den Admin-Installer erneut ausführen (Reparatur)“).

## 2. Geräte-Tab: Bestätigung neuer Geräte

Neue Spalte „Schlüssel“ mit Text und Symbol, nie nur Farbe:

```
 Gerät         Raum        Status      Schlüssel
 PC-0815       Empfang 0   aktiv       ✔ bestätigt
 PC-0922       Büro 12     aktiv       ! nicht bestätigt   [ Bestätigen … ]
 PC-0107       Lager 3     aktiv       ✖ Schlüssel weicht ab  [ Prüfen … ]
```

Über der Liste erscheint bei offenen Geräten ein Hinweis: „2 Geräte sind noch nicht bestätigt. Bis dahin werden sie bei Updates nicht
mitgezählt und ihre Abmeldung bei der Deinstallation wirkt nicht.“

Dialog „Gerät bestätigen“:

```
┌─ Gerät bestätigen ────────────────────────────────────────────────────┐
│ PC-0922, Büro 12, zuletzt gesehen: 08.12.2026 11:42                   │
│ Schlüssel-Fingerabdruck (Anfang):  3F9A 07C1 B2D4 …                   │
│                                                                       │
│ Bestätigen Sie nur Geräte, die Sie kennen. Ein bestätigtes Gerät darf │
│ sich bei der Deinstallation selbst abmelden.                          │
│                                                                       │
│                                       [ Abbrechen ] [ Bestätigen ]    │
└───────────────────────────────────────────────────────────────────────┘
```

- Der PC holt den Ausweis des Geräts, prüft ihn gegen die Kundenwurzel und trägt Geräte-ID und Fingerabdruck erst nach „Bestätigen“ ein.
- Mehrfachauswahl: „Alle angezeigten bestätigen“ mit derselben Rückfrage und Anzahl.
- „Schlüssel weicht ab“ heißt: Das Gerät meldet einen anderen Schlüssel als den bestätigten. „Prüfen …“ zeigt beide Fingerabdrücke und
  erlaubt, den neuen zu bestätigen (zum Beispiel nach einer Neuinstallation) oder das Gerät zu löschen.

## 3. Meldungen (alle mit Lösungsweg)

| Anlass | Text |
|---|---|
| Dieser PC darf nicht signieren | „Die Änderung wurde nicht gespeichert, weil dieser PC sie nicht unterschreiben kann. Öffnen Sie das Dashboard mit dem Windows-Konto, das bei der Installation als Admin bestätigt wurde, oder führen Sie den Admin-Installer erneut aus (Reparatur).“ |
| Konfiguration eines gesperrten Admins | „Die Konfiguration stammt von einem gesperrten Admin-PC und gilt vorerst weiter. Speichern Sie eine Änderung auf einem gültigen Admin-PC, damit sie neu unterschrieben wird.“ |
| Konfiguration zu groß für 0.46.1 | „Diese Konfiguration ist zu groß für PCs mit Version 0.46.1 (8 KiB). Diese PCs behalten ihren alten Stand, bis sie aktualisiert sind.“ |

## Offene Fragen an die Abnahme

1. Soll „Alle angezeigten bestätigen“ angeboten werden (schnell, aber mit dem Risiko, ein fremdes Gerät mitzubestätigen)? Empfehlung: ja, mit Anzahl und Rückfrage.
2. Soll die erste Signatur auch die Anzahl der Änderungen der letzten 30 Tage zeigen? Empfehlung: ja, weil sie auffällige Aktivität vor dem Update sichtbar macht.
