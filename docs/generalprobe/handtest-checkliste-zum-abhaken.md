---
tags: [haelpmi, handtest]
stand: 2026-12-17
---
# Handtest HälpMi 1.0

Anmeldung an A, B, C: Konto hmtest. A = VM 9110 (10.10.30.110), B = VM 9111 (.111), C = VM 9112 (.112). Anleitung mit allen Einzelheiten: https://github.com/it-scholle/HaelpMi/blob/develop/docs/handbuch/handtest-1.0-hannes.md

Je Schritt: Haken setzen, bei Abweichung unter „Kommentar“ den Wortlaut der Meldung, den PC und die Uhrzeit eintragen.

## Vorher
- [ ] Alle drei VMs laufen, Pakete in Downloads (Creator 0.46.1 und 1.0; auf A zusätzlich Quellstand 1.0.1)
- [ ] Prüfsummen stimmen (Get-FileHash)
- [ ] Dateien von A nach B und C kopieren: siehe Schritt-1-Hinweis in der Anleitung
- [ ] Vaultwarden-Zugangsdaten bereit

## Hauptablauf
### Schritt 1: Alte Version einrichten (etwa 45 bis 90 Minuten, das meiste ist Bauen)
- [ ] Auf A das ZIP „Creator 0.46.1“ nach `C:\Handtest` entpacken (Rechtsklick „Alle extrahieren“ oder `Expand-Archive`; kurzer Pfad); es entsteht der Ordner `C:\Handtest\HaelpMi-InstallCreator-0.46.1`. Darin `tools\InstallCreator\Start.cmd` doppelklicken, nicht die `.exe` direkt. Der erste Start kann einige Minuten dauern, wenn der Creator sich zuerst selbst neu baut (dafür das vorinstallierte .NET SDK).
- [ ] Im Creator: Häkchen „Test-Installer“ setzen, Kundenname `Handtest`, Kundennummer den Vorschlag übernehmen (merken, Sie brauchen sie in Schritt 2). „Admin-Installer erstellen“; das Passwort erscheint unten und wird nirgends gespeichert: notieren. Den Admin-Installer (Ordner `installer\Output`) auf A ausführen.
- [ ] Im Creator Reiter „Lizenzen“: für diesen Kunden eine Lizenz für mindestens 5 Geräte erstellen; den Lizenzschlüssel im Dashboard auf A einspielen (Reiter „Geräte / Lizenz“).
- [ ] Im Dashboard von A den User-Installer exportieren (landet in Downloads), auf B und C kopieren und dort ausführen.
- [ ] Im Dashboard Profil P1 und Profil P4 anlegen (Alarm-Regeln mit eigenem Tastenkürzel, Empfänger wie im Begriffsabschnitt) und mit P1 einen Alarm auslösen. Tastenkürzel: im Profil das Feld „Tastenkürzel“ anklicken und die Tasten drücken, z. B. Strg+Alt+F9 für P1 und Strg+Alt+F10 für P4; notieren. Der Admin-Installer fragt nach Raum (siehe Räume) und dem Passwort aus dem Creator; die User-Installer auf B und C brauchen kein Passwort.
- Erwartung: B und C zeigen ein rotes Fenster mit Raum und Signalton. Fenster schließen.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 2: Creator 1.0 und Admin-Installer 1.0.0 bauen (etwa 30 bis 60 Minuten)
- [ ] Auf A das ZIP „Creator 1.0“ ebenfalls nach `C:\Handtest` entpacken (Ordner `HaelpMi-InstallCreator-1.0.0`) und dort über `tools\InstallCreator\Start.cmd` starten. Anmelden: Vaultwarden-Adresse (mit `https://`), E-Mail, Master-Passwort, bei Bedarf Code (bei „E-Mail“ zuerst ohne Code auf „Anmelden“ klicken, dann kommt die Nachricht mit dem Code).
- [ ] Beim allerersten Anmelden fragt der Creator, ob er mit leerem Bestand beginnen soll: „Ja“ (Ihr Tresor hat noch keine Kundendaten dieses Creators).
- [ ] Wichtig für „denselben Kunden“: Der Creator 1.0 kennt den Kunden aus Schritt 1 nicht von selbst. Der Creator 0.46.1 hat Kunden, Lizenzen und Schlüssel in Dateien unter `%LOCALAPPDATA%\HaelpMi.InstallCreator\` abgelegt, Creator 1.0 liest nur aus Vaultwarden. Deshalb zuerst Reiter „Kundendaten“, „Alte Daten übernehmen …“, Standardordner lassen, „Weiter“, Zahlen ansehen (1 Testkunde, 1 Lizenz erwartet), „Jetzt übernehmen“. Danach im Reiter „Lizenzen“ nachsehen: Kunde „Handtest“ mit der Kundennummer aus Schritt 1 ist da. Die alten Dateien lassen Sie liegen (nicht „sicher löschen“); die VM wird danach ohnehin zurückgesetzt.
- [ ] Im Reiter „Installer erstellen“ Häkchen „Test-Installer“ setzen, denselben Kundennamen und dieselbe Kundennummer wie in Schritt 1 eintragen, Admin-Installer bauen; Passwort notieren.
- Erwartung: Der Bau läuft ohne Handgriffe außerhalb des Creators durch und endet mit einer Erfolgsmeldung. Meldungen mit Lösungsweg im Wortlaut notieren. Der Testkunde liegt danach in Ihrem Vaultwarden (Eintrag „HälpMi InstallCreator – Kundendaten“); er bleibt dort und ist kein Fehler.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 3: Verwaltungs-PC zuerst
- [ ] Auf A den neuen Admin-Installer 1.0.0 ausführen.
- Erwartung: Das Dashboard öffnet sich, Gruppen und Profile sind noch da. Ein Alarm von A erreicht B und C.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 4: Geräte zulassen (B und C sind hier noch auf 0.46.1; erscheinen sie nicht, nach Schritt 5 wiederholen und das notieren)
- [ ] Im Dashboard auf A, Reiter „Geräte / Lizenz“: „Alle zulassen“ wählen. Zeigen A und B bzw. C dabei Prüfwörter an (kurze Wörter zur Kontrolle), müssen sie auf beiden Geräten gleich sein.
- Erwartung: B und C stehen als „zugelassen“ da.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 5: Arbeitsplätze auf 1.0.0
- [ ] Im Dashboard auf A den User-Installer 1.0.0 exportieren, auf B und C kopieren und dort ausführen.
- Erwartung: keine Frage nach Raum, keine Firewall-Abfrage.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 6: Alarmprobe
- [ ] Nach den Schritten 3, 4 und 5 je einen Alarm mit Profil P1 von A auslösen (der Alarm in Schritt 3 zählt dazu).
- Erwartung: kommt jedes Mal an B und C an.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 7: Update 1.0.1 bauen (etwa 20 bis 40 Minuten)
- [ ] Auf A in PowerShell:
- [ ] Das Skript baut die Nutzlast (vier Programme, mehrere Minuten), kompiliert den Update-Installer, fragt Adresse und Zugangsdaten Ihres Vaultwarden ab (E-Mail, Master-Passwort, ggf. Code), signiert, prüft die Signatur gegen den im Programm eingebauten Schlüssel und meldet sich von Vaultwarden wieder ab.
- Erwartung: Das Skript endet mit „Fertig“ und zeigt zwei Zeilen mit Prüfsumme und Pfad: `C:\Handtest\update-paket-1.0.1\HaelpMi-Update-1.0.1.exe` und `...manifest`. Die Prüfsummen tragen Sie in die Protokollvorlage ein. Bricht es mit „ABBRUCH: …“ ab, steht dort der Grund und der nächste Schritt; Wortlaut notieren. „Der öffentliche Schlüssel in Vaultwarden ist nicht der, der im Programm eingebaut ist“ heißt: falscher Schlüssel im Tresor; nicht weitermachen, melden.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 8: Verwaltungs-PC auf 1.0.1
- [ ] Im Dashboard auf A, Reiter „Updates“: „Update-Dateien einlesen“ wählen und die beiden Dateien aus Schritt 7 (Ordner `C:\Handtest\update-paket-1.0.1`) auswählen. Dann „Nur diesen PC aktualisieren“.
- Erwartung: A aktualisiert sich (einige Minuten), das Dashboard öffnet wieder.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 9: Für alle freigeben
- [ ] Im selben Reiter „Für alle PCs freigeben“.
- Erwartung: Erst ein PC, dann der andere; der Reiter zeigt den Stand je PC.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 10: Warten
- [ ] Warten, bis B und C „aktuell“ melden; Uhrzeit notieren. Auf B und C erscheint vorher „HälpMi wird aktualisiert“: dort „Jetzt aktualisieren“ klicken, sonst nichts.
- Erwartung: Nach spätestens 60 Minuten sind beide aktuell. Dauert es länger oder erscheint eine Fehlermeldung: Wortlaut notieren, Schritt als ❌ markieren, mit Schritt 11 trotzdem weitermachen und melden.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 11: Alarme in alle Richtungen
- [ ] A an B und C (P1), B an A (P4), C an A (P4).
- Erwartung: alle kommen an.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 12: Version prüfen
- [ ] Auf jedem PC im Ordner `C:\Program Files\HaelpMi` bei `HaelpMi.Agent.exe` und `HaelpMi.UpdateService.exe` Rechtsklick, Eigenschaften, Details: Dateiversion.
- Erwartung: 1.0.1; im Task-Manager läuft genau ein `HaelpMi.Agent.exe`.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

### Schritt 13: Protokolldateien
- [ ] Auf jedem PC in `C:\ProgramData\HaelpMi` die Dateien `agent.log`, `audit.log` und aus `C:\Program Files\HaelpMi-Update\` die Dateien `service.log` und `audit.log` des Update-Dienstes öffnen (Editor) und nach „FEHLER“ suchen (Strg+F).
- Erwartung: keine FEHLER-Zeilen. In `service.log` steht ein Eintrag zum Selbsttest (Suche „Selbsttest“) mit Ergebnis „ok“. Jede FEHLER-Zeile abschreiben.
- Ergebnis: ✅ / ❌
- Uhrzeit:
- Kommentar:

## Zusatz (nicht in der Anleitung)
- [ ] Wechsel Client → Admin: Admin-Installer auf B über den User-Installer
- Kommentar:
- [ ] Update-Datei manipulieren (ein Byte ändern), einlesen: wird abgelehnt?
- Kommentar:

## Gesamtergebnis
- Handgriffe an B und C ab Schritt 8:
- Funde:
