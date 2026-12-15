---
id: handtest-1-0-hannes
titel: Handtest 1.0 – Checkliste für den Tester
kapitel: Entwicklung
reihenfolge: 23
zielgruppe: entwickler
ab_version: 0.48.57
schlagworte: [test, handtest, checkliste, update, 1.0]
siehe_auch: [entwickler-generalprobe-1-0, nutzer-kurzanleitung]
---

# Handtest 1.0 – Checkliste für den Tester

**Wer nutzt das wofür?** Eine einzelne Person prüft von Hand, ob der Weg eines Kunden funktioniert: alte Version einrichten, mit dem Install-Creator 1.0 selbst bauen, zwei Arbeitsplätze auf 1.0.0 bringen, das Update 1.0.1 bauen und verteilen, und dabei kommen Alarme immer an. Fachwissen über den Programmcode ist nicht nötig. Vorbereitet sind nur zwei Dateien (die beiden Install-Creator-Pakete) und ein aktuelles Windows. Alles andere erledigen Sie selbst, wie ein Kunde oder dessen Betreuer: es sind keine fertigen Installer vorbereitet.

Begriffe:
- **A** ist der Verwaltungs-PC (VM 9110). **B** und **C** sind normale Arbeitsplätze (VM 9111, 9112).
- **Creator 0.46.1** und **Creator 1.0**: die zwei Pakete des Install-Creators (je eine ZIP-Datei im Ordner Downloads). Mit dem Creator bauen Sie die Installer.
- **Dashboard**: das Verwaltungsfenster auf A (Startmenü „HälpMi Konfiguration“, dann „Admin-Dashboard öffnen“).
- **Alarm** heißt hier eine Übung. Auslösen mit dem Tastenkürzel des Profils; nachsehen im Tray-Symbol (rechte Maustaste, „HälpMi konfigurieren“, „Meine Alarme“, Spalte „Tastenkürzel“).
- **Profil**: eine Alarm-Regel, die Sie selbst im Dashboard anlegen: P1 geht von A an B und C und gilt als „bestätigt“, wenn 2 Empfänger reagiert haben. P4 geht von B und C an A.

Dauer: mehrere Stunden, das meiste ist Bauen und Warten. Jeder Zusatzlauf etwa 30 bis 60 Minuten.

Regel für den Update-Ablauf (Schritt 8 bis 10): B und C bedienen Sie nicht. Erlaubt ist nur der Klick auf „Jetzt aktualisieren“ im Hinweis „HälpMi wird aktualisiert“ und das Schließen von Alarm-Fenstern; jeden Klick auf „Jetzt aktualisieren“ zählen Sie als Handgriff. Ab Schritt 11 dürfen Sie B und C zum Auslösen von Alarmen und zum Nachsehen (Version, Logs) benutzen; das zählt nicht. Jeder andere Eingriff in den Update-Ablauf macht den Lauf ungültig: aufschreiben, stoppen, Projektleitung melden (`leitstand report frieda`).

## Vorher

- [ ] Alle drei VMs laufen. Anmeldung an der Proxmox-Konsole als `hmadmin` (Passwort aus der Übergabe der Projektleitung).
- [ ] Protokollvorlage `docs/generalprobe/handtest-vorlage.md` kopieren und öffnen; zu jedem Schritt Uhrzeit und Ergebnis eintragen. Am Handy genügt eine Notiz mit denselben Angaben.
- [ ] Prüfsummen: in PowerShell `Get-FileHash -Algorithm SHA256 <Datei>` im Ordner Downloads (die Creator-Pakete liegen dort auf A, B und C); die Werte der beiden Creator-Pakete müssen mit der Übergabe der Projektleitung übereinstimmen. Wenn nicht: nicht starten, melden.
- [ ] Ihre Vaultwarden-Zugangsdaten halten Sie bereit (sie geben Sie nur im Creator 1.0 ein, nie in eine Datei oder ins Protokoll). Passwörter der Installer notieren Sie nur auf Papier oder im Passwortmanager, nie in der Protokollvorlage.
- Keine Programme wie .NET, Inno Setup oder Entwicklerwerkzeuge sind vorinstalliert. Was der Creator braucht und selbst holt, gehört zum Test: Fehlt etwas, was ein Kunde nicht hätte, oder ist die Meldung unklar, notieren Sie den Wortlaut.

## Hauptablauf

Schritt 1: Alte Version einrichten
- [ ] Auf A das ZIP „Creator 0.46.1“ entpacken, den Creator starten und den Admin-Installer bauen; Passwort notieren. Den Admin-Installer auf A ausführen.
- [ ] Im Dashboard von A den User-Installer exportieren (landet in Downloads), auf B und C kopieren und dort ausführen.
- [ ] Im Dashboard Profil P1 und Profil P4 anlegen (Alarm-Regeln mit eigenem Tastenkürzel, Empfänger wie im Begriffsabschnitt) und mit P1 einen Alarm auslösen.
- Erwartung: B und C zeigen ein rotes Fenster mit Raum und Signalton. Fenster schließen.

Schritt 2: Creator 1.0 und Admin-Installer 1.0.0 bauen
- [ ] Auf A das ZIP „Creator 1.0“ entpacken und starten. Mit Ihren Vaultwarden-Zugangsdaten anmelden.
- [ ] Denselben Kunden wie in Schritt 1 wählen und den Admin-Installer bauen; Passwort notieren.
- Erwartung: Der Bau läuft ohne Handgriffe außerhalb des Creators durch und endet mit einer Erfolgsmeldung. Meldungen mit Lösungsweg im Wortlaut notieren.

