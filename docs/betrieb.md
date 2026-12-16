# Betrieb

## Installation und Start

- Bauen, signieren, Installer erzeugen: `docs/handbuch/entwickler-bauen-und-installieren.md`.
- An den Kunden geht nur der **Admin-Installer** (aus dem Install-Creator, Start über
  `tools/InstallCreator/Start.cmd`). User-Installer exportiert der Admin anschließend selbst aus
  dem Admin-Dashboard.
- Nach der Installation startet `HaelpMi.Agent` bei jeder Anmeldung über eine geplante Aufgabe
  (`schtasks`, `/SC ONLOGON /RL LIMITED`).
- Beide Installer richten außerdem den **Update-Dienst** `HaelpMiUpdateService` ein (SYSTEM, Autostart, Neustart nach 1 min bei Absturz) und den
  Ordner `C:\Program Files\HaelpMi-Update` (nur SYSTEM und Administratoren). Der Dienst spricht nie ins Netz und braucht keine Firewall-Regel.
  Neue Versionen kommen ab 1.0 über das Dashboard (Reiter „Updates“, `docs/handbuch/admin-updates.md`); der erste Sprung auf 1.0 geschieht einmalig von Hand
  (`docs/handbuch/admin-migration-1-0.md`).
- Beide Installer legen eingehende Firewall-Programmregeln an: „HälpMi Agent“ für
  `HaelpMi.Agent.exe`, der Admin-Installer zusätzlich „HälpMi Konfiguration“ für
  `HaelpMi.Config.exe` (das Dashboard öffnet eigene Sockets). Die Deinstallation entfernt sie.
  Die Regeln entstehen vor dem ersten Start eines HälpMi-Programms, auch bei Reparatur und
  Update. Hat jemand eine frühere Windows-Abfrage „Zugriff zulassen?“ abgebrochen, legt Windows
  Inbound-Block-Regeln „HaelpMi.Agent“ bzw. „HaelpMi.Config“ an, die die Allow-Regel schlagen.
  Installation und Reparatur löschen dazu mit `netsh advfirewall firewall delete rule name=all dir=in program=…`
  alle lokalen Inbound-Regeln für genau `HaelpMi.Agent.exe` und `HaelpMi.Config.exe` im Programmordner und legen
  danach die Allow-Regeln neu an (netsh kann nicht nach „Block“ filtern; die neue Allow-Regel gilt für alle Profile und
  macht engere Regeln für dasselbe Programm überflüssig). Das Setup-Log nennt je Programm den Rückgabecode
  (0 = Regeln gelöscht, 1 = keine vorhanden) und die Dauer. Per GPO verteilte Regeln, Regeln für andere Programme und
  ausgehende Regeln bleiben unberührt (Prüfung: `Get-NetFirewallRule -Action Block -ErrorAction SilentlyContinue`).
  Der Installer startet dafür keine PowerShell mehr; die Dauer hängt nicht mehr von WMI ab (vorher gelegentlich Minuten bis
  zum Hänger bei „Installation wird beendet“). Jeder Hilfsaufruf des Installers (netsh, sc, schtasks, icacls, taskkill, tasklist) und jeder Aufruf des eigenen Agents (Ausweise einrichten, Schlüssel entfernen, Deinstallation melden)
  hat eine Frist (30 bis 120 s); die Firewall-Regeln löscht die Deinstallation ebenfalls mit Frist (kein `[UninstallRun]`-Eintrag mehr). Nur ein `%` im Temp-Pfad lässt den Aufruf ohne Frist laufen (Setup-Log-WARNUNG); `!` und `^` sind abgedeckt; danach steht eine WARNUNG im Setup-Log und die Installation läuft weiter. Ein Aufruf, der die Frist
  überschreitet, wird nicht beendet (ein in RPC/Firewall-Dienst hängender Prozess lässt sich nicht beenden), sondern abandoniert.
  Antwortet die Windows-Firewall nicht (erster netsh-Aufruf läuft in die Frist), überspringt der Installer alle weiteren
  Firewall-Aufrufe, endet mit Code 0 und schreibt „WARNUNG: Windows-Firewall antwortet nicht; Regeln wurden nicht angelegt/aufgeräumt …“
  ins Setup-Log (bei sichtbarer Installation zusätzlich auf die Abschlussseite). Abhilfe: Dienst „Windows-Firewall“ (MpsSvc) und
  „Basisfiltermodul“ (BFE) prüfen, dann den Installer erneut ausführen (Reparatur); er legt die Regeln an. Das Überspringen ist bewusst
  fail-open: Fehlt die Allow-Regel, fragt Windows beim ersten Start selbst oder Alarme kommen nicht an. Die Prüfung des vorhandenen Programmordners, Ausweise
  und Schlüssel bleiben fail-closed; ein icacls, das die Frist überschreitet oder einen Fehlercode liefert, steht als FEHLER im Setup-Log (die Installation läuft bisher weiter, offen: Abbruch) und wird nicht beendet (es kann dann
  parallel zum nächsten icacls laufen). Bei Update/Reparatur kann auch eine vorher vorhandene Allow-Regel fehlen, wenn netsh erst beim
  Löschen/Anlegen hängt; der Reparaturlauf stellt sie wieder her. Hinweis: Weder Agent noch Dashboard melden bisher „Firewall-Regel fehlt“.
  Wer die Firewall per GPO verwaltet und lokale Regeln nicht zulässt, gibt die beiden Programme
  oder die Ports aus `docs/architektur.md` dort frei.

