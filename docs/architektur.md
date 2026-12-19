# Architektur

Beschreibt den aktuellen Stand des Codes. Bei Widerspruch zwischen diesem Dokument und dem Code
gilt der Code; verbindliche Regeln stehen in `AGENTS.md`, Begründungen in `docs/entscheidungen/`.

## Überblick

HälpMi ist eine LAN-Alarmierung ohne zentralen Server: Jedes Gerät im selben Netz spricht direkt
mit jedem anderen Gerät (P2P). Es gibt zwei App-interne Rollen, **Admin** und **User**, die nichts
mit Windows-Rechten zu tun haben; ein Windows-Standardnutzer kann App-Admin sein.

### Prozesse auf einem Gerät

1. **`HaelpMi.Agent`**: startet bei Anmeldung (Task Scheduler, kein Dienst, weil ein
   SYSTEM-Dienst keine UI auf dem interaktiven Desktop zeigen kann). Läuft rechtelos im
   User-Kontext, hält alle Sockets offen, reagiert auf Hotkeys, zeigt bei Alarm das erzwungene
   Popup, sonst nur Tray-Icon.
2. **`HaelpMi.Config`**: startet nur bei Bedarf (Tray-Klick), zeigt Konfiguration bzw. bei
   Admin-Rolle das Admin-Dashboard. Spricht nie selbst ins Netz, nur per Named Pipe mit dem Agent.
3. **`HaelpMi.UpdateService`** (Windows-Dienst `HaelpMiUpdateService`, LocalSystem, Autostart): von Admin- und User-Installer eingerichtet.
   Spricht nie ins Netz, nur per lokaler Named Pipe mit dem Agent. Prüft Updates, installiert sie mit einem
   stillen Update-Installer, testet danach und stellt bei einem Fehler den alten Stand wieder her (siehe „Programm-Update“ unten).
4. **`HaelpMi.Notify`**: vom Agent gestartet, etwa 30 s nach einem Alarm ohne erreichbare
   Empfänger. Zeigt nur die neutrale Windows-Benachrichtigung „Wartung erforderlich“ und beendet
   sich. Eigenes Programm, weil Windows die Dateibeschreibung der .exe als Absender nennt: Hier
   steht „Arbeitsplatz-Dienst“, der Agent behält seine eigene. Kein Netz, keine Firewall-Regel.

### Kreis vs. Gruppe

- **Kreis**: netzwerktechnische Isolation über die `CustomerGroupId`, die der Install-Creator
  beim Bauen fest einbrennt. Jedes Paket trägt sie, jeder Empfänger verwirft fremde IDs sofort.
  Kein Dashboard-Objekt, keine Verwaltung.
- **Gruppe**: die einzige organisatorische Einheit im Admin-Dashboard (z. B. eine Etage), ein
  Zusammenschluss von Geräten/Räumen.

## Module und Schnittstellen

| Projekt | Typ | Aufgabe |
|---|---|---|
| `HaelpMi.Core` | Class Library | Modelle, JSON-Storage, Netzwerkprotokolle (UDP/TCP), IPC, Win32-Interop, Audio, Update-Krypto, Autostart; keine UI |
| `HaelpMi.UI` | WPF-Library | Gemeinsame Fenster/ViewModels (Popup, Dashboard, Config); bekommt Netzwerk/IPC per Context-Objekt |
| `HaelpMi.Agent` | WinExe (WPF + WinForms-Tray) | Hintergrundprozess: Listener, Sender, Hotkeys, Tray |
| `HaelpMi.Config` | WinExe (WPF) | Konfigurationsfenster bzw. Admin-Dashboard, separater Prozess |
| `HaelpMi.Notify` | WinExe (WinForms, ohne ProjectReference) | Zeigt den neutralen Wartungshinweis (Titel und Text als Argumente) und beendet sich |
| `HaelpMi.InstallCreator` | WinExe (WPF, Entwickler-Tool) | Baut pro Kunde den Admin-Installer (ruft `ISCC.exe`), erzeugt Kunden-/Gruppen-ID, Kundenwurzel, Beitrittsschlüssel, Vertrauensliste, Installer-Passwort und Lizenzdateien. Bewusst ohne Referenz auf Core/UI |
| `HaelpMi.UpdateService` | Windows-Dienst (`ServiceBase`, LocalSystem) | Prüfen, Installieren, Selbsttest und Rückweg bei Auto-Updates; derselbe Prozess läuft mit `--helper` aus der Sicherung als Helfer. Nur per lokaler Named Pipe. Logik in `HaelpMi.Core/UpdateService`, siehe `docs/wissen/update-dienst.md` |
| `HaelpMi.UpdateSigner` | CLI-Tool | Erzeugt Schlüsselpaare, signiert und prüft Manifeste v2 (Fallback und Notfall mit dem Reserveschlüssel); läuft nie beim Kunden. Format und Prüfer: `HaelpMi.Core/Updates`, siehe `docs/wissen/update-paket.md` |

