# #411 Punkt 3: Fehlermeldungen mit Lösungsweg (ActionErrorHandler)

Wer nutzt das: **Admin** im Dashboard und in den Einstellungen; selten auch Mitarbeiter (Einstellungen, Alarm). Heute erscheint „{Aktion} ist fehlgeschlagen: {technische Ausnahme}“, zum Beispiel „Updates.Laden ist fehlgeschlagen: The process cannot access the file…“. Das erklärt weder, was es bedeutet, noch was zu tun ist, und nennt interne Namen.

## Aufbau jeder Meldung (immer gleich)

```
┌─ Das hat nicht geklappt ───────────────────────────────────────────┐
│ ⚠  {Was nicht geklappt hat, in Alltagssprache}                    │
│                                                                    │
│ {Folge zuerst: Der Alarm funktioniert weiter / nicht / unbekannt.} │
│                                                                    │
│ Das können Sie tun:                                                │
│   1. {konkreter Schritt}                                           │
│   2. {zweiter Schritt, falls nötig}                                │
│                                                                    │
│ Hilft das nicht, wenden Sie sich an Ihre IT. Haben Sie keine       │
│ eigene IT? Dann wenden Sie sich an [Kontakt Installationspartner]. │
│                                                                    │
│ ▸ Technische Details (für die IT)                                  │
│                                                                    │
│        [ Schließen ]            [ Erneut versuchen ]*              │
└────────────────────────────────────────────────────────────────────┘
```

- „Technische Details“ (einklappbar, zu): Aktionsname, Fehlerart, Original-Text der Ausnahme, Zeit; Knopf „Kopieren“ (über `ClipboardCopier`). Nichts davon im Haupttext.
- „Erneut versuchen“ nur bei Fehlern, bei denen ein zweiter Versuch Sinn hat (gesperrte Datei, Netz weg, Agent startet noch). Sonst nur „Schließen“.
- Fokus: „Erneut versuchen“ ist harmlos, deshalb fokussiert; sonst „Schließen“. Esc = Schließen.
- Der Kontakt-Platzhalter ist ein Pflicht-Platzhalter wie in `mockup-updates.md`; fehlt er, steht „Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.“
- Titel immer „Das hat nicht geklappt“; Warnsymbol hat den Namen „Achtung“.

## Aktionen in Alltagssprache (Ersatz für die internen Namen)

| Intern (heute) | Anzeige im Satz |
|---|---|
| Lizenzstatus prüfen | die Lizenz prüfen |
| Geräteliste aktualisieren | die Liste der PCs aktualisieren |
| Gruppe / Alarm-Profil anlegen, löschen, speichern | die Gruppe / das Alarm-Profil anlegen, löschen, speichern |
| … zur Bearbeitung reservieren | zum Bearbeiten öffnen |
| Empfänger zuordnen / entfernen / übertragen | den Empfänger zuordnen / entfernen / die Empfängerliste übertragen |
| Zulassen und Sperren, Alle angezeigten zulassen | PCs zulassen oder sperren |
| Updates.Laden, Updates.Aufgabe, UpdateImport.* | die Update-Dateien einlesen / das Update einspielen |
| Lizenz einspielen | die Lizenz einspielen |
| Einstellungen speichern | die Einstellungen speichern |
| Selbsttest | die automatische Prüfung |
| unbekannt | die Aktion |

## Die häufigsten Fälle (Beispieltexte)

Satzmuster: „{Aktion} hat nicht geklappt.“ Die Fehlerart wird aus dem Ausnahmetyp abgeleitet; fehlt eine Zuordnung, gilt Fall 10.

**1. Datei ist gesperrt oder in Benutzung** (`IOException`, Sharing-Verletzung)
- Das Speichern hat nicht geklappt, weil eine Datei gerade von einem anderen Programm benutzt wird.
- Der Alarm funktioniert unverändert. Ihre Änderung wurde nicht gespeichert.
- Tun: 1. Warten Sie einen Moment und klicken Sie „Erneut versuchen“. 2. Schließen Sie andere Programme, die den Ordner geöffnet haben, zum Beispiel ein Virenscanner-Fenster oder den Explorer.

**2. Kein Zugriff / fehlende Rechte** (`UnauthorizedAccessException`)
- {Aktion} hat nicht geklappt, weil Windows den Zugriff verweigert.
- Der Alarm funktioniert unverändert.
- Tun: 1. Melden Sie sich mit dem Windows-Konto an, das bei der Installation als Admin festgelegt wurde (zum Beispiel Verwaltung\admin). 2. Starten Sie das Dashboard danach neu.

