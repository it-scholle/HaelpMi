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

## Konfiguration

- Gerätezustand und synchronisierte Konfiguration: `%ProgramData%\HaelpMi` (Dateien siehe
  `docs/architektur.md`, Abschnitt "Datenhaltung").
- Installer-fixe Werte (`CustomerGroupId`, Rolle, Test-Installer): `deployment.json` im
  Programmverzeichnis. Wird vom laufenden Programm nie neu geschrieben. Der Installer schreibt
  `settings.json` (nur bei der Erstinstallation), `installed-by.json` (nur beim ersten Mal) und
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
- Gerätezustand: `%ProgramData%\HaelpMi` sichern. Eine Neuinstallation übernimmt eine vorhandene
  Konfiguration.
- Install-Creator: Kundendaten und Lizenz-Schlüsselpaare liegen nur in Vaultwarden; gesichert wird
  deshalb Vaultwarden selbst, Datenbank **und** Ordner `attachments` (die Kundendaten sind ein Anhang). Ohne diese Sicherung sind die privaten Schlüssel bei einem Ausfall
  verloren. Auf dem Entwickler-Rechner ist nichts zu sichern. Der private Update-Signaturschlüssel
  liegt ebenfalls in Vaultwarden. Anleitung: `docs/handbuch/entwickler-kundendaten-vaultwarden.md`.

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
die Rechte des Tokens aufnehmen. VM 9110 (`haelpmi-manual`) und ihre Klone 9111/9112 sind für
Handtests (Abschnitt „Handtest-VMs“) und gehören nicht zum Workflow.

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

## Handtest-VMs

Auf jeder Handtest-VM (9110, 9111, 9112) dieselbe Zeile in eine PowerShell **als Administrator**
einfügen (Start → Rechtsklick → „Terminal (Administrator)“):

```powershell
irm https://raw.githubusercontent.com/it-scholle/HaelpMi/develop/ci/manual/hm.ps1 | iex
```

Von einem anderen Branch (z. B. einem Ticket-Branch vor dem Merge), `<branch>` an beiden Stellen
ersetzen:

```powershell
$env:HM_ZWEIG='<branch>'; irm https://raw.githubusercontent.com/it-scholle/HaelpMi/<branch>/ci/manual/hm.ps1 | iex
```

Die Zeile lädt `hm.ps1`, das die Skripte aus `ci/manual/` nach `C:\HaelpMi-Handtest` holt und
ein Menü startet. Den Branch bestimmt allein `HM_ZWEIG` (sonst `develop`), nicht die URL; die
zweite Zeile setzt deshalb beides. `HM_ZWEIG` gilt bis zum Schließen des Fensters, danach wieder
`develop`. Die Skripte werden bei jedem Aufruf neu geladen, alle oder keines; schlägt das fehl,
laufen die vorhandenen weiter. Den Ordner dürfen nur Administratoren und SYSTEM ändern (das Skript
setzt Besitzer und Rechte), weil die Skripte erhöht laufen. Ein eigener Ordner über `HM_ORDNER`
muss neu oder leer sein.

Rolle: Auf 9111/9112 fragt das Menü beim ersten Mal nach der VM; nach dem Einrichten heißen sie
`HM-MANUAL-2`/`-3` und werden daran erkannt. 9110 behält seinen Namen; dort einmal „1 Admin“
wählen, danach erkennt das Menü sie an ihrer SMBIOS-UUID. Ein Klon von 9110 hat eine andere UUID
und wird deshalb nie still als Admin übernommen. Menüpunkte:

| Nr. | Punkt | Rolle |
|---|---|---|
| 1 | Einrichten (`handtest-vm-einrichten.ps1`; fragt IP der Admin-VM und Schlüsselzeile ab und merkt sie sich) | beide |
| 2 | Status prüfen (`-Pruefen`, ändert nichts; nimmt die gemerkten Werte) | beide |
| 3 | Installer an 9111/9112 verteilen (`verteilen.ps1`) | Admin |
| 4 | Schlüsselzeile für die User-VMs anzeigen | Admin |
| 5 | IP dieser VM anzeigen | beide |
| 6 | Leitstand-Zugang eintragen (`leitstand-zugang.ps1`, siehe „Leitstand-Zugang“ unten) | beide |

