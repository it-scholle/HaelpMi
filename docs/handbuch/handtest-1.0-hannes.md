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

**Wer nutzt das wofür?** Eine einzelne Person prüft von Hand, ob ein Gerät ohne Eingriff von der alten Version über 1.0.0 auf 1.0.1 kommt und Alarme dabei immer funktionieren. Vorwissen über den Aufbau von HälpMi ist nicht nötig. Die Vorbereitung (Installer kopieren, VMs zurücksetzen, Lizenz, Profile) ist vorher erledigt. Die ausführliche Fassung für Entwickler steht in `entwickler-generalprobe-1-0`.

Begriffe: **A** ist der Verwaltungs-PC (Admin, VM 9110), **B** und **C** sind normale Arbeitsplätze (VM 9111 und 9112). Alarm heißt hier eine Übung, kein echter Notfall.

Geschätzte Dauer: etwa 2 Stunden für den Hauptablauf, dazu etwa 1 Stunde pro gewähltem Zusatzlauf. Das meiste Warten passiert von allein; Sie müssen nicht daneben sitzen.

## Vorher

1. Alle drei VMs laufen und sind mit der Konsole in Proxmox (pve-nzxt) erreichbar. Anmeldung an jeder VM als Benutzer `hmadmin`.
2. Die Protokollvorlage `docs/generalprobe/handtest-vorlage.md` kopieren (Datum im Dateinamen) und neben sich öffnen. Uhrzeit bei jedem Schritt eintragen.
3. Die Installer liegen auf jedem PC im Ordner Downloads von `hmadmin`. Die Prüfsummen stehen im Protokoll.

## Hauptablauf

1. Auf A den Admin-Installer der alten Version (0.46.1) ausführen, auf B und C den User-Installer derselben Version. Auf A zwei Alarme einrichten: P1 (Empfänger B und C, Schwelle 2) und P2 (Empfänger nur B, Schwelle 1). Alarm von A auslösen. Erwartung: B und C zeigen das rote Fenster mit Ton.
2. Auf A den Admin-Installer 1.0.0 ausführen (über die alte Version, Passwort aus der Übergabe). Das Dashboard muss sich öffnen und alles Eingerichtete zeigen. Alarm A an B und C geht noch.
3. Auf A im Dashboard B und C zulassen („Alle zulassen“). Die Prüfwörter am Gerät und im Dashboard müssen gleich sein, wenn sie angezeigt werden.
4. Auf B und dann auf C den User-Installer 1.0.0 ausführen. Es darf keine Frage nach Raum oder Firewall kommen.
5. Nach jedem der Schritte 2 bis 4 einen Alarm von A an B und C auslösen. Erwartung: kommt jedes Mal an.

Ab hier **nichts mehr an B und C bedienen**, außer dem Hinweis „HälpMi wird aktualisiert“ mit „Jetzt aktualisieren“.

6. Auf A im Reiter „Updates“ die Version 1.0.1 einlesen und „Nur diesen PC aktualisieren“ wählen. Erwartung: A aktualisiert sich, das Dashboard öffnet wieder.
7. Auf A „Für alle PCs freigeben“ wählen. Im Reiter „Updates“ sehen Sie den Stand je PC.
8. Warten, bis B und C „aktuell“ melden (Uhrzeit notieren). Auf B und C erscheint vorher der Hinweis „HälpMi wird aktualisiert“; dort „Jetzt aktualisieren“ klicken, sonst nichts.
9. Alarme in alle Richtungen auslösen: A an B und C, B an A, C an A. Erwartung: alle kommen an.
10. Auf jedem PC prüfen: `HaelpMi.Agent.exe` und `HaelpMi.UpdateService.exe` im Installationsordner haben die Version 1.0.1 (Rechtsklick, Eigenschaften, Details); im Task-Manager läuft genau ein Agent je Sitzung.
11. Die Protokolldateien unter `C:\ProgramData\HaelpMi` auf jedem PC ansehen. Keine Einträge der Stufe FEHLER außer erwarteten; der Selbsttest nach dem Update ist ausgewiesen.

## Zusatzläufe (nur nach Absprache, getrennt protokollieren)

Reihenfolge nach Wichtigkeit: C aus bei der Freigabe, Zwei Sitzungen auf C, Neustart mitten im Update, Win+L auf B, Hinweis ignorieren. Die genaue Beschreibung steht im Abschnitt „Zusatzläufe“ von `entwickler-generalprobe-1-0`.

## Was Sie melden

Pro Schritt: Uhrzeit, geht oder geht nicht. Bei einem Fehler: Wortlaut der Meldung oder Foto vom Bildschirm, auf welchem PC, bei welchem Schritt. Dazu die Dateien `agent.log` und `audit.log` des PCs.

Ein Handgriff an B oder C ab Schritt 6 (außer dem Klick auf den Hinweis) macht den Lauf ungültig. Notieren Sie ihn trotzdem und beginnen Sie von vorn, nachdem die VMs zurückgesetzt wurden.

Ergebnis an die Projektleitung: ✅ oder ❌, Zahl der Handgriffe, Funde, und die ausgefüllte Vorlage als Datei.