**3. Platte voll** (`IOException`, Fehlercode 112)
- Das Speichern hat nicht geklappt, weil auf diesem PC kein Speicherplatz mehr frei ist.
- Der Alarm kann weiter ausgelöst werden; Änderungen werden nicht gespeichert.
- Tun: Geben Sie auf Laufwerk C: Platz frei (mindestens 500 MB) und klicken Sie „Erneut versuchen“.

**4. HälpMi im Hintergrund nicht erreichbar** (Pipe nicht gefunden, Zeitüberschreitung beim Agent)
- Das Programm, das im Hintergrund auf Alarme wartet, antwortet nicht.
- **Dieser PC bekommt oder löst möglicherweise keinen Alarm aus.** (Folge zuerst, fett)
- Tun: 1. Warten Sie 30 Sekunden und klicken Sie „Erneut versuchen“. 2. Hilft das nicht: Starten Sie HälpMi aus dem Startmenü neu. 3. Melden Sie sich sonst ab und wieder an.

**5. Netzwerk nicht erreichbar** (Socket-Fehler)
- {Aktion} hat nicht geklappt, weil andere PCs nicht erreichbar waren.
- Alarme an PCs im selben Netz funktionieren weiter, sobald das Netz wieder da ist.
- Tun: 1. Prüfen Sie, ob das Netzwerkkabel steckt oder das WLAN verbunden ist. 2. Klicken Sie „Erneut versuchen“.

**6. Gruppe oder Profil wird gerade von einem anderen Admin bearbeitet** (Bearbeitungssperre abgelehnt)
- Die Gruppe „{Name}“ wird gerade von {PC/Admin} bearbeitet.
- Der Alarm funktioniert unverändert. Ihre Änderung wurde nicht gespeichert.
- Tun: 1. Bitten Sie den anderen Admin, die Bearbeitung zu beenden. 2. Nach spätestens 10 Minuten ohne Eingabe wird sie freigegeben. Dann „Erneut versuchen“.

**7. Konfigurationsdatei beschädigt** (`JsonException`)
- Eine Einstellungsdatei von HälpMi ist beschädigt und kann nicht gelesen werden.
- Der Alarm funktioniert möglicherweise nicht richtig, bis das behoben ist.
- Tun: 1. Wenden Sie sich an Ihre IT. 2. Legen Sie dazu die „Technischen Details“ vor (Knopf „Kopieren“). Nur „Schließen“, kein „Erneut versuchen“.

**8. Schlüssel oder Konto passt nicht** (Kryptografie-Fehler beim Signieren)
- Die Änderung konnte nicht bestätigt werden, weil dieses Windows-Konto kein Admin ist oder der Admin-Schlüssel dieses PCs nicht nutzbar ist.
- Der Alarm funktioniert unverändert. Ihre Änderung wurde nicht gespeichert.
- Tun: 1. Öffnen Sie das Dashboard mit dem Admin-Konto. 2. Hilft das nicht, wenden Sie sich an Ihre IT.

**9. Lizenz-Datei passt nicht** (Lizenz einspielen)
- Die Lizenz-Datei wurde nicht angenommen.
- Der Alarm funktioniert mit der bisherigen Lizenz weiter.
- Tun: 1. Prüfen Sie, ob Sie die richtige Datei gewählt haben (Endung und Kundennummer stehen auf der Rechnung/Lieferung). 2. Fordern Sie eine neue Datei bei Ihrem Installationspartner an.

**10. Unbekannter Fehler** (Auffangfall)
- {Aktion} hat nicht geklappt. Den Grund kennt HälpMi nicht.
- Der Alarm funktioniert vermutlich unverändert.
- Tun: 1. Klicken Sie „Erneut versuchen“. 2. Hilft das nicht: Starten Sie HälpMi neu. 3. Wenden Sie sich an Ihre IT und legen Sie die „Technischen Details“ vor.

## Weitere Regeln
- Jede Meldung steht auch im Protokoll (`CrashLogger`, wie heute). Der Nutzer muss davon nichts wissen.
- Keine Pfade mit Benutzernamen und keine Namen von Personen in den sichtbaren Texten, nur in den einklappbaren Details (Datenschutz-Regel des Projekts).
- Meldungen ersetzen das einfache `MessageBox`: Fenster mit denselben Bausteinen wie die Update-Dialoge (`UpdateDialogWindow`), Breite 480 px, Text umbrechen, Mindestschrift 13 pt, Kontrast wie überall 4,5 : 1.
- Screenreader: Beim Öffnen wird Titel + erster Satz + Folge vorgelesen (`AutomationProperties.LiveSetting` = Assertive nur für diesen einen Satz).
