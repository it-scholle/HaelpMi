# Betrieb

## Installation und Start

- Bauen, signieren, Installer erzeugen: `docs/handbuch/entwickler-bauen-und-installieren.md`.
- An den Kunden geht nur der **Admin-Installer** (aus dem Install-Creator, Start über
  `tools/InstallCreator/Start.cmd`). User-Installer exportiert der Admin anschließend selbst aus
  dem Admin-Dashboard.
- Nach der Installation startet `HaelpMi.Agent` bei jeder Anmeldung über eine geplante Aufgabe
  (`schtasks`, `/SC ONLOGON /RL LIMITED`). Der Update-Dienst wird auf `release-1.0-MVP` nicht
  installiert; neue Versionen kommen per neuem Installer.
- Beide Installer legen eingehende Firewall-Programmregeln an: „HälpMi Agent“ für
  `HaelpMi.Agent.exe`, der Admin-Installer zusätzlich „HälpMi Konfiguration“ für
  `HaelpMi.Config.exe` (das Dashboard öffnet eigene Sockets). Die Deinstallation entfernt sie.
  Die Regeln entstehen vor dem ersten Start eines HälpMi-Programms, auch bei Reparatur und
  Update. Hat jemand eine frühere Windows-Abfrage „Zugriff zulassen?“ abgebrochen, legt Windows
  Inbound-Block-Regeln „HaelpMi.Agent“ bzw. „HaelpMi.Config“ an, die die Allow-Regel schlagen.
  Installation und Reparatur entfernen lokale Inbound-Block-Regeln, deren Programm genau
  `HaelpMi.Agent.exe` oder `HaelpMi.Config.exe` im Programmordner ist, und schreiben jede
  entfernte Regel als „Block-Regel entfernt: …“ ins Setup-Log. Per GPO verteilte Regeln bleiben
  unberührt (Prüfung: `Get-NetFirewallRule -Action Block -ErrorAction SilentlyContinue`).
  Wer die Firewall per GPO verwaltet und lokale Regeln nicht zulässt, gibt die beiden Programme
  oder die Ports aus `docs/architektur.md` dort frei.

## Installation

- Installationsordner ist immer `C:\Program Files\HaelpMi`. Eine andere Angabe mit `/DIR` lehnt der Installer ab. Liegt
  HälpMi schon an einem anderen Ort, bricht er ab: dort deinstallieren, die Frage nach den Einstellungen mit „Nein“
  beantworten, dann neu installieren. Geräte-ID, Lizenz und Konfiguration bleiben dabei erhalten.
- Admin-Installer: Die Seite „Zugang zum Dashboard“ schlägt die angemeldete Person vor, auch wenn ein fremder Administrator
  die Windows-Abfrage bestätigt. Nur das bestätigte Konto kann das Dashboard öffnen und den Admin-Schlüssel nutzen. Zum
  Wechseln den Admin-Installer erneut ausführen und das Konto ändern.
- Stiller Admin-Lauf: `/VERYSILENT /SUPPRESSMSGBOXES /PASSWORD=… /KONTO=Domäne\Name`. Ohne `/KONTO` bleibt das bisherige
  Konto; gibt es keines, gilt die Person der laufenden Sitzung. Beim ersten Update
  von vor 1.0 ist nur der Name ohne Domäne bekannt: dann `/KONTO` immer angeben, sonst zählt bei gleichem Namen das lokale Konto. Inno Setup schreibt
  die Kommandozeile samt Passwort ins Setup-Log (`/LOG=…`, sonst `%TEMP%\Setup Log ….txt`): das Log danach löschen und vor dem
  Weitergeben prüfen. Beim Lauf mit Assistent steht das Passwort nicht im Log.
- Exit-Code 7: Abbruch vor dem Kopieren, z. B. weil der Programmordner nicht ausreichend geschützt ist (im Setup-Log „Rückgabecode 3“) oder
  sich nicht prüfen lässt (anderer Code ungleich 0).
  Deinstallieren und dabei die Einstellungen behalten, den Ordner löschen, neu installieren.
- Exit-Code 20: HälpMi ist installiert, aber Schlüssel oder Ausweise fehlen. Der Grund mit Lösungsweg steht im Setup-Log
  („Ausweise nicht eingerichtet: …“). Meist hilft ein erneuter Lauf desselben Installers.
- Meldung „Reparatur nötig“ am HälpMi-Symbol: Beim Start passte der Schlüssel oder Ausweis nicht. Denselben Installer erneut
  ausführen, Geräte-ID und Einstellungen bleiben. Der Grund steht im Betriebs-Log.
- Ist ein Installer gesperrt (Meldung „neuen Installer anfordern“), hilft nur ein neu gebauter.

## Konfiguration

- Gerätezustand und synchronisierte Konfiguration: `%ProgramData%\HaelpMi` (Dateien siehe
  `docs/architektur.md`, Abschnitt "Datenhaltung").
- Installer-fixe Werte (`CustomerGroupId`, Rolle, Test-Installer, Kundenwurzel): `deployment.json` im
  Programmverzeichnis. Wird vom laufenden Programm nie neu geschrieben. Der Installer schreibt
  `settings.json` (nur bei der Erstinstallation), `installed-by.json` (User-Installer: nur beim ersten Mal;
  Admin-Installer: bei jedem Lauf mit dem bestätigten Konto) und
  `deployment.json` (bei jedem Lauf) vor dem ersten Start eines HälpMi-Programms; das Setup-Log
  (`/LOG=…`) enthält dazu je eine Zeile „Installationsdatei geschrieben: …“ bzw. „Installationsdatei
  vorhanden, unverändert: …“.
- Konfigurationsänderungen erfolgen im Admin-Dashboard und werden per Hot-Reload an alle Geräte
  im Kreis verteilt.

## Logs

| Log | Ablageort | Inhalt |
|---|---|---|
| Betriebs-Log `agent.log`, `config.log` | wie `crash.log` | Betriebsereignisse je Prozess, siehe unten |
| `crash.log` (Agent, Config, UI) | `%ProgramData%\HaelpMi\` | unbehandelte Ausnahmen (Typ, Meldung, Stacktrace), nie Alarmtext |
| `audit.log` | wie `crash.log` | Ereignis-Metadaten (wer hat was wann ausgelöst/empfangen), nie Alarmtext |
| `crash.log` (Install-Creator) | `%LocalAppData%\HaelpMi-InstallCreator\` | unbehandelte Ausnahmen des Entwickler-Tools |

Betriebs-Log (`src/HaelpMi.Core/Diagnostics/BetriebsLog.cs`):

- Eine Datei je Prozess mit festem Namen: `agent.log` (Agent, auch die kurzen Sondermodi des Installers),
  `config.log` (Konfiguration und Dashboard). Mehrere Agents auf einem Terminalserver (einer je Sitzung)
  schreiben in dieselbe `agent.log`, die Zeilen tragen die Prozess-ID; Grenzen und Umbenennung gelten für die
  gemeinsame Datei.
- Je Eintrag eine JSON-Zeile: `zeit` (Ortszeit mit Zone), `stufe` (FEHLER, WARNUNG, INFO, DEBUG), `prozess`,
  `pid`, `modul`, `meldung`, optional `objekt` (Objekt-ID), `vorgang` (Vorgangs-ID), `ausnahme` (mit Stacktrace).
  Nie Alarmtexte, Secrets oder andere Nutzerinhalte.
- Stufe ohne Codeänderung: `%ProgramData%\HaelpMi\betriebslog.json` mit `{"Stufe": "DEBUG"}` anlegen und
  den Prozess neu starten. Ohne Datei gilt INFO (DEBUG aus); ein ungültiger Wert ergibt INFO und eine WARNUNG
  im Log.
- Nachrichten einer fremden Kundengruppe (andere HälpMi-Installation im selben Netz, falsch gebauter
  Installer) verwirft der Agent weiterhin ohne Antwort, meldet sie aber als WARNUNG (Modul `Kundengruppe`)
  mit Nachrichtenart, den ersten 8 Zeichen der fremden Kundengruppen-ID, der Absender-Geräte-ID (`objekt`,
  falls vorhanden) und der Anzahl seit der letzten Meldung. Gedrosselt auf eine Meldung je Nachrichtenart und
  fremder Gruppe pro Stunde; einstellbar in `betriebslog.json`, z. B.
  `{"Stufe": "INFO", "FremdeKundengruppeDrosselMinuten": 15}` (ganze Zahl ab 1, Agent neu starten; `Stufe`
  mit angeben, sonst warnt das Log über die fehlende Stufe). Nie im Audit-Log.
- Tageswechsel: Beim ersten Eintrag eines neuen Tages oder beim Start, wenn die Datei von einem früheren Tag
  ist, wird sie in `agent-JJJJ-MM-TT.log` umbenannt (Datum der Einträge).
- Notbremse (Teil B): ab 20 MB je Datei WARNUNG und weiter in `agent.1.log`, `agent.2.log` …; über 200 MB
  für alle Dateien eines Prozesses werden die ältesten gelöscht, jede mit einer WARNUNG.
- Aufbewahrung 90 Tage (keine personenbezogenen Daten), Archive ab 7 Tagen als `.log.gz` komprimiert. Das
  Aufräumen läuft im Hintergrund beim Start, beim Tageswechsel und bei einer neuen Teil-Datei, also nur, wenn
  der Prozess etwas schreibt.
- Unbehandelte Ausnahmen stehen zusätzlich zu `crash.log` als FEHLER im Betriebs-Log.
- Alarmempfang (Modul `Alarmempfang`, Vorgang = Alarm-Session-ID): WARNUNG, wenn eine Quittung nicht
  zustellbar ist oder keine Anzeige-Rückmeldung rechtzeitig kommt; FEHLER, wenn Verarbeitung oder Ton
  scheitern. Mit DEBUG die Laufzeiten ab dem Empfang: Anzeige angefordert, UI-Thread übernimmt, Popup
  geöffnet, Popup sichtbar, Quittung geschrieben, Ton beendet.
- Lizenz (Modul `Lizenz`): je Lizenz-Nachprüfung des Agents eine INFO-Zeile mit Anlass (`Start`, `Timer`,
  `Standby beendet`, `Uhrzeit geändert`, `Lizenz eingespielt`, `Lizenz von Peer übernommen`),
  Status, Restlaufzeit bzw. „seit … abgelaufen“ mit Ablaufzeitpunkt (UTC), Warnstufe vorher → jetzt, „Hinweis fällig: ja/nein“ (beim Start durch den Installer
  „nein (Start durch den Installer)“) und nächstem Prüfzeitpunkt. INFO „Lizenz-Hinweis angezeigt“, wenn der
  Hinweis erscheint; WARNUNG „Lizenz-Hinweis fällig …, aber nicht angezeigt: …“, wenn sich das Fenster nicht
  öffnen lässt oder danach nicht sichtbar ist. Fehlt zum erwarteten Prüfzeitpunkt die INFO-Zeile, hat der
  Timer nicht ausgelöst oder das Lesen ist gescheitert (dann FEHLER „Lizenz neu prüfen“).
  WARNUNG „Lizenzdatei … nicht lesbar“, wenn die Datei da ist, sich aber nicht lesen lässt (z. B. gesperrt):
  Dann gilt bis zu 10 Minuten der zuletzt bekannte Stand, geprüft wird jede Minute neu, und die INFO-Zeile
  nennt „Lizenzdatei nicht lesbar seit …“. Nie Lizenzschlüssel, Signatur, Kundengruppen-ID oder Nutzernamen.
- Vordergrund (Modul `Vordergrund`): Dauer jedes erzwungenen In-den-Vordergrund-Holens, als WARNUNG ab 1 s
  oder wenn das bisherige Vordergrundfenster nicht reagiert, sonst als DEBUG.

Alle Protokolle liegen nur lokal auf dem jeweiligen Gerät, nie auf einem Netzlaufwerk. Eine
Aufbewahrungsfrist, Rotation und eine Hash-Kette für das Audit-Log gibt es im aktuellen Stand nicht
(Abweichung von `AGENTS.md` Teil A, siehe `docs/STATUS.md`).

## Sicherung und Rückweg

- Programm-Updates: manuell per Installer über die bestehende Installation; die Konfiguration in
  `%ProgramData%\HaelpMi` bleibt erhalten. Rückweg: `%ProgramData%\HaelpMi`
  sichern, HälpMi über „Installierte Apps“ deinstallieren und die Frage nach dem Entfernen der Einstellungen mit
  „Nein“ beantworten, dann den Installer der Vorversion ausführen. Direkt über die neuere Version bricht er ab
  (still mit Exit-Code 1). Eine stille Deinstallation löscht die Einstellungen immer.
- Schlüssel: Sie liegen nur im Windows-Schlüsselspeicher des PCs und lassen sich nicht sichern. „Einstellungen entfernen: Ja“
  löscht sie mit; die nächste Installation legt neue an.
- Signierte Konfiguration (ab 1.0): `shared-config.signiert` in `%ProgramData%\HaelpMi` ist die geltende Konfiguration;
  `shared-config.json` ist nur eine Anzeigekopie. Ist die signierte Datei beschädigt oder gefälscht, arbeitet der PC ohne
  Konfiguration weiter (Warnung im Betriebs-Log, Modul „Konfiguration“), bis ein Admin-PC sie neu verteilt. Lösung: auf einem
  Admin-PC eine beliebige Änderung speichern. Kann ein PC nicht signieren, nennt die Meldung den Lösungsweg (Admin-Installer
  erneut ausführen, Reparatur). Rückweg auf 0.46.1: Deinstallation und Neuinstallation (die signierte Datei kennt 0.46.1 nicht,
  es braucht die Sicherung von `shared-config.json` aus der Zeit vor 1.0).
- Gerätezustand: `%ProgramData%\HaelpMi` sichern. Eine Neuinstallation übernimmt eine vorhandene
  Konfiguration.
- Install-Creator: Kundendaten und Lizenz-Schlüsselpaare liegen nur in Vaultwarden; gesichert wird
  deshalb Vaultwarden selbst, Datenbank **und** Ordner `attachments` (die Kundendaten sind ein Anhang). Ohne diese Sicherung sind die privaten Schlüssel bei einem Ausfall
  verloren. Auf dem Entwickler-Rechner ist nichts zu sichern. Der private Update-Signaturschlüssel
  liegt ebenfalls in Vaultwarden. Anleitung: `docs/handbuch/entwickler-kundendaten-vaultwarden.md`.

## Update-Installer und Deinstallation als SYSTEM

`HaelpMi-Update-<Version>.exe` aktualisiert still eine vorhandene Installation (Exit-Code ungleich 0 bei fehlender oder neuerer
Installation; Grund im Setup-Log `%TEMP%\Setup Log …`). Er ändert weder Rolle noch Kundengruppe noch Schlüssel. Wird HälpMi als
SYSTEM deinstalliert (Softwareverteilung), folgt der Deinstaller keiner vom Nutzer angelegten Umleitung (`RedirectionGuard`); bleibt
deshalb Datenmüll zurück, steht das im Diagnoseprotokoll `%ProgramData%\HaelpMi-uninstall-diagnostics.log`. Details: `docs/wissen/update-paket.md`.

## Bekannte Störungen

- Startverzögerung des Alarm-Selbsttests nach Admin-Installation:
  `docs/wissen/flaw-1-startup-race-diagnose.md`.
- Wartezeiten beim Laden/Starten: `docs/wissen/wartezeit-konzept.md`.
- Install-Creator zeigt alten Stand: über `tools/InstallCreator/Start.cmd` starten, nicht über die
  rohe `.exe` (siehe `docs/wissen/installcreator-rebuild-hook.md`).

## E2E-Umgebung

Testfälle und Auslöser: `docs/wissen/test-strategie.md`, Abschnitt H. Die Umgebung läuft auf dem
Test-Host pve-nzxt (bis 11/2026 PVE 2 bzw. pve-desktop; API `https://<pve-host>:8006`, Node
`pve-nzxt`). Sie besteht aus dem Orchestrator-LXC 9100 (Self-Hosted-Runner `pve-orchestrator`) und
den Test-VMs mit je einem eigenen Runner (Labels `haelpmi-e2e` und `vm-<gerät>`):

| Gerät | VM | Rolle | Runner-Label |
|---|---|---|---|
| A | 9101 | Admin | `vm-a` |
| B | 9102 | User | `vm-b` |
| C | 9103 | User | `vm-c` |

Die Zuordnung Gerät → VMID, Rolle und Raumnummer steht nur in `ci/e2e/geraete.json`;
`ci/e2e/geraete.sh` übersetzt die Auswahl eines Laufs (z. B. `a,b,c`) daraus für Workflow, Reset,
Relay und Stopp. Ein weiteres Gerät (D) heißt: Klon der Vorlage mit Snapshot `clean-base`, Runner
mit Label `vm-d` registrieren, Zeile in `geraete.json`, `VM_<vmid>_IP` in `e2e.conf` und die VM in
die Rechte des Tokens aufnehmen. VM 9110 (`haelpmi-manual`) ist für Handtests und gehört nicht zum
Workflow.

Orchestrator einrichten:

- LXC (Debian 12) mit `features: nesting=1` anlegen, sonst dauert der SSH-Login rund 25 s.
- Debian 12 bringt kein curl mit: vorher `apt-get install -y curl ca-certificates`.
- `ci/e2e/orchestrator-einrichten.sh` als root ausführen (idempotent; `--pruefen` prüft nur,
  `--api-test` testet das PVE-Token). Es installiert den Runner, kopiert `pve-lib.sh`,
  `pve-reset.sh`, `pve-stop.sh` und `wachhalten.sh` ins CI-Verzeichnis und legt den
  Montags-Timer an.
