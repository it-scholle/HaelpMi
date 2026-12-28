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

**Wer nutzt das wofür?** Eine einzelne Person prüft von Hand, ob der Weg eines Kunden funktioniert: alte Version einrichten, mit dem Install-Creator 1.0 selbst bauen, zwei Arbeitsplätze auf 1.0.0 bringen, das Update 1.0.1 bauen und verteilen, und dabei kommen Alarme immer an. Fachwissen über den Programmcode ist nicht nötig. Vorbereitet sind nur die beiden Install-Creator-Pakete (plus der Quellstand 1.0.1 für Schritt 7, nur auf A) und ein aktuelles Windows; auf A sind zusätzlich .NET SDK, Inno Setup und Bitwarden-CLI vorinstalliert. Alles andere erledigen Sie selbst, wie ein Kunde oder dessen Betreuer: es sind keine fertigen Installer vorbereitet.

Begriffe:
- **Handgriff**: jede Bedienung an B oder C außer dem Schließen von Alarm-Fenstern und dem Klick auf „Jetzt aktualisieren“ im Update-Hinweis (der Klick wird mitgezählt, ist aber erlaubt).
- **Test-Installer**: Häkchen im Creator; der Installer trägt dann eine Test-Kennzeichnung und eine eigene Test-Kundennummer. Er verhält sich sonst wie ein Kunden-Installer. **Kundennummer** ist die Nummer, die Sie im Creator sehen; die interne Kundengruppe (lange Kennung) gehört dazu und wird automatisch vergeben, Sie müssen sie nie eintragen.
- **Räume**: A heißt Raum „Empfang“ (Nr. 1), B „Bürgerbüro 1“ (Nr. 2), C „Besprechung“ (Nr. 3). Der Installer fragt beim Einrichten nach Raumbezeichnung und Raumnummer: so eintragen.
- **Projektleitung melden**: Sie melden Funde in Ihrem Protokoll an Hannes bzw. der Projektleitung, die Sie beauftragt hat (nicht von den VMs aus).
- **A** ist der Verwaltungs-PC (VM 9110, Adresse 10.10.30.110). **B** und **C** sind normale Arbeitsplätze (VM 9111 mit 10.10.30.111, VM 9112 mit 10.10.30.112). Anmeldung an allen dreien als `hmadmin` oder als `hmtest`.
- **Creator 0.46.1** und **Creator 1.0**: die zwei Pakete des Install-Creators (je eine ZIP-Datei im Ordner Downloads). Mit dem Creator bauen Sie die Installer.
- **Dashboard**: das Verwaltungsfenster auf A (Startmenü „HälpMi Konfiguration“, dann „Admin-Dashboard öffnen“).
- **Alarm** heißt hier eine Übung. Auslösen mit dem Tastenkürzel des Profils; nachsehen im Tray-Symbol (rechte Maustaste, „HälpMi konfigurieren“, „Meine Alarme“, Spalte „Tastenkürzel“).
- **Profil**: eine Alarm-Regel, die Sie selbst im Dashboard anlegen: P1 geht von A an B und C und gilt als „bestätigt“, wenn 2 Empfänger reagiert haben. P4 geht von B und C an A.

Dauer: mehrere Stunden, das meiste ist Bauen und Warten. Jeder Zusatzlauf etwa 30 bis 60 Minuten.

Regel für den Update-Ablauf (Schritt 8 bis 10): B und C bedienen Sie nicht. Erlaubt ist nur der Klick auf „Jetzt aktualisieren“ im Hinweis „HälpMi wird aktualisiert“ und das Schließen von Alarm-Fenstern; jeden Klick auf „Jetzt aktualisieren“ zählen Sie als Handgriff. Ab Schritt 11 dürfen Sie B und C zum Auslösen von Alarmen und zum Nachsehen (Version, Logs) benutzen; das zählt nicht. Jeder andere Eingriff in den Update-Ablauf macht den Lauf ungültig: aufschreiben, stoppen, Projektleitung melden (`leitstand report frieda`).

## Voraussetzungen (nur auf A, bereits installiert)