Gemeinsame Oberflächen-Bausteine (Icons, Farben) liegen im Design-System-Verzeichnis `design/`
(siehe `design/KATALOG.md`).

### Netzwerk (Konstanten in `src/HaelpMi.Core/Models/AppConstants.cs`)

Fest, nicht konfigurierbar: eine Änderung erfordert ein Lockstep-Update aller Geräte.

| Port / Pipe | Protokoll | Zweck |
|---|---|---|
| 51500 | UDP-Broadcast | Boot-Call: Geräte-Erkennung inkl. Gossip (Antwort trägt bekannte Geräteliste) |
| 51501 | TCP | Alarm senden + Ack |
| 51502 | UDP-Broadcast | Config-Sync-Announce (neue Config-Versionsnummer) |
| 51503 | TCP | Vollständige Config abholen |
| 51504 | TCP | Exklusiv-Edit-Lock ("will editieren") |
| 51505 | TCP | Alarm-Feedback ("bin unterwegs", Status-Relay) |
| 51506 | TCP | Freigabe, Vertrauensliste, Manifest und Paket von einem Admin-PC abholen, Aktualitätsantwort, Update-Meldungen; nur Admin-PCs lauschen (Logik `UpdateDistribution`, Host `HaelpMi.Agent/UpdateDistributionHost`, siehe `docs/wissen/update-verteilung.md`) |
| Pipe `HaelpMi.Agent.Ipc` (+ Sitzungs-ID) | lokal | Config/Dashboard ↔ Agent |
| Pipe `HaelpMi.Agent.AlarmRelay`, `HaelpMi.Agent.AlarmFeedbackRelay` | lokal, sitzungsübergreifend | Weiterleitung zwischen Agent-Instanzen mehrerer Windows-Sitzungen |
| Pipe `HaelpMi.UpdateService.Ipc` | lokal, Zugriff über das Netz ausdrücklich verweigert | Agent ↔ Update-Dienst (vier Befehle: Status, Update prüfen und installieren, Vertrauensliste übernehmen, Agent meldet sich bereit) |

Kein Multicast, nur `255.255.255.255`-Broadcast (bleibt im Subnetz/VLAN). Jedes Paket wird vor
der Verarbeitung auf die `CustomerGroupId` geprüft. Kein Heartbeat, kein Polling.

### Windows-APIs

| Mechanismus | Wofür |
|---|---|
| `RegisterHotKey`/`UnregisterHotKey` | ein globaler Hotkey pro Alarm-Profil |
| `GetSystemMetrics(SM_REMOTESESSION)` | RDP-Erkennung, reine Live-Abfrage, nie langfristig geloggt |
| `SetThreadExecutionState` + `SendInput` | Bildschirmschoner während der Alarmanzeige unterdrücken |
| `schtasks.exe` | Autostart (`/SC ONLOGON /RL LIMITED`) |
| Dienst `HaelpMiUpdateService`, Aufgabe `HaelpMiUpdateResume` | per `sc.exe create` im Installer registriert; die Aufgabe legt der Dienst während eines Updates an und setzt damit nach einem Neustart fort |
| `WTSQueryUserToken`, `CreateProcessAsUser` | Helfer startet den Agent nach einem Update in jeder Benutzersitzung mit deren Rechten |
| `SetProcessMitigationPolicy` (RedirectionGuard) | Dienst und Helfer folgen keinen Verzeichnis-Umleitungen (Junctions) |
| `netsh advfirewall` | Installer: eingehende Programmregeln „HälpMi Agent“ (beide Installer) und „HälpMi Konfiguration“ (nur Admin-Installer) |

