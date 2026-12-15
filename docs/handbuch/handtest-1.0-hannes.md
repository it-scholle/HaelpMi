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

**Wer nutzt das wofür?** Eine einzelne Person prüft von Hand, ob zwei Arbeitsplätze ohne Eingriff von der alten Version über 1.0.0 auf 1.0.1 kommen und Alarme dabei immer ankommen. Fachwissen ist nicht nötig. Die Vorbereitung (Installer kopieren, VMs zurücksetzen, Lizenz, Profile) ist vorher erledigt.

Begriffe:
- **A** ist der Verwaltungs-PC (VM 9110). **B** und **C** sind normale Arbeitsplätze (VM 9111, 9112).
- **Dashboard**: das Verwaltungsfenster auf A (Startmenü „HälpMi Konfiguration“, dann „Admin-Dashboard öffnen“).
- **Alarm** heißt hier eine Übung. Auslösen mit dem Tastenkürzel des Profils; nachsehen im Tray-Symbol (rechte Maustaste, „HälpMi konfigurieren“, „Meine Alarme“, Spalte „Tastenkürzel“).
- **Profil**: eine Alarm-Regel. P1 geht von A an B und C und gilt als „bestätigt“, wenn 2 Empfänger reagiert haben. P2 geht von A nur an B. P4 geht von B und C an A. Die Profile sind vorbereitet; Sie legen nichts an, wenn sie schon da sind.

Dauer: etwa 2 Stunden Hauptablauf, das meiste ist Warten. Jeder Zusatzlauf etwa 30 bis 60 Minuten.

Regel für den ganzen Lauf: Ab Schritt 6 fassen Sie B und C nicht mehr an. Erlaubt ist nur der Klick auf „Jetzt aktualisieren“ im Hinweis „HälpMi wird aktualisiert“ und das Schließen von Alarm-Fenstern. Jeder andere Handgriff macht den Lauf ungültig: aufschreiben, stoppen, Projektleitung melden.

## Vorher

- [ ] Alle drei VMs laufen. Anmeldung an der Proxmox-Konsole als `hmadmin` (Passwort aus der Übergabe der Projektleitung).
- [ ] Protokollvorlage `docs/generalprobe/handtest-vorlage.md` kopieren und öffnen; zu jedem Schritt Uhrzeit und Ergebnis eintragen. Am Handy genügt eine Notiz mit denselben Angaben.
- [ ] Prüfsummen: in PowerShell `Get-FileHash <Datei>` im Ordner Downloads; sie müssen mit den Werten im Protokoll übereinstimmen. Wenn nicht: nicht starten, melden.

## Hauptablauf

Schritt 1: Alte Version einrichten
- [ ] Auf A den Admin-Installer 0.46.1 ausführen, auf B und C den User-Installer 0.46.1.
- [ ] Auf A einen Alarm mit Profil P1 auslösen.
- Erwartung: B und C zeigen ein rotes Fenster mit Raum und Signalton. Fenster schließen.

Schritt 2: Verwaltungs-PC zuerst
- [ ] Auf A den Admin-Installer 1.0.0 ausführen (Passwort aus der Übergabe).
- Erwartung: Das Dashboard öffnet sich, Gruppen und Profile sind noch da. Ein Alarm von A erreicht B und C.

Schritt 3: Geräte zulassen
- [ ] Im Dashboard auf A, Reiter „Geräte / Lizenz“: „Alle zulassen“ wählen. Zeigen A und B bzw. C dabei Prüfwörter an (kurze Wörter zur Kontrolle), müssen sie auf beiden Geräten gleich sein.
- Erwartung: B und C stehen als „zugelassen“ da.

Schritt 4: Arbeitsplätze auf 1.0.0
- [ ] Auf B, dann auf C den User-Installer 1.0.0 ausführen. Das ist die letzte Bedienung an B und C.
- Erwartung: keine Frage nach Raum, keine Firewall-Abfrage.

Schritt 5: Alarmprobe
- [ ] Nach den Schritten 2, 3 und 4 je einen Alarm von A auslösen.
- Erwartung: kommt jedes Mal an B und C an.

Schritt 6: Verwaltungs-PC auf 1.0.1
- [ ] Im Dashboard auf A, Reiter „Updates“: „Update-Dateien einlesen“ wählen und die beiden Dateien `HaelpMi-Update-1.0.1.exe` und `.manifest` aus Downloads auswählen. Dann „Nur diesen PC aktualisieren“.
- Erwartung: A aktualisiert sich (einige Minuten), das Dashboard öffnet wieder.

Schritt 7: Für alle freigeben
- [ ] Im selben Reiter „Für alle PCs freigeben“.
- Erwartung: Erst ein PC, dann der andere; der Reiter zeigt den Stand je PC.

Schritt 8: Warten
- [ ] Warten, bis B und C „aktuell“ melden; Uhrzeit notieren. Auf B und C erscheint vorher „HälpMi wird aktualisiert“: dort „Jetzt aktualisieren“ klicken, sonst nichts.
- Erwartung: Nach spätestens 60 Minuten sind beide aktuell. Dauert es länger oder erscheint eine Fehlermeldung: Wortlaut notieren, Schritt als ❌ markieren, mit Schritt 9 trotzdem weitermachen und melden.

Schritt 9: Alarme in alle Richtungen
- [ ] A an B und C (P1), B an A (P4), C an A (P4).
- Erwartung: alle kommen an.

Schritt 10: Version prüfen
- [ ] Auf jedem PC im Ordner `C:\Program Files\HaelpMi` bei `HaelpMi.Agent.exe` und `HaelpMi.UpdateService.exe` Rechtsklick, Eigenschaften, Details: Dateiversion.
- Erwartung: 1.0.1; im Task-Manager läuft genau ein `HaelpMi.Agent.exe`.

Schritt 11: Protokolldateien
- [ ] Auf jedem PC in `C:\ProgramData\HaelpMi` die Dateien `agent.log`, `audit.log` und das Betriebs-Log des Update-Dienstes öffnen und nach „FEHLER“ suchen.
- Erwartung: keine FEHLER-Zeilen. Vom Update-Dienst steht ein Eintrag zum Selbsttest mit Ergebnis „ok“. Jede FEHLER-Zeile abschreiben.

## Zusatzläufe

Nur wenn die Projektleitung sie ausdrücklich nennt. Jeder Lauf beginnt wieder mit zurückgesetzten VMs. Die Liste und genaue Beschreibung der Zusatzläufe (auch in der Protokollvorlage) liegt bei der Projektleitung, die die gewünschten Läufe benennt; die wichtigsten sind: C bei der Freigabe ausgeschaltet, zwei Windows-Konten auf C, Neustart mitten im Update, Sperren mit Win+L, Hinweis ignorieren.

## Was Sie melden

- Pro Schritt: Uhrzeit, ✅ oder ❌.
- Bei ❌: Wortlaut der Meldung (ein Foto vom Bildschirm genügt), auf welchem PC, bei welchem Schritt. Die Logdateien lesen Sie in der VM ab; die Projektleitung holt sie bei Bedarf selbst von den VMs.
- Zum Schluss: Gesamtergebnis, Zahl der Handgriffe an B und C ab Schritt 6, Funde. Wenn ein Schritt ❌ ist, machen Sie, wenn möglich, mit dem nächsten weiter und melden alles gesammelt.