Eingegebene Werte liegen in `C:\HaelpMi-Handtest\werte.json`. Abweichender Ordner: `$env:HM_ORDNER`
vor der Zeile setzen. GitHub hält die Dateien bis zu etwa 5 Minuten im Zwischenspeicher; ein
gerade gepushter Stand kommt also eventuell erst danach an.

Sicherheit: `irm … | iex` führt Code aus dem Netz aus. Deshalb lädt `hm.ps1` nur aus diesem Repo
(fest eingetragen) und nur aus `develop` bzw. dem Branch in `HM_ZWEIG`; nie eine Zeile mit anderer
Adresse verwenden. Wer auf `develop` pushen kann, kann damit Code auf den Handtest-VMs ausführen;
die VMs sind Wegwerf-Testsysteme ohne echte Daten.

Die Einzelschritte unten gelten weiter; das Menü ruft dieselben Skripte auf.

Für Handtests mit 1 Admin und 2 Usern auf pve-nzxt, getrennt von der E2E-Umgebung (9100–9103
bleiben unberührt):

| VM | Name | Rolle |
|---|---|---|
| 9110 | `haelpmi-manual` | Admin; hier werden die Installer gebaut |
| 9111 | `haelpmi-manual-2` | User (Vollklon von 9110) |
| 9112 | `haelpmi-manual-3` | User (Vollklon von 9110) |

Skripte unter `ci/manual/`:

| Skript | Wo | Zweck |
|---|---|---|
| `pve-handtest-einrichten.sh klonen\|ips\|snapshot\|zuruecksetzen` | PVE-Host, root | Klone anlegen (onboot 0, eindeutige MACs), IPs anzeigen, Snapshot `sauber`, Rücksetzen; `--trocken`, `--help` |
| `handtest-vm-einrichten.ps1` | jede VM, Administrator | Rechnername, RDP mit NLA nur aus dem Heimnetz, SSH-Schlüssel bzw. SSH nur aus Heimnetz und von 9110, mitgeklontes HälpMi entfernen; `-Pruefen` |
| `verteilen.ps1` | 9110, Konto mit dem SSH-Schlüssel (ohne Adminrechte; über das Menü erhöht mit demselben Konto; ohne Menü eine eigene Kopie außerhalb von `C:\HaelpMi-Handtest` nutzen, den Ordner können nur Administratoren lesen) | Installer per scp an 9111/9112 |
| `hm.ps1`, `handtest-menue.ps1` | jede VM, Administrator | Ein-Zeilen-Start und Menü (siehe oben) |
| `leitstand-zugang.ps1`, `leitstand-handtest.pub` | jede VM, Administrator (über das Menü) | Öffentlichen Leitstand-Schlüssel eintragen, SSH vom Leitstand freigeben |
| `handtest-fern.sh` | Leitstand (Linux) | Prüfen, Verteilen, stilles Installieren und Deinstallieren, Logs (siehe unten) |

Die PowerShell-Skripte laufen mit Windows PowerShell 5.1 und PowerShell 7. Aufruf jeweils mit
`powershell -ExecutionPolicy Bypass -File <skript> …` (bzw. `pwsh`). Auf die VMs kommen sie am
einfachsten über das Repo auf 9110: vor dem Klonen dort aktualisieren, dann haben die Klone sie
auch. Sonst direkt von GitHub laden, z. B.
`Invoke-WebRequest https://raw.githubusercontent.com/it-scholle/HaelpMi/develop/ci/manual/handtest-vm-einrichten.ps1 -OutFile handtest-vm-einrichten.ps1`.

Einmalige Einrichtung:

1. PVE-Host: `pve-handtest-einrichten.sh ips` und die IP von 9110 notieren (sie bleibt gleich).
   Dann `pve-handtest-einrichten.sh --trocken klonen` ansehen und `pve-handtest-einrichten.sh klonen`
   ausführen. Das fährt 9110 herunter, legt die Vollklone an (Tag `haelpmi-handtest`) und setzt
   bei allen drei onboot 0. Belegt etwas anderes 9111 oder 9112, bricht das Skript ohne Änderung ab.
2. Nur 9111 und 9112 starten (`qm start 9111`, `qm start 9112`), 9110 bleibt aus: Ist auf 9110
   HälpMi installiert, haben die Klone bis zum nächsten Schritt dieselbe Geräte-ID und würden sich
   als 9110 ausgeben. In der PVE-Konsole als Administrator, je VM mit eigenem Namen:
   `handtest-vm-einrichten.ps1 -Rolle User -Rechnername HM-MANUAL-2 -QuellIp <IP von 9110> -HaelpMiEntfernen`,
   danach `Restart-Computer`. Dieser erste Lauf meldet „SSH-Schlüssel der Admin-VM“ als „VON HAND“
   und endet mit Exit 1; das ist erwartet, der Schlüssel kommt in Schritt 4. SSH ist schon nach
   diesem Lauf nur noch aus dem Heimnetz und von 9110 erreichbar, sofern es keine weitere
   SSH-Freigabe als „VON HAND“ meldet (Einzelheiten in Schritt 4). `-HaelpMiEntfernen` deinstalliert ein mitgeklontes HälpMi still und
   löscht `%ProgramData%\HaelpMi` (Geräte-ID, Rolle Admin, Geräteliste von 9110). Eine später auf dem
   Klon installierte User-Version erkennt das Skript als eigene und lässt sie stehen, sofern sie
   erst nach dem Neustart (mit dem neuen Rechnernamen) installiert wurde.
3. 9110 starten, als Administrator:
   `handtest-vm-einrichten.ps1 -Rolle Admin -Rechnername $env:COMPUTERNAME`. Es legt bei Bedarf
   `%USERPROFILE%\.ssh\id_ed25519` an und gibt den fertigen Aufruf mit `-QuellSchluessel '…'` aus.
4. Diesen Aufruf auf 9111 und 9112 ausführen (per RDP, Zwischenablage geht; Rechnername jeweils
   anpassen). Die SSH-Regel `OpenSSH-Server-In-TCP` erlaubt danach genau das Heimnetz (`-Heimnetz`,
   Standard `10.10.0.0/16`, damit SSH und RDP vom Mac weiter gehen) und die IP von 9110; „Any“
   (so legt Windows die Regel beim Installieren des OpenSSH-Servers an) und andere Einträge werden
   ersetzt. Findet das Skript weitere aktive Freigaben für `sshd.exe` (Programm oder Dienst) oder
   für TCP-Port 22 (auch als Bereich) ohne Bindung an Programm, Dienst oder App-Paket, die mehr erlauben, nennt es sie und meldet „VON HAND“;
   es ändert sie nicht. Wenn sie nur SSH freigeben: `Disable-NetFirewallRule -Name <Name>`.
   War sshd schon auf 9110 eingerichtet, tragen die Klone dieselben SSH-Hostschlüssel; für
   eigene: `Stop-Service sshd; Remove-Item C:\ProgramData\ssh\ssh_host_*; Start-Service sshd`
   (der Dienst erzeugt neue) und auf 9110 den alten Eintrag mit `ssh-keygen -R <IP>` entfernen.
5. Prüfen von 9110 aus: `ssh <konto>@<IP von 9111> hostname`. Das Skript muss auf 9111 und 9112
   vor dem Snapshot gelaufen sein, sonst steht im Snapshot `sauber` noch die offene SSH-Regel
   (auf 9110 mit Rolle Admin fasst es SSH nicht an). Erst wenn alle drei mit `-Pruefen` nichts
   mehr melden: `pve-handtest-einrichten.sh snapshot`. Das fährt alle drei herunter, legt
   je den Snapshot `sauber` an und lässt sie aus.

IPs der Klone: Sie bekommen neue MACs und damit per DHCP neue IPs. `pve-handtest-einrichten.sh ips`
fragt sie über den QEMU-Gast-Agent ab (VM muss laufen); dieselben Werte zeigt die PVE-Oberfläche
unter VM → Übersicht → IPs. Antwortet der Gast-Agent nicht, stehen sie in der DHCP-Liste des
Routers bzw. in der VM unter `ipconfig`.

Installer verteilen (auf 9110, Konto mit dem SSH-Schlüssel; das Zielkonto muss auf den Klonen
Administrator sein):