## Datenflüsse

### Gerät bootet
Der Agent sendet einen UDP-Broadcast (51500) mit seiner `CustomerGroupId`. Geräte im selben Kreis
antworten und hängen ihre bekannte Geräteliste an (Gossip). Ergebnis: `devices.json`.

### Alarm
Hotkey oder UI → Agent öffnet TCP-Verbindungen (51501) zu den Empfängern der Gruppe → Empfänger
bestätigt, zeigt das erzwungene Popup, unterdrückt den Bildschirmschoner, spielt den Ton auf allen
Audiogeräten auch bei Stummschaltung. Antworten laufen über den Feedback-Kanal (51505) zurück und
werden im Status-Banner gesammelt.

### Config-Änderung
Kein Save-Button: bei Blur eines gültig ausgefüllten Pflichtfelds wird gespeichert und die neue
`ConfigVersion` per UDP (51502) angekündigt. Geräte mit älterem Stand holen die Config per TCP
(51503) und laden sie im laufenden Prozess neu (Hot-Reload). Jede Änderung landet in der
Änderungshistorie mit Undo.

Auf Installationen mit Kundenwurzel (ab 1.0) gilt nur eine signierte Konfiguration: Das Admin-Gerät signiert sie mit seinem
Admin-Schlüssel, jedes Gerät prüft beim Empfang und bei jedem Laden von der Platte (`shared-config.signiert`). Gerätestatus
(Deaktivierung, „deinstalliert“, „gelöscht“) und das Geräteverzeichnis stehen in der Konfiguration; Gossip und unsignierte
Boot-Calls ändern sie dort nicht mehr. Ablauf, Formate und gemischter Betrieb mit 0.46.1: `docs/wissen/signierte-konfiguration.md`.

### Zwei Admins gleichzeitig
Beim Öffnen einer Gruppe/eines Alarm-Profils sendet das Dashboard "will editieren" (51504) an alle
erreichbaren Admin-Geräte im Kreis. Granularität pro Datensatz. Bei Millisekunden-Gleichstand
lehnen sich beide ab und versuchen es nach zufälligem Backoff (200–800 ms) erneut. Auto-Freigabe
nach 10 Minuten ohne Aktivität.

### Programm-Update
Getrennt vom Config-Hot-Reload. Ein PC installiert ein Update nur, wenn **zwei** Unterschriften stimmen: die des Anbieters (das Programm ist echt)
und die eines Admin-PCs dieses Kunden (Freigabe). Den Rest erledigt der Update-Dienst; der Agent holt nur die Daten.

1. **Anbieter:** Die Logik im Install-Creator (ohne Oberfläche; Fallback `HaelpMi.UpdateSigner`) baut kundenneutral einen stillen Update-Installer (`installer/HaelpMi-Update.iss`) und signiert das Manifest v2
   (Ed25519, Liste von Signaturen, Brückenversion; `docs/wissen/update-paket.md`).
2. **Admin-PC:** Das Dashboard (Reiter „Updates“) liest Installer und Manifest ein, prüft sie und signiert eine Freigabe: zuerst nur für den eigenen PC,
   nach dessen erfolgreichem Selbsttest einmal für alle (Umschlag Art „Freigabe“, ECDSA P-256; Epoche, laufende Nummer, Paketliste, Verteiler).
3. **Bekanntgabe:** per Boot-Call (Feld `UpdateAnnouncement`), kein Polling.
4. **Abruf:** Jeder Agent holt Freigabe, Manifest und Paket **von einem Admin-PC** (TCP 51506), nacheinander nach `WavePolicy` (erste Welle ein PC, dann wachsend
   mit der Zahl bestätigter, schon aktualisierter PCs). Die Verteilung hält bei 3 gescheiterten oder 10 % der bestätigten PCs an (`docs/wissen/update-verteilung.md`).
   User-PCs geben in 1.0 keine Pakete weiter. Das Update läuft ohne Hinweis am PC und beginnt nie während eines Alarms oder in den 2 Minuten danach.