## Installation

- Installationsordner ist immer `C:\Program Files\HaelpMi`. Eine andere Angabe mit `/DIR` lehnt der Installer ab. Liegt
  HälpMi schon an einem anderen Ort, bricht er ab: dort deinstallieren, die Frage nach den Einstellungen mit „Nein“
  beantworten, dann neu installieren. Geräte-ID, Lizenz und Konfiguration bleiben dabei erhalten.
- Admin-Installer: Die Seite „Zugang zum Dashboard“ schlägt die angemeldete Person vor, auch wenn ein fremder Administrator
  die Windows-Abfrage bestätigt. Nur das bestätigte Konto kann das Dashboard öffnen und den Admin-Schlüssel nutzen. Zum
  Wechseln den Admin-Installer erneut ausführen und das Konto ändern.
- Stiller Admin-Lauf: `/VERYSILENT /SUPPRESSMSGBOXES /PASSWORTDATEI=<Pfad> /KONTO=Domäne\Name`. Die Datei enthält das Passwort in der
  ersten Zeile und ist nur für das ausführende Konto lesbar; nach dem Lauf löschen. Ohne `/KONTO` bleibt das bisherige
  Konto; gibt es keines, gilt die Person der laufenden Sitzung. Beim ersten Update
  von vor 1.0 ist nur der Name ohne Domäne bekannt: dann `/KONTO` immer angeben, sonst zählt bei gleichem Namen das lokale Konto.
  Inno Setup schreibt die Kommandozeile ins Setup-Log (`/LOG=…`, sonst `%TEMP%\Setup Log ….txt`): mit `/PASSWORTDATEI` steht nur der
  Pfad dort, mit dem eingebauten `/PASSWORD=` das Passwort im Klartext (der Installer vermerkt das als WARNUNG im Log). Alte Logs
  aus Läufen mit `/PASSWORD=` prüfen und löschen: `Select-String -Path "$env:TEMP\Setup Log*.txt" -Pattern '/PASSWORD='`.
- Exit-Code 7: Abbruch vor dem Kopieren, z. B. weil der Programmordner nicht ausreichend geschützt ist (im Setup-Log „Rückgabecode 3“) oder
  sich nicht prüfen lässt (anderer Code ungleich 0).
  Deinstallieren und dabei die Einstellungen behalten, den Ordner löschen, neu installieren.
- Exit-Code 20: HälpMi ist installiert, aber Schlüssel oder Ausweise fehlen. Der Grund mit Lösungsweg steht im Setup-Log
  („Ausweise nicht eingerichtet: …“). Meist hilft ein erneuter Lauf desselben Installers.
- Meldung „Reparatur nötig“ am HälpMi-Symbol: Beim Start passte der Schlüssel oder Ausweis nicht. Denselben Installer erneut
  ausführen, Geräte-ID und Einstellungen bleiben. Der Grund steht im Betriebs-Log.