```powershell
.\ci\manual\verteilen.ps1 -ZielIps <IP 9111>,<IP 9112> -InstallerOrdner $env:USERPROFILE\Downloads
# oder von Hand je Datei:
scp -i $env:USERPROFILE\.ssh\id_ed25519 .\HaelpMi-User-Setup.exe <konto>@<IP 9111>:Downloads/
```

Den User-Installer exportiert das Admin-Dashboard auf 9110 als `HaelpMi-User-Setup.exe` nach
`Downloads`. Er landet auf den Klonen im Ordner `Downloads` des Zielkontos. `verteilen.ps1`
schickt standardmäßig `HaelpMi-*Setup*.exe` und lässt Admin-Installer (`HaelpMi-Setup-Admin-*.exe`)
immer aus.

RDP vom Mac: „Windows App“ (App Store) → „+“ → „PC hinzufügen“ → PC-Name = IP der VM,
Benutzerkonto = Windows-Konto der VM. RDP ist nur aus dem Heimnetz offen (Standard
`10.10.0.0/16`, sonst `-Heimnetz` beim Einrichten) und verlangt NLA, also ein Konto mit Kennwort.

Zurücksetzen: `pve-handtest-einrichten.sh zuruecksetzen` fragt nach (Bestätigung mit `ja`, ohne
Rückfrage `--ja`), fährt alle drei herunter und setzt sie auf `sauber` zurück; danach von Hand
starten. Auf 9110 geht dabei alles seit dem Snapshot verloren, auch ungepushte Arbeit und gebaute
Installer; mit `--nur-klone` bleibt 9110 unberührt. Die IPs bleiben gleich (gleiche MAC). HälpMi und die
Installer müssen danach neu installiert bzw. verteilt werden.

### Leitstand-Zugang

Eine Entwickler-Session auf dem Leitstand-Rechner verteilt und installiert HälpMi per SSH auf den
Handtest-VMs. Sie hat dafür ein eigenes Schlüsselpaar nur für diese VMs; der geheime Teil liegt
allein auf dem Leitstand, der öffentliche als `ci/manual/leitstand-handtest.pub` im Repo
(Kommentar `leitstand-handtest`). Proxmox (Starten, Snapshots), die E2E-VMs 9100–9103 und
Firewall-Änderungen gehören nicht dazu.

Einrichten (einmal, von Hand an den VMs):

1. Auf 9110 das Handtest-Menü starten (Ein-Zeilen-Zeile oben) und „6 Leitstand-Zugang eintragen“
   wählen. Es fragt die IP des Leitstands (Vorschlag `10.10.31.6`) und die IPs von 9111/9112 und
   zeigt vor dem Ändern, was es tut. Auf 9110 und danach per SSH (Verteil-Schlüssel von 9110, siehe
   „Einrichten“) auf 9111/9112:
   - OpenSSH-Server installieren, falls er fehlt, Dienst automatisch und gestartet. Installiert
     dieser Lauf ihn erst, schaltet er die dabei von Windows für alle Adressen angelegte Regel
     `OpenSSH-Server-In-TCP` ab.
   - Den Schlüssel an `C:\ProgramData\ssh\administrators_authorized_keys` anhängen (Rechte nur
     Administratoren und SYSTEM).
   - Eigene Firewall-Regel `HaelpMi-Leitstand-SSH-In`: TCP 22 nur von der Leitstand-IP. Andere
     Regeln und vorhandene Schlüssel bleiben unverändert; eine neue IP wird nur angehängt.
     `handtest-vm-einrichten.ps1` meldet diese Regel nicht als weitere SSH-Freigabe.
   Ist `OpenSSH-Server-In-TCP` schon vorher für alle Adressen offen, bleibt sie so; das Skript
   weist darauf hin. Auf 9111/9112 erlaubt `OpenSSH-Server-In-TCP` den Leitstand ohnehin schon über
   das Heimnetz (Standard `10.10.0.0/16`); die eigene Regel schadet dort nicht.
2. Klappt der SSH-Weg zu einer User-VM nicht, dort im Menü denselben Punkt lokal wählen. Fehlt auf
   9110 der Verteil-Schlüssel, wird 9110 trotzdem eingetragen; 9111/9112 werden mit Hinweis
   übersprungen (Ende mit Code 1).
3. Das Menü zeigt am Ende SSH-Konto und IPs; diese an den Leitstand schicken.