5. **Prüfung im Dienst:** Der Agent reicht Paket, Manifest und Freigabe als Daten über die Pipe; der Dienst legt sie unter „Programme“ ab und prüft die eigene Kopie
   (Anbieter-Signatur, Admin-Ausweis nicht gesperrt, Freigabe, Epoche, Nummer, Hash, Version höher, Aktualitätsantwort eines Admin-PCs auf eine Challenge).
6. **Installation und Rückweg:** Der Dienst sichert den Programmordner und den Registry-Eintrag und startet den Helfer (die Sicherung selbst).
   Der Helfer startet den Update-Installer still, danach Dienst und Agents (in jeder vorher belegten Sitzung), und führt den Selbsttest aus. Misslingt etwas
   (auch bei Stromausfall, dann beim Hochfahren über die Aufgabe `HaelpMiUpdateResume`), spielt er die Sicherung zurück und merkt die Version als gescheitert.
   Journal, Zähler und Sicherung liegen in `Programme\HaelpMi-Update`, nie in `%ProgramData%\HaelpMi`. Einzelheiten und Journal-Stufen: `docs/wissen/update-dienst.md`.
7. **Meldung:** Der PC meldet das Ergebnis signiert (Geräteschlüssel) an einen Admin-PC; das Dashboard zeigt es je PC.

Der frühere Ablauf mit Dateitausch, Testinstanz auf separatem Port und Peer-Bestätigung (Swap-Pipeline) ist **nicht mehr vorgesehen**
(`docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`). Reste davon (`UpdateOrchestrator`, `SwapDirectoryMover`,
`UpdatePackageDistributionService`, `UpdateLockoutStore`, `UpdatePackageVerifier`, `UpdateSeedImporter`) liegen noch als nirgends aufgerufener Code im Repo
und sollen entfernt werden (offen, `docs/STATUS.md`).

## Vertrauensmodell

Jedes Gerät und jeder Kunde hat eine eigene Kette von Schlüsseln; es gibt keinen globalen Admin-Schlüssel und keine Rolle per Selbstauskunft.
Hintergrund: `docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`, Formate: `docs/wissen/vertrauenskern.md`, Plan: `docs/plan/sicherheit-update-1.0.md`.

- **Kundenwurzel** (ECDSA P-256, je Kundengruppe): Vertrauensanker. Ihr geheimer Teil liegt nur in Vaultwarden. Sie signiert nur zwei **Beitrittsschlüssel** (User, Admin)
  und die **Vertrauensliste** (gesperrte Ausweise, gültige Epoche).
- **Beitrittsschlüssel User und Admin:** stellen bei der Installation die Geräteausweise der Rolle aus. Der Admin-Beitrittsschlüssel liegt nur im
  passwortverschlüsselten Admin-Installer. Der entpackte Schlüssel wird nach der Installation vom PC gelöscht.
- **Geräteausweis:** ein X.509-Zertifikat in einer Kette aus genau drei Gliedern (Kundenwurzel, Beitrittsschlüssel, Gerät). **Die Rolle kommt aus dem ausstellenden
  Beitrittsschlüssel**, nie aus einer Angabe im Ausweis oder des Geräts. Geprüft wird ohne Windows-Zertifikatspeicher, ohne Netz und ohne Uhr.
- **Geräteschlüssel** (je PC) und **Admin-Schlüssel** (je Admin-PC, nur für das bestätigte Windows-Konto nutzbar, gebunden an die SID): ECDSA P-256 im
  Windows-Schlüsselspeicher der Maschine, nicht exportierbar.
- **Signierter Umschlag:** Originalbytes, Art, Formatversion, Kundengruppe, Inhalt und Ausweis werden gemeinsam signiert. Geprüft wird beim Empfang **und** beim Laden von der Platte.
  Eine Freigabe kann nie als Konfiguration gelten. Replay-Schutz über (Epoche, Zähler).