Schritt 3: Verwaltungs-PC zuerst
- [ ] Auf A den neuen Admin-Installer 1.0.0 ausführen.
- Erwartung: Das Dashboard öffnet sich, Gruppen und Profile sind noch da. Ein Alarm von A erreicht B und C.

Schritt 4: Geräte zulassen (B und C sind hier noch auf 0.46.1; erscheinen sie nicht, nach Schritt 5 wiederholen und das notieren)
- [ ] Im Dashboard auf A, Reiter „Geräte / Lizenz“: „Alle zulassen“ wählen. Zeigen A und B bzw. C dabei Prüfwörter an (kurze Wörter zur Kontrolle), müssen sie auf beiden Geräten gleich sein.
- Erwartung: B und C stehen als „zugelassen“ da.

Schritt 5: Arbeitsplätze auf 1.0.0
- [ ] Im Dashboard auf A den User-Installer 1.0.0 exportieren, auf B und C kopieren und dort ausführen.
- Erwartung: keine Frage nach Raum, keine Firewall-Abfrage.

Schritt 6: Alarmprobe
- [ ] Nach den Schritten 3, 4 und 5 je einen Alarm mit Profil P1 von A auslösen (der Alarm in Schritt 3 zählt dazu).
- Erwartung: kommt jedes Mal an B und C an.

Schritt 7: Update 1.0.1 bauen
- [ ] Im Creator 1.0 auf A das Update-Paket für 1.0.1 bauen (Ergebnis: die Dateien `HaelpMi-Update-1.0.1.exe` und `.manifest`).
- Erwartung: Beide Dateien liegen im Ausgabeordner des Creators. Fehlt dafür eine Schaltfläche oder bricht der Bau ab: Wortlaut notieren, melden, stoppen. Ergebnis ist die Dateiversion 1.0.1; Ausgabeordner und Schlüssel (kommt aus Vaultwarden) zeigt der Creator an.

Schritt 8: Verwaltungs-PC auf 1.0.1
- [ ] Im Dashboard auf A, Reiter „Updates“: „Update-Dateien einlesen“ wählen und die beiden Dateien aus Schritt 7 auswählen. Dann „Nur diesen PC aktualisieren“.
- Erwartung: A aktualisiert sich (einige Minuten), das Dashboard öffnet wieder.

Schritt 9: Für alle freigeben
- [ ] Im selben Reiter „Für alle PCs freigeben“.
- Erwartung: Erst ein PC, dann der andere; der Reiter zeigt den Stand je PC.

Schritt 10: Warten
- [ ] Warten, bis B und C „aktuell“ melden; Uhrzeit notieren. Auf B und C erscheint vorher „HälpMi wird aktualisiert“: dort „Jetzt aktualisieren“ klicken, sonst nichts.
- Erwartung: Nach spätestens 60 Minuten sind beide aktuell. Dauert es länger oder erscheint eine Fehlermeldung: Wortlaut notieren, Schritt als ❌ markieren, mit Schritt 11 trotzdem weitermachen und melden.

Schritt 11: Alarme in alle Richtungen
- [ ] A an B und C (P1), B an A (P4), C an A (P4).
- Erwartung: alle kommen an.

Schritt 12: Version prüfen
- [ ] Auf jedem PC im Ordner `C:\Program Files\HaelpMi` bei `HaelpMi.Agent.exe` und `HaelpMi.UpdateService.exe` Rechtsklick, Eigenschaften, Details: Dateiversion.
- Erwartung: 1.0.1; im Task-Manager läuft genau ein `HaelpMi.Agent.exe`.

Schritt 13: Protokolldateien
- [ ] Auf jedem PC in `C:\ProgramData\HaelpMi` die Dateien `agent.log`, `audit.log` und das Betriebs-Log des Update-Dienstes öffnen (Editor) und nach „FEHLER“ suchen (Strg+F); der Dateiname des Update-Dienst-Logs steht im Ordner neben den anderen Logs.
- Erwartung: keine FEHLER-Zeilen. Vom Update-Dienst steht ein Eintrag zum Selbsttest mit Ergebnis „ok“. Jede FEHLER-Zeile abschreiben.

## Zusatzläufe

Nur wenn die Projektleitung sie ausdrücklich nennt. Jeder Lauf beginnt wieder mit zurückgesetzten VMs. Die Zusatzläufe stehen in der Protokollvorlage; die Projektleitung benennt, welche zu fahren sind, und beschreibt sie dann einzeln.

## Was Sie melden

- Pro Schritt: Uhrzeit, ✅ oder ❌.
- Bei ❌: Wortlaut der Meldung (ein Foto vom Bildschirm genügt), auf welchem PC, bei welchem Schritt. Die Logdateien lesen Sie in der VM ab; die Projektleitung holt sie bei Bedarf selbst von den VMs.
- Zum Schluss: Gesamtergebnis, Zahl der Handgriffe an B und C ab Schritt 8, Funde. Wenn ein Schritt ❌ ist, machen Sie, wenn möglich, mit dem nächsten weiter und melden alles gesammelt.