Der Install-Creator baut die Installer selbst aus dem mitgelieferten Quellcode. Dafür braucht A drei Programme. Auf A sind .NET SDK 10, Inno Setup und Bitwarden-CLI bereits installiert (Stand 15.12.2026); im Test prüfen Sie nur, dass der Creator sie findet. Sie installieren nichts nach. B und C brauchen nichts davon. A braucht durchgehend Internet (Pakete werden beim Bauen geladen, Vaultwarden muss erreichbar sein).

| Programm | Wofür | Installiert auf A (Stand 15.12.2026) |
|---|---|---|
| .NET SDK 10 (x64) | Creator baut damit das Programm | 10.0.405 |
| Inno Setup | Creator baut damit die Installer-Dateien | 7.1.1 |
| Bitwarden-CLI (`bw.exe`) | Creator 1.0 holt Kunden und Schlüssel aus Vaultwarden; das Update-Skript in Schritt 7 holt den Update-Schlüssel | 2026.11.2 |

- Prüfen (neues PowerShell-Fenster; die Ausgaben sollen zu den Versionen in der Tabelle passen): `dotnet --list-sdks` zeigt eine Zeile mit `10.`, `bw --version` zeigt eine Versionsnummer, `C:\Program Files\Inno Setup 7\ISCC.exe` ist vorhanden. Ein bereits offenes Fenster oder ein schon laufender Creator kennt den neuen Suchpfad nicht: Fenster bzw. Creator neu öffnen.
- Inno Setup: Nur die angegebene Version ist getestet (1.0: 7.1.1, Creator 0.46.1: 7.0.2). Der Creator 1.0 lädt 7.1.1 beim ersten Bau selbst (mit Prüfsumme, ohne Adminrechte, in `%LocalAppData%\HaelpMi-InstallCreator\inno`), wenn er keine passende Installation findet; das Protokoll zeigt „Inno Setup: <Version>“ und das Laden. Offline oder bei falscher Prüfsumme bricht er mit Meldung ab. Der Creator 0.46.1 prüft und lädt nichts. Mit der falschen Version abstürzende Installer (Access violation) sind kein Produktfehler.
- Der Creator 0.46.1 braucht nur .NET SDK und Inno Setup, kein Vaultwarden und kein Internet außer für das Laden der Pakete.
- Fehlt ein Programm ganz (z. B. weil A nicht auf dem vorbereiteten Stand ist): nicht nachinstallieren, aufschreiben und der Projektleitung melden (`leitstand report frieda`).
- Findet der Creator oder das Skript ein Programm trotzdem nicht, ist die Meldung ein Testgegenstand: Wortlaut notieren, ob sie sagt, was zu tun ist.

## Vorher

- [ ] Alle drei VMs laufen (Windows 11, aktueller Stand; auf A zusätzlich die drei Voraussetzungen, sonst nichts installiert). Anmeldung an der Proxmox-Konsole als `hmadmin` (Adresse der Proxmox-Oberfläche und Passwort stehen in der Übergabe-Nachricht der Projektleitung, die Sie zusammen mit dieser Checkliste bekommen).
- [ ] Im Ordner Downloads (`C:\Users\hmadmin\Downloads` und `C:\Users\hmtest\Downloads`, die Pakete liegen in beiden Profilen) liegen auf A, B und C die beiden Creator-Pakete `HaelpMi-InstallCreator-0.46.1.zip` und `HaelpMi-InstallCreator-1.0.0.zip`; auf A zusätzlich der Quellstand `HaelpMi-InstallCreator-1.0.1.zip`.
- [ ] Prüfsummen: in PowerShell `Get-FileHash -Algorithm SHA256 <Datei>` im Ordner Downloads; die Werte müssen mit diesen übereinstimmen (Stand 15.12.2026). Wenn nicht: nicht starten, melden.
  - `HaelpMi-InstallCreator-0.46.1.zip`: `b1db0dd5ded357ef0eb80f23a987d7cbf5bf036aab9459a570929cf1f66034f3`
  - `HaelpMi-InstallCreator-1.0.0.zip`: `c606cb89bc686be839287b4e4efe115d4bec9d090087772c9e4c86135487836b`
  - `HaelpMi-InstallCreator-1.0.1.zip` (nur auf A): `df20765658589bfc555d126d5e0d1b7a858e065e4b5ddc8f1318821b74317733`