- Konfiguration unter `/etc/haelpmi-ci` (Werte nie ins Repo):

| Datei | Schlüssel |
|---|---|
| `pve.conf` | `PVE_API`, `PVE_NODE` (z. B. `https://<pve-host>:8006`, `pve-nzxt`) |
| `pve-token` | `PVEAPIToken=<id>=<wert>` (Token nur mit VM.Audit, VM.PowerMgmt, VM.Snapshot.Rollback) |
| `e2e.conf` | `VM_<vmid>_IP` (mindestens 9101 bis 9103), `SSH_USER`, optional `WACHHALTEN_VMIDS` (Default `9101 9102 9103`) |
| `mqtt.conf` | `MQTT_HOST`, `MQTT_PORT`, `MQTT_USER`, `MQTT_PASS`, optional `MQTT_TOPIC` (Default `haelpmi-e2e/lock`) |

Skripte unter `ci/e2e/` (alle außer `geraete.sh` mit `--trocken`):

| Skript | Zweck |
|---|---|
| `pve-reset.sh <vmid>...` | Rollback auf `clean-base`, Start, warten bis die Runner online sind (max. 10 min) |
| `pve-stop.sh <vmid>...` | Herunterfahren (ACPI, notfalls harter Stopp); im Workflow mit `if: always()` |
| `wachhalten.sh` | Montags 02:30 per systemd-Timer: VMs starten, Runner online abwarten, wieder stoppen |
| `rendezvous-relay.sh <gerät>=<vmid>...` | Spiegelt während eines Laufs die Markendateien zwischen allen beteiligten Geräten (ab zwei) |
| `geraete.sh pruefen\|vmids\|relay\|matrix <auswahl>` | Löst die Geräteauswahl über `geraete.json` auf (ohne `--trocken`, reine Umrechnung) |