- Ist ein Installer gesperrt (Meldung „neuen Installer anfordern“), hilft nur ein neu gebauter.
- Der Installer wartet den Start des Update-Dienstes nicht ab. Scheitert der Start (Windows-Fehler 1053 auf den Test-VMs), steht nur eine Warnung im Setup-Log,
  die Installation gilt als erfolgreich und Alarme laufen. Updates kommen dann erst, wenn der Dienst läuft (Neustart des PCs oder `sc start HaelpMiUpdateService`).
  Ursache offen, Folgeticket #352 (`docs/wissen/update-dienst.md`, „Offen“).

## Windows-Warnung bei der Installation (SmartScreen)

HälpMi 1.0 hat noch keine Windows-Codesignatur („Authenticode“); ein Zertifikat kommt später. Windows kennt den Herausgeber der Installer daher nicht. Das ist erwartet.
Programm-Updates sind davon unabhängig durch den Schlüssel des Anbieters und die Freigabe eines Admins geschützt.

- Bei der Installation kann die Meldung „Der Computer wurde durch Windows geschützt“ erscheinen, die Windows-Abfrage nennt den Herausgeber „Unbekannt“. Weg: **„Weitere Informationen“** → **„Trotzdem ausführen“**, dann die Abfrage mit „Ja“ bestätigen. Das gilt für jeden PC, auch bei der Umstellung von Hand.
- Nur Installer vom Installationspartner auf dem vereinbarten Weg verwenden, das Passwort getrennt davon. Eine Prüfsumme zum Vergleich gibt es in 1.0 nicht; bei Zweifel zur Herkunft beim Installationspartner nachfragen.
- Ausführlich für Admins: `docs/handbuch/admin-installer-passwort.md`. Ein Verteilprogramm mit Signaturpflicht lehnt die Installer ab, solange sie unsigniert sind.
- Virenscanner: Für `C:\Program Files\HaelpMi` und `C:\Program Files\HaelpMi-Update` empfehlen wir eine Ausnahme.
- Ein signierter Installer ist für eine spätere Version geplant.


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

## Update-Dienst (ab 1.0)

- Dienst `HaelpMiUpdateService` (LocalSystem, Autostart). Prüfen: `sc query HaelpMiUpdateService`. Der Dienst nimmt nur Daten über die lokale Pipe `HaelpMi.UpdateService.Ipc`
  an, nie Pfade oder Versionsnummern, und lehnt Zugriffe über das Netz ab. Ist der Pipe-Name belegt, wartet er und versucht es weiter.
- Er verweigert Updates, wenn die Rechte des Ordners `Programme\HaelpMi` oder `Programme\HaelpMi-Update` nicht stimmen (nur SYSTEM und Administratoren dürfen schreiben) oder
  RedirectionGuard nicht eingeschaltet werden konnte; der Grund steht im Dienst-Log. Reparatur: Installer erneut ausführen.