- [ ] Dateien von A nach B und C kopieren (nötig in Schritt 1 und 5): in PowerShell auf A `scp -O <Datei> hmadmin@10.10.30.111:C:/Users/hmadmin/Downloads/` (und `.112`), Passwort von `hmadmin`; danach auf B bzw. C den Hash prüfen. Alternativ die Übertragung per Remote-Desktop-Zwischenablage.
- [ ] Zeit auf den drei VMs gleich (Windows-Einstellungen, Uhrzeit); falls die VMs nicht frisch auf dem Snapshot `clean-base` stehen, melden. Töne: Läuft kein Ton in der VM, notieren und den Signalton als „nicht prüfbar“ eintragen.
- [ ] Protokollvorlage `docs/generalprobe/handtest-vorlage.md` kopieren und öffnen; zu jedem Schritt Uhrzeit und Ergebnis eintragen. Am Handy genügt eine Notiz mit denselben Angaben.
- [ ] Ihre Vaultwarden-Zugangsdaten (Adresse, E-Mail, Master-Passwort, ggf. Code für den zweiten Faktor) halten Sie bereit. Sie geben sie nur im Creator 1.0 und im Update-Skript ein, nie in eine Datei oder ins Protokoll. Passwörter der Installer notieren Sie nur auf Papier oder im Passwortmanager, nie in der Protokollvorlage.
- [ ] Voraussetzungen auf A mit den Prüfbefehlen oben bestätigt (.NET SDK 10, Inno Setup, Bitwarden-CLI sind vorinstalliert).

## Hauptablauf

Schritt 1: Alte Version einrichten (etwa 45 bis 90 Minuten, das meiste ist Bauen)
- [ ] Auf A das ZIP „Creator 0.46.1“ nach `C:\Handtest` entpacken (Rechtsklick „Alle extrahieren“ oder `Expand-Archive`; kurzer Pfad); es entsteht der Ordner `C:\Handtest\HaelpMi-InstallCreator-0.46.1`. Darin `tools\InstallCreator\Start.cmd` doppelklicken, nicht die `.exe` direkt. Der erste Start kann einige Minuten dauern, wenn der Creator sich zuerst selbst neu baut (dafür das vorinstallierte .NET SDK).
- [ ] Im Creator: Häkchen „Test-Installer“ setzen, Kundenname `Handtest`, Kundennummer den Vorschlag übernehmen (merken, Sie brauchen sie in Schritt 2). „Admin-Installer erstellen“; das Passwort erscheint unten und wird nirgends gespeichert: notieren. Den Admin-Installer (Ordner `installer\Output`) auf A ausführen.
- [ ] Im Creator Reiter „Lizenzen“: für diesen Kunden eine Lizenz für mindestens 5 Geräte erstellen; den Lizenzschlüssel im Dashboard auf A einspielen (Reiter „Geräte / Lizenz“).
- [ ] Im Dashboard von A den User-Installer exportieren (landet in Downloads), auf B und C kopieren und dort ausführen.
- [ ] Im Dashboard Profil P1 und Profil P4 anlegen (Alarm-Regeln mit eigenem Tastenkürzel, Empfänger wie im Begriffsabschnitt) und mit P1 einen Alarm auslösen. Tastenkürzel: im Profil das Feld „Tastenkürzel“ anklicken und die Tasten drücken, z. B. Strg+Alt+F9 für P1 und Strg+Alt+F10 für P4; notieren. Der Admin-Installer fragt nach Raum (siehe Räume) und dem Passwort aus dem Creator; die User-Installer auf B und C brauchen kein Passwort.
- Erwartung: B und C zeigen ein rotes Fenster mit Raum und Signalton. Fenster schließen. 