- **Geräteverzeichnis:** Neue Geräte gelten als „nicht zugelassen“, bis ein Admin sie anhand der Prüfwörter zulässt. Es bestätigt nur User-Geräte.
- **Wirkt in 1.0:** signierte Konfiguration, Gerätestatus, Abmeldung, Update-Freigabe und Update-Meldungen (`docs/wissen/signierte-konfiguration.md`). **Wirkt noch nicht:** Alarme,
  Quittungen, Rückmeldungen, Boot-Calls und Adressangaben bleiben ungeprüft (1.1); Mitlesen ist möglich (1.2); Sperren kann der Anbieter noch nicht erstellen (1.1).
- **Nicht abwehrbar:** ein lokaler Windows-Administrator am eigenen PC, Stören des Netzes und das Zurückhalten von Updates.

## Datenhaltung

JSON via `System.Text.Json`, atomar geschrieben (Temp-Datei + `File.Replace` mit Retry). Root:
`%ProgramData%\HaelpMi` (Maschinen-Scope).

| Datei | Inhalt |
|---|---|
| `settings.json` | lokale Geräte-Identität (DeviceId, Raum, Rolle-Cache) |
| `devices.json`, `removed-devices.json` | entdeckte bzw. entfernte Peer-Geräte |
| `shared-config.signiert` | geltende, vom Admin-PC signierte Konfiguration (mit Geräteverzeichnis und Gerätestatus); `shared-config.json` ist nur noch eine Anzeigekopie |
| `config-history.json` | Änderungshistorie inkl. Undo-Snapshots |
| `lizenz.json`, `lizenz-pending.json`, `license-reminder.json` | Lizenzstand des Geräts |
| `{app}\deployment.json` | Installer-fixe Werte (CustomerGroupId, Role, IsTestInstaller, Kundenwurzel) |
| `{app}\installed-by.json` | Konto mit Zugang zum Dashboard (Name und SID; es zählt die SID) |
| `{app}\ausweise.json`, `vertrauensliste.bin` | Ausweise des PCs und Vertrauensliste, öffentlich; geschrieben nur vom Installer |
| `update\` (Ordner) | Update-Verteilung im Agent: `approval.json` (Freigabestand), `trustlist.bin`, `packages\` (Manifest und Paket je Version); Einzelheiten `docs/wissen/update-verteilung.md` |
| `Programme\HaelpMi-Update\` | Dienst-Zustand: Anker, Vertrauensliste, Freigabestand, Journal, Sicherung, Paket, Dienst- und Audit-Log; schreibbar nur für SYSTEM und Administratoren, siehe `docs/betrieb.md` |
| Windows-Schlüsselspeicher (Maschine) | `HaelpMi.Geraeteschluessel`, auf Admin-PCs zusätzlich `HaelpMi.Adminschluessel`; nicht exportierbar, siehe `docs/wissen/installer-schluessel.md` |
| `audit.log`, `crash.log` | Logs, siehe `docs/betrieb.md` |

Install-Creator (nur Entwickler-Rechner): Kunden, Lizenzen, Schlüsselpaare und die Historie der
gebauten Installer liegen ausschließlich in Vaultwarden (Eintrag „HälpMi InstallCreator –
Kundendaten“, die Daten als verschlüsselter Anhang), Zugriff nur über die Bitwarden-CLI. `KundenSpeicher` hält den geladenen Stand im
Arbeitsspeicher, `BwTresor` liest und schreibt ihn mit Konfliktprüfung. Lokal unter
`%LocalAppData%\HaelpMi-InstallCreator` liegen nur `einstellungen.json` (Server-Adresse, zufällige
Gerätekennung) und `crash.log`. Den Zustand der CLI hält `BwProzess` im Arbeitsspeicher; auf der Platte
gibt es ihn nur im Temp-Ordner, solange ein `bw`-Befehl läuft.
Begründung: `docs/entscheidungen/0011-kundendaten-in-vaultwarden.md`.

## Kryptografie

Getrennte Schlüssel, nie verwechseln oder zusammenlegen (Regeln: `AGENTS.md` Teil B):

| # | Zweck | Stand |
|---|---|---|
| 1 | Kunden-Lizenzsignatur (Ed25519) | im Install-Creator erzeugt und signiert |
| 2 | Update-Signatur (Ed25519, eigener Schlüssel) und Reserveschlüssel | Manifest v2 mit Signaturliste, Prüfer und Signieren fertig (`docs/wissen/update-paket.md`); eingebaut sind **Platzhalter**, bis der Repo-Owner die echten Schlüssel einträgt (`docs/wissen/anbieter-schluessel.md`); Release-Gate bricht Builds mit Platzhaltern ab |
| 3 | Passwort des Admin-Installers | kein Schlüsselpaar; Pflicht, je Build zufällig erzeugt und nirgends gespeichert; verschlüsselt die Dateien im Installer |
| 4 | Kundenwurzel, Beitritts-, Geräte- und Admin-Schlüssel (ECDSA P-256) | Kundenwurzel und Beitrittsschlüssel erzeugt der Install-Creator (geheime Wurzel nur im Tresor, Beitrittsschlüssel im Installer: `docs/wissen/installer-schluessel.md`). Prüfkern in `HaelpMi.Core/Vertrauen`; genutzt für Konfiguration, Gerätestatus, Abmeldung und Updates (`docs/wissen/signierte-konfiguration.md`, `docs/wissen/update-verteilung.md`), noch nicht für Alarme; Formate: `docs/wissen/vertrauenskern.md` |

## Externe Abhängigkeiten

| Paket / Werkzeug | Version | Wo | Wofür |
|---|---|---|---|
| `NAudio` (MIT) | 2.2.1 | Core | Alarmton gleichzeitig über alle Ausgabegeräte (WASAPI) |
| `BouncyCastle.Cryptography` | 2.4.0 | Core, UpdateSigner, InstallCreator | Ed25519 (in .NET 10 nicht nativ) |
| `System.ServiceProcess.ServiceController` | 10.0.15 | UpdateService | Anbindung an den Dienststeuerungs-Manager (`ServiceBase`), bewusst ohne Generic Host (#352) |
| `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` | 2.9.2 / 2.8.2 / 17.11.1 | Tests | Test-Framework |
| Inno Setup (`ISCC.exe`) | – | `installer/` | Installer (nicht WiX) |

Kein Logging-Framework (eigene `CrashLogger`/`AuditLog`), kein DI-Container.

## Nicht im aktuellen Stand (nur `legacy/main-0.39.x`)

Frühere Fassungen dieses Dokuments und der `CLAUDE.md` beschrieben Funktionen, die nur im
eingefrorenen Legacy-Stand existieren und im aktuellen Code fehlen. Sie werden bei Bedarf über
eigene Tickets neu entwickelt (siehe `docs/entscheidungen/0001-neustart-auf-v0-16.md`):

- Revisionssicheres Audit-Log (Hash-Kette `audit.jsonl`, `AuditSyncService`, Ports 51507/51508,
  `AuditIngestStore`)
- Die alte Prüfung der Admin-Rolle (`AdminRoleSigner`/`AdminRoleVerifier`, „der Erste gewinnt“) ist durch das Vertrauensmodell oben ersetzt, nicht übernommen
- Self-Bootstrap-Update (`HaelpMi.UpdateBootstrapper`, `EmbeddedPackage`, Knopf "Update erstellen")
- LAN-Verschlüsselung, Fast User Switching (in der Legacy-Fassung)

## Bekannte offene Punkte

- ARM64 ist Ziel (`Platforms` enthält es), aber nicht Teil der Build-Pipeline.
- FlaUI-UI-Suite und Audio-Loopback-Suite sind nicht gebaut.
- Änderungshistorie und Antwort-Log enthalten Klarnamen; mit dem Auftraggeber bezüglich
  Personalrat abzustimmen.
- `Role` in Boot-Calls und Lizenzkontingent ist weiter eine ungeprüfte Selbstauskunft des Peers und dient nur der Anzeige; Rechte hängen am Admin-Ausweis (Signierung, Freigabe).
  Auch Alarme, Quittungen und Adressangaben sind ungeprüft, bis AP 10 und 11 (1.1) sie signieren.
- Der stillgelegte Swap-Code (siehe „Programm-Update“) ist noch nicht entfernt.