- **Ablageorte** unter `C:\Program Files\HaelpMi-Update`: `anchor.json` (Kopie der Kundenwurzel), `trustlist.bin`, `state.json` (höchster Freigabestand, gescheiterte Versionen),
  `journal.json` und `result.json` (laufendes und letztes Update), `backup\` (Sicherung des Programmordners, zugleich der Helfer), `backup-registry.json`, `package\`, `expected-agents.json`,
  `ready-agents.json`, `service.log`, `audit.log`, `installer.log`. Nichts davon von Hand ändern oder löschen; `state.json` verhindert, dass ein altes Update nach einem Rückweg wieder gilt.
- **Wenn ein Update hängt oder scheiterte:** `result.json` und `service.log` lesen. Steht dort „RueckwegGescheitert“, bleibt das Journal liegen und der PC ist ein Fall für die Reparatur-Installation
  (Admin-Installer erneut ausführen). Nach einem Neustart mitten im Update setzt die Aufgabe `HaelpMiUpdateResume` den Ablauf fort oder macht ihn rückgängig.
- Die Installation braucht freien Platz von etwa der dreifachen Größe des Programmordners plus Paket; Sicherung und Paket bleiben bis zum nächsten Update liegen.
- Das Audit-Protokoll des Dienstes (`audit.log`) hat eine Hash-Kette, aber noch keine Aufbewahrungsfrist und keinen Schutz gegen Löschen durch einen lokalen Administrator (offen, `docs/STATUS.md`).

## Logs

| Log | Ablageort | Inhalt |
|---|---|---|
| Betriebs-Log `agent.log`, `config.log` | wie `crash.log` | Betriebsereignisse je Prozess, siehe unten |
| `crash.log` (Agent, Config, UI) | `%ProgramData%\HaelpMi\` | unbehandelte Ausnahmen (Typ, Meldung, Stacktrace), nie Alarmtext |
| `audit.log` | wie `crash.log` | Ereignis-Metadaten (wer hat was wann ausgelöst/empfangen), nie Alarmtext |
| Dienst-Logs `service.log`, `audit.log`, `installer.log` | `C:\Program Files\HaelpMi-Update\` | Update-Dienst und Helfer: Ablauf, Ablehnungen mit Grund (auch abgelehnte Signatur), Installer-Protokoll; `audit.log` mit Hash-Kette. Keine Paketinhalte, kein Schlüsselmaterial |
| Startspur `agent-start.log` | `%ProgramData%\HaelpMi\` | Agent: eine Zeile je Start (Zeitpunkt, Prozess, Sitzung, ob Update-Einmalwert), bei zweiter Instanz die laufenden Agents, beim Ende der Exit-Code; entsteht vor dem Betriebs-Log, wächst höchstens bis 1 MB, keine Argumente, keine Werte; geschrieben wird nur in eine Datei mit genau einem Verzeichniseintrag (kein Hardlink), ohne Symlink-Umleitung und im Besitz des Benutzers, der Administratoren oder von SYSTEM |
| Helfer-Spur `agent-start-helper.log` | `C:\Program Files\HaelpMi-Update\` | Update-Helfer: gestarteter Agent, Überleben in den ersten 3 s, Neustart, laufende Agents |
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
- Belegte Alarmports (Module `Alarmempfang` für 51501, `Konfigurationsabgleich` für 51503, `Alarmrückmeldung` für 51505, `Bearbeitungssperre` für 51504):
  Ein Bind-Fehler steht mit Port und Fehlercode im Log. INFO „Primary-Instanz ist erreichbar“ ist der Normalfall (Fast User Switching,
  Agent und Dashboard teilen sich Ports). WARNUNG „niemand antwortet“ heißt: Ein fremdes Programm oder ein Restprozess hält den Port, das
  Gerät empfängt keine Alarme. Lösung: mit `netstat -ano | findstr :<Port>` den Prozess suchen, beenden, PC neu starten. 51501 und 51505
  versuchen das Binden mit wachsendem Abstand (1 s bis 60 s) erneut und melden INFO „gebunden“, sobald es klappt; im gesunden Zustand
  gibt es keine Wiederholung. Offen: Anzeige des Zustands im Gerätestatus des Dashboards (eigenes Ticket).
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

- Programm-Updates: ab 1.0 über das Dashboard (siehe oben); der Sprung auf 1.0 und jeder manuelle Weg per Installer über die bestehende Installation; die Konfiguration in
  `%ProgramData%\HaelpMi` bleibt erhalten. Manueller Rückweg auf eine Vorversion: `%ProgramData%\HaelpMi`
  sichern, HälpMi über „Installierte Apps“ deinstallieren und die Frage nach dem Entfernen der Einstellungen mit
  „Nein“ beantworten, dann den Installer der Vorversion ausführen. Direkt über die neuere Version bricht er ab
  (still mit Exit-Code 1). Eine stille Deinstallation löscht die Einstellungen immer.
- Schlüssel: Geräte- und Admin-Schlüssel liegen nur im Windows-Schlüsselspeicher des PCs und lassen sich nicht sichern. „Einstellungen entfernen: Ja“
  löscht sie mit; die nächste Installation legt neue an.
- Signierte Konfiguration (ab 1.0): `shared-config.signiert` in `%ProgramData%\HaelpMi` ist die geltende Konfiguration;
  `shared-config.json` ist nur eine Anzeigekopie. Ist die signierte Datei beschädigt oder gefälscht, arbeitet der PC ohne
  Konfiguration weiter (Warnung im Betriebs-Log, Modul „Konfiguration“), bis ein Admin-PC sie neu verteilt. Lösung: auf einem
  Admin-PC eine beliebige Änderung speichern. Kann ein PC nicht signieren, nennt die Meldung den Lösungsweg (Admin-Installer
  erneut ausführen, Reparatur). Rückweg auf 0.46.1: Deinstallation und Neuinstallation (die signierte Datei kennt 0.46.1 nicht,
  es braucht die Sicherung von `shared-config.json` aus der Zeit vor 1.0).
- Gerätezustand: `%ProgramData%\HaelpMi` sichern. Eine Neuinstallation übernimmt eine vorhandene
  Konfiguration.
- Ein Update-Rückweg ist kein Sichern von Hand: Der Update-Dienst sichert den Programmordner selbst (`HaelpMi-Update\backup`) und spielt ihn bei einem Fehler zurück. Die Einstellungen in `%ProgramData%\HaelpMi` fasst er nie an.
- Install-Creator: Kundendaten und Lizenz-Schlüsselpaare liegen nur in Vaultwarden; gesichert wird
  deshalb Vaultwarden selbst, Datenbank **und** Ordner `attachments` (die Kundendaten sind ein Anhang). Ohne diese Sicherung sind die privaten Schlüssel bei einem Ausfall
  verloren. Auf dem Entwickler-Rechner ist nichts zu sichern. Der private Update-Signaturschlüssel
  liegt ebenfalls in Vaultwarden. Anleitung: `docs/handbuch/entwickler-kundendaten-vaultwarden.md`.

## Sicherung des Tresors und Schlüssel des Anbieters

Alles, was sich nicht neu erzeugen lässt, liegt in Vaultwarden oder offline. Verloren ohne Sicherung sind die privaten Schlüssel; deshalb:

| Was | Wo | Sicherung / Folge bei Verlust |
|---|---|---|
| Kundendaten je Kunde: Kundenwurzel (geheimer Teil), Beitrittsschlüssel, Lizenzschlüsselpaar, Historie | Vaultwarden, Anhang des Eintrags „HälpMi InstallCreator – Kundendaten“ | Datenbank **und** Ordner `attachments` sichern. Ohne Kundenwurzel laufen Betrieb und Updates weiter, aber es lassen sich keine neuen Beitrittsschlüssel und Sperren mehr erzeugen |
| Update-Schlüssel (Ed25519) | Vaultwarden, Notiz „HälpMi InstallCreator – Update-Schlüssel“ | gleiche Sicherung; fällt er aus, signiert der Reserveschlüssel ein Update, das neue Schlüssel mitbringt (Brückenversion) |
| **Reserveschlüssel** (Ed25519) | **nur offline**, getrennt von Vaultwarden (zwei verschlüsselte Datenträger an getrennten Orten) | Nur für den Notfall (Update-Schlüssel verloren oder gestohlen), Signieren mit `HaelpMi.UpdateSigner`. Die Wiederherstellung wird vor dem ersten Release und danach jährlich geübt und in `docs/wissen/anbieter-schluessel.md` vermerkt |
| Passwort des Admin-Installers | nirgends | geht es verloren, wird ein neuer Admin-Installer gebaut |

Eingebaut sind seit 13.12.2026 die echten öffentlichen Schlüssel (Kennungen `68A7F2EA15A72152` Update, `BFE6D23D18925F1A` Reserve; Werte und Prüfung: `docs/wissen/anbieter-schluessel.md`); ein Release-Build mit Platzhaltern bricht ab (Release-Gate). Offen: Bestätigung der Offline-Sicherung des Reserveschlüssels und Übung seiner Wiederherstellung. Einrichtung (Skripte `scripts/anbieter-schluessel-erzeugen.sh|.ps1` (nur außerhalb der Agenten-Umgebung, Abschnitt „Wo ausführen“) und `scripts/anbieter-schluessel-eintragen.sh`; Reihenfolge erzeugen, sichern, löschen, eintragen) und Übung: `docs/wissen/anbieter-schluessel.md`.
Beide Anbieter-Schlüssel verloren: einmaliges Installieren von Hand auf allen PCs. Kundenwurzel gestohlen: neue Wurzel über neue Installer auf allen PCs.

## Update-Installer und Deinstallation als SYSTEM

`HaelpMi-Update-<Version>.exe` (mit `HaelpMi-Update-<Version>.manifest` vom Anbieter signiert) aktualisiert still eine vorhandene Installation (Exit-Code ungleich 0 bei fehlender oder neuerer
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
| `wachhalten.sh` | Montags 03:30 (Europe/Berlin) per systemd-Timer: VMs starten, Runner online abwarten, wieder stoppen |
| `rendezvous-relay.sh <gerät>=<vmid>...` | Spiegelt während eines Laufs die Markendateien zwischen allen beteiligten Geräten (ab zwei) |
| `geraete.sh pruefen\|vmids\|relay\|matrix <auswahl>` | Löst die Geräteauswahl über `geraete.json` auf (ohne `--trocken`, reine Umrechnung) |

Laufzeit (Lauf 2, alles grün): gesamt rund 21 min, davon T1 rund 1 min je VM. Der Engpass ist
der Download der Artefakte auf die VMs (rund 130 KB/s); er macht den Großteil der rund 17 min
der Test-Jobs aus.

Updates-Ruhe (ändert Einstellungen, nur auf den Wegwerf-VMs 9101–9103 und nur im Lauf): Direkt vor dem Ruhe-Gate hält
`ci/e2e/vm-updates-pause.ps1` Windows Update und die automatischen Store-App-Updates an: Dienste `wuauserv`, `UsoSvc`,
`WaaSMedicSvc` stoppen und auf „deaktiviert“ stellen (bei `WaaSMedicSvc` zusätzlich über die Registry, soweit Windows es
zulässt), geplante Aufgaben unter `\Microsoft\Windows\WindowsUpdate\` und `\Microsoft\Windows\UpdateOrchestrator\`
deaktivieren, Richtlinien `WindowsStore\AutoDownload=2`, `WindowsUpdate\AU\NoAutoUpdate=1`, `AUOptions=1`,
`NoAutoRebootWithLoggedOnUsers=1` setzen. Windows Defender (Einstellungen, Echtzeitschutz, eigene Signatur-Aufgaben) bleibt unverändert; Signaturen, die über den angehaltenen Windows-Update-Dienst kämen, laufen im Lauf nicht mehr nach (der Snapshot-Stand gilt); die Tests
laufen unter aktivem Defender. Jeder Schritt hat eine Frist von 30 s und eine Logzeile in `vm-updates-ruhe-<gerät>.txt`;
ein Fehler erzeugt nur eine Warnung (fail-open). Der Reset zu Beginn jedes Laufs (`clean-base`) macht alles rückgängig.

Ruhe-Gate und Neustart-Beleg (nur lesen, ändert selbst keine Windows-Einstellung): Direkt nach dem Reset sind die
Test-VMs oft rund 10 min durch Windows-Hintergrundarbeit überlastet. Der Test-Job wartet deshalb vor dem
Gesundheits-Check bis zu 20 min auf Ruhe (`ci/e2e/vm-quiet-gate.ps1`: CIM unter 5 s, CPU-Mittel unter 25 % über
60 s, TrustedInstaller/TiWorker/CompatTelRunner/MsMpEng je unter 15 %, `netsh advfirewall firewall show rule`
unter 3 s, und 2 min am Stück kein Windows-Update-Prozess TiWorker/TrustedInstaller/WaaSMedicAgent/MoUsoCoreWorker und kein
Store-Installationsprozess WinStore.App/AppInstaller/WinGet). Läuft die Zeit ab, startet der Test trotzdem und das Job-Log trägt die Warnung „VM not calm“.
Wartezeit und Messwerte stehen minütlich im Job-Log und in `vm-ruhe-<gerät>.txt` im Artefakt. Boot-Zeit und
Uptime schreibt `ci/e2e/vm-boot-line.ps1` zu Jobbeginn und alle 5 min ins Job-Log (`RESTART DETECTED`, wenn sich
die Boot-Zeit ändert; Datei `boot-monitor-<gerät>.txt`); bei einem Fehlschlag folgen die Neustart-Ereignisse
(`ci/e2e/vm-restart-events.ps1`) ins Job-Log.

14-Tage-Regel: GitHub löscht Runner-Registrierungen nach 14 Tagen ohne Verbindung. Der
Montags-Timer (03:30 Uhr deutscher Zeit, nachts läuft sonst nichts auf dem Test-Host) startet die VMs deshalb einmal pro Woche. Meldet `pve-reset.sh` „Runner neu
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