Schritt 2: Creator 1.0 und Admin-Installer 1.0.0 bauen (etwa 30 bis 60 Minuten)
- Die Bitwarden-CLI ist auf A bereits installiert (`bw --version` prüfen).
- [ ] Auf A das ZIP „Creator 1.0“ ebenfalls nach `C:\Handtest` entpacken (Ordner `HaelpMi-InstallCreator-1.0.0`) und dort über `tools\InstallCreator\Start.cmd` starten. Anmelden: Vaultwarden-Adresse (mit `https://`), E-Mail, Master-Passwort, bei Bedarf Code (bei „E-Mail“ zuerst ohne Code auf „Anmelden“ klicken, dann kommt die Nachricht mit dem Code).
- [ ] Beim allerersten Anmelden fragt der Creator, ob er mit leerem Bestand beginnen soll: „Ja“ (Ihr Tresor hat noch keine Kundendaten dieses Creators).
- [ ] Wichtig für „denselben Kunden“: Der Creator 1.0 kennt den Kunden aus Schritt 1 nicht von selbst. Der Creator 0.46.1 hat Kunden, Lizenzen und Schlüssel in Dateien unter `%LOCALAPPDATA%\HaelpMi.InstallCreator\` abgelegt, Creator 1.0 liest nur aus Vaultwarden. Deshalb zuerst Reiter „Kundendaten“, „Alte Daten übernehmen …“, Standardordner lassen, „Weiter“, Zahlen ansehen (1 Testkunde, 1 Lizenz erwartet), „Jetzt übernehmen“. Danach im Reiter „Lizenzen“ nachsehen: Kunde „Handtest“ mit der Kundennummer aus Schritt 1 ist da. Die alten Dateien lassen Sie liegen (nicht „sicher löschen“); die VM wird danach ohnehin zurückgesetzt.
- [ ] Im Reiter „Installer erstellen“ Häkchen „Test-Installer“ setzen, denselben Kundennamen und dieselbe Kundennummer wie in Schritt 1 eintragen, Admin-Installer bauen; Passwort notieren.
- Erwartung: Der Bau läuft ohne Handgriffe außerhalb des Creators durch und endet mit einer Erfolgsmeldung. Meldungen mit Lösungsweg im Wortlaut notieren. Der Testkunde liegt danach in Ihrem Vaultwarden (Eintrag „HälpMi InstallCreator – Kundendaten“); er bleibt dort und ist kein Fehler.
- Zu beobachten: Behält der Kunde dieselbe Kundengruppe und Lizenz wie in Schritt 1? Laut Entwicklerdoku bleiben Kundengruppe und Lizenzschlüssel eines übernommenen Kunden gleich; ob der Admin-Installer 1.0.0 die bestehende Installation von Schritt 1 ohne Neu-Einrichtung übernimmt, zeigt Schritt 3 (Gruppen und Profile noch da). Geht Schritt 3 schief („fremde Gruppe“, Profile weg), ist das der Fund; Schritt 3 bekommt dann das ❌, Schritt 2 nur, wenn der Bau selbst scheitert.

Schritt 3: Verwaltungs-PC zuerst
- [ ] Auf A den neuen Admin-Installer 1.0.0 ausführen.
- Erwartung: Das Dashboard öffnet sich, Gruppen und Profile sind noch da. Ein Alarm von A erreicht B und C.

Schritt 4: Geräte verifizieren (B und C sind hier noch auf 0.46.1; erscheinen sie nicht, nach Schritt 5 wiederholen und das notieren)
- [ ] Im Dashboard auf A, Reiter „Geräte / Updates“: „Alle angezeigten verifizieren“ wählen. Zeigen A und B bzw. C dabei Prüfwörter an (kurze Wörter zur Kontrolle), müssen sie auf beiden Geräten gleich sein.
- Erwartung: B und C stehen als „verifiziert“ da.

Schritt 5: Arbeitsplätze auf 1.0.0
- [ ] Im Dashboard auf A den User-Installer 1.0.0 exportieren, auf B und C kopieren und dort ausführen.
- Erwartung: keine Frage nach Raum, keine Firewall-Abfrage.

Schritt 6: Alarmprobe
- [ ] Nach den Schritten 3, 4 und 5 je einen Alarm mit Profil P1 von A auslösen (der Alarm in Schritt 3 zählt dazu).
- Erwartung: kommt jedes Mal an B und C an.

Schritt 7: Update 1.0.1 bauen (etwa 20 bis 40 Minuten)
Im Creator gibt es dafür keine Schaltfläche. Das Update-Paket baut und signiert ein Skript, das im Quellstand 1.0.1 liegt. Der Update-Schlüssel kommt aus Vaultwarden; das Skript zeigt ihn nie an und legt ihn nur für wenige Sekunden als Datei im eigenen Temp-Ordner ab (danach überschrieben und gelöscht).
- [ ] Auf A in PowerShell:
  ```
  Expand-Archive -LiteralPath $HOME\Downloads\HaelpMi-InstallCreator-1.0.1.zip -DestinationPath C:\Handtest
  cd C:\Handtest\HaelpMi-InstallCreator-1.0.1
  powershell -ExecutionPolicy Bypass -File tools\UpdatePaket\update-paket-bauen.ps1 -ErwarteteVersion 1.0.1
  ```
- [ ] Das Skript baut die Nutzlast (vier Programme, mehrere Minuten), kompiliert den Update-Installer, fragt Adresse und Zugangsdaten Ihres Vaultwarden ab (E-Mail, Master-Passwort, ggf. Code), signiert, prüft die Signatur gegen den im Programm eingebauten Schlüssel und meldet sich von Vaultwarden wieder ab.
- Erwartung: Das Skript endet mit „Fertig“ und zeigt zwei Zeilen mit Prüfsumme und Pfad: `C:\Handtest\update-paket-1.0.1\HaelpMi-Update-1.0.1.exe` und `...manifest`. Die Prüfsummen tragen Sie in die Protokollvorlage ein. Bricht es mit „ABBRUCH: …“ ab, steht dort der Grund und der nächste Schritt; Wortlaut notieren. „Der öffentliche Schlüssel in Vaultwarden ist nicht der, der im Programm eingebaut ist“ heißt: falscher Schlüssel im Tresor; nicht weitermachen, melden.
- Das Paket hat den Kanal „produktiv“; das nehmen Geräte mit Test-Installer und Kunden-Installer gleichermaßen an. Zeigt „Update-Dateien einlesen“ später „Testpaket“ oder „falscher Kanal“, notieren.

Schritt 8: Verwaltungs-PC auf 1.0.1
- [ ] Im Dashboard auf A, Reiter „Geräte / Updates“: „Update-Dateien einlesen“ wählen und die beiden Dateien aus Schritt 7 (Ordner `C:\Handtest\update-paket-1.0.1`) auswählen. Dann in der Zeile von A „Aktualisieren“.
- Erwartung: A aktualisiert sich (einige Minuten), das Dashboard öffnet wieder.

Schritt 9: Für alle freigeben
- [ ] Im selben Reiter „Alle aktualisieren“.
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
- [ ] Auf jedem PC in `C:\ProgramData\HaelpMi` die Dateien `agent.log`, `audit.log` und aus `C:\Program Files\HaelpMi-Update\` die Dateien `service.log` und `audit.log` des Update-Dienstes öffnen (Editor) und nach „FEHLER“ suchen (Strg+F).
- Erwartung: keine FEHLER-Zeilen. In `service.log` steht ein Eintrag zum Selbsttest (Suche „Selbsttest“) mit Ergebnis „ok“. Jede FEHLER-Zeile abschreiben.

## Zusatzläufe

Nur wenn die Projektleitung sie ausdrücklich nennt. Jeder Lauf beginnt wieder mit zurückgesetzten VMs. Die Projektleitung benennt, welche zu fahren sind, und beschreibt sie dann einzeln; ohne diese Nennung entfallen sie.

## Was Sie melden

- Pro Schritt: Uhrzeit, ✅, ❌ oder „nicht ausgeführt“ (mit Grund). Das ausgefüllte Protokoll geben Sie als Datei oder Foto an die Projektleitung zurück, die es ins Repo legt; Sie brauchen dafür keinen Zugang.
- Prüfsummen der selbst gebauten Installer und des Update-Pakets (`Get-FileHash`) tragen Sie nach dem jeweiligen Bau in die Vorlage ein (Admin- und User-Installer).
- Bei ❌: Wortlaut der Meldung (ein Foto vom Bildschirm genügt), auf welchem PC, bei welchem Schritt. Die Logdateien lesen Sie in der VM ab; die Projektleitung holt sie bei Bedarf selbst von den VMs.
- Zum Schluss: Gesamtergebnis, Zahl der Handgriffe an B und C ab Schritt 8, Funde. Wenn ein Schritt ❌ ist, machen Sie, wenn möglich, mit dem nächsten weiter und melden alles gesammelt.