Zurücknehmen: auf der VM `Disable-NetFirewallRule -Name HaelpMi-Leitstand-SSH-In` und die Zeile
`… leitstand-handtest` aus `administrators_authorized_keys` löschen; Zurücksetzen auf `sauber`
entfernt beides ebenfalls, wenn der Snapshot älter ist.

Auf dem Leitstand (`ci/manual/handtest-fern.sh`, Werte in `~/.config/haelpmi-handtest/fern.conf`,
`--trocken` zeigt nur, was passieren würde):

```bash
handtest-fern.sh merken --admin <IP 9110> --user <IP 9111>,<IP 9112> --nutzer <Windows-Konto>
handtest-fern.sh pruefen              # SSH, Rechnername, HälpMi-Version, Rolle, Agent
handtest-fern.sh verteilen            # User-Installer von 9110 holen und auf 9111/9112 kopieren
handtest-fern.sh installieren         # dort still installieren bzw. aktualisieren
handtest-fern.sh logs <IP> [zeilen]   # Logdateien und Ende von agent.log, config.log, crash.log, Installer-Log
handtest-fern.sh deinstallieren <IP>  # still deinstallieren, löscht %ProgramData%\HaelpMi (9110 nur mit --auch-admin)
handtest-fern.sh installieren-admin HaelpMi-Setup-Admin-<version>.exe   # Update auf 9110
```

Zusammenhang der Installer: Der Install-Creator baut zuerst den User-Installer und bettet ihn mit
derselben Kundengruppe in den Admin-Installer ein. Nach der Installation liegt er auf 9110 als
`HaelpMi-User-Setup.exe` im Installationsordner; „User-Installer exportieren“ im Dashboard kopiert
nur diese Datei nach `Downloads`. `verteilen` holt sie direkt von dort, ein Klick im Dashboard ist
nicht nötig. Die Installer aus dem E2E-Workflow taugen nicht: Jeder Lauf hat eine eigene
Test-Kundengruppe, die nicht zu 9110 passt.

Stille Erstinstallation: Ohne `%ProgramData%\HaelpMi\settings.json` bricht der Installer still ab
(Raumangaben fehlen). `installieren` schreibt sie deshalb vorher wie der E2E-Test (neue Geräte-ID,
Rechnername, Raum aus `--raum`, Raumnummer aus `--raumnummer` oder dem Rechnernamen, Rolle User).
Bei einem Update bleibt die vorhandene unverändert.

Ablauf je neuer Entwicklungsversion:

| Schritt | Wer | Wie |
|---|---|---|
| Admin-Installer bauen | Repo-Owner | Install-Creator unter Windows (Oberfläche); ohne Installer-Passwort, sonst scheitert die stille Installation |
| Erstinstallation auf 9110 | Repo-Owner | an der VM (Raumangaben im Assistenten) |
| Update auf 9110 | Repo-Owner oder Leitstand | an der VM, oder Datei auf den Leitstand legen und `installieren-admin` |
| User-Installer verteilen und installieren | Leitstand | `verteilen`, `installieren` |
| Gruppen, Alarm-Profile, Geräte zuordnen | Repo-Owner | nur im Admin-Dashboard |
| Alarm auslösen, Popup und Ton prüfen | Repo-Owner | nur an der VM (Hotkey, Oberfläche) |

`installieren` und `deinstallieren` führen den Installer bzw. Deinstaller aus; dieser legt wie
bei jeder Installation die HälpMi-eigenen Programmregeln der Firewall an bzw. entfernt sie. `logs`
liest nur `%ProgramData%\HaelpMi`, nicht `Z:\HaelpMi-Logs`.

Grenzen: Der Installer startet Agent und Konfiguration in der SSH-Sitzung, die keinen sichtbaren
Desktop hat. `installieren` beendet sie dort und stößt den Autostart-Task `HaelpMi Agent` an. Ob
der Task so in einer angemeldeten Sitzung startet, ist auf den VMs noch nicht geprüft; das
Skript meldet, in welcher Sitzung der Agent läuft. Läuft er in keiner, startet er bei der nächsten
Windows-Anmeldung. Ebenfalls ungeprüft: dass die stille Installation in der SSH-Sitzung
durchläuft (siehe `docs/STATUS.md`, „Offene Annahmen“).