Laufzeit (Lauf 2, alles grün): gesamt rund 21 min, davon T1 rund 1 min je VM. Der Engpass ist
der Download der Artefakte auf die VMs (rund 130 KB/s); er macht den Großteil der rund 17 min
der Test-Jobs aus.

14-Tage-Regel: GitHub löscht Runner-Registrierungen nach 14 Tagen ohne Verbindung. Der
Montags-Timer startet die VMs deshalb einmal pro Woche. Meldet `pve-reset.sh` „Runner neu
registrieren“, muss die Registrierung erneuert werden.

Bei Fehlern:

- Logs im Workflow-Lauf; die Artefakte `e2e-<gerät>` (`e2e-a`, `e2e-b`, `e2e-c`) enthalten trx, Screenshots, Diagnose
  (`netzwerk.txt`, JSON-Dateien) und die `*.log` aus `%ProgramData%\HaelpMi`.
- Bleibt eine VM nach einem abgebrochenen Lauf an: `pve-stop.sh <vmid>` auf dem Orchestrator
  oder die VM in PVE herunterfahren.

Pflege der Vorlage: Die Test-VMs sind Klone einer Vorlage (eingerichtet mit
`ci/e2e/vorlage-einrichten.ps1`). Eine neue Vorlage heißt: alle Klone neu anlegen, Runner neu
registrieren und den Snapshot `clean-base` neu setzen.

Auf der Vorlage und den Test-VMs ist das .NET-SDK 10.0.404 x64 neben dem .NET-8-SDK installiert.
Das 10er-SDK bringt die Windows Desktop Runtime 10 mit; die Test-Jobs brauchen es, weil sie
`dotnet test` mit der `net10.0-windows`-Test-DLL auf der VM ausführen. Das .NET-8-SDK ist nur
noch nötig, wenn `e2e.yml` von einem alten Branch gestartet wird (`--ref`); bei `produkt_ref`
kommen die Tests weiter vom aktuellen Stand, nur das Produkt wird self-contained aus dem alten
Stand gebaut. Das Skript `vorlage-einrichten.ps1`
installiert kein SDK; bei einer neuen Vorlage von Hand als Admin:
`winget install --id Microsoft.DotNet.SDK.10 --exact --silent --accept-package-agreements --accept-source-agreements`.
Prüfen: `dotnet --list-sdks` zeigt `10.0.404` (oder neuer), `dotnet --list-runtimes` zeigt
`Microsoft.WindowsDesktop.App 10.0.x`.
