# Update-Dienst, Helfer und Rückweg (Arbeitspaket 6, #323)

Plan: `docs/plan/sicherheit-update-1.0.md`, Abschnitt C („Update-Dienst“, „Helfer und Rückweg“). Hier steht, was in Arbeitspaket 6
gebaut ist und welche Entscheidungen dabei fielen. Abruf, Freigabe im Dashboard und Wellen im Agent folgen in Arbeitspaket 7.

## Teile

| Teil | Ort | Aufgabe |
|---|---|---|
| Dienst | `src/HaelpMi.UpdateService` (`UpdateServiceWorker`) | Läuft als SYSTEM, spricht nur über die lokale Named Pipe, prüft, legt ab, bereitet vor |
| Helfer | derselbe Prozess, Aufruf `--helper` | Läuft aus der **Sicherung** der bisherigen Dienst-Version, installiert, startet, testet, spielt zurück |
| Logik | `src/HaelpMi.Core/UpdateService` | Prüfkette, Protokoll, Journal, Ablauf; ohne Windows prüfbar |
| Windows | `src/HaelpMi.Core/UpdateService/Windows` | Dateien, Registry, Dienst, Aufgabenplanung, Sitzungen, Pipe-Rechte, RedirectionGuard |
| Agent | `UpdateServiceClient`, `UpdateReadyReporter`, `App.MeldeUpdateBereitAsync` | Ruft den Dienst, meldet nach einem Update „bereit“ |

## Prüfung der Gegenstelle (Agent → Dienst, #373)

Der Agent läuft als normaler Nutzer und kann das Token des SYSTEM-Dienstes nicht öffnen. Er prüft deshalb das **Programm** hinter der Pipe
(`PipePeer.ServerIsInstalledService`, Regeln in `ServiceImagePolicy`): Prozess-ID des Pipe-Servers → `QueryFullProcessImageName` muss exakt
der Programmdatei aus der Dienstkonfiguration (`QueryServiceConfig`) entsprechen, kanonisch (keine Verknüpfung, kein Kurzname), unter
`%ProgramFiles%` liegen, und der Prozess muss die PID haben, die die Dienstverwaltung dem laufenden Dienst zuordnet (`QueryServiceStatusEx`; sonst könnte ein anderer Nutzer die unveränderte Programmdatei selbst starten). Darf der normale Nutzer den SYSTEM-Prozess nicht öffnen (der Regelfall, „Zugriff verweigert“), ist das Programm nicht abfragbar; dann gilt die Prozess-ID-Gleichheit mit der Dienstverwaltung als Beleg und es zählt das Programm aus der Dienstkonfiguration. Die Dienstverwaltung zählt die ID nur, solange der Dienst `RUNNING` ist; nach der Prüfung werden Pipe-Server-ID und Dienst-ID erneut gelesen und müssen unverändert sein. Restfenster: Ein Prozess, der die Pipe-Instanz erzeugt, sein Handle weitergibt und endet, könnte die ID freigeben; sie müsste dann zufällig der neu gestartete Dienst erhalten, den ein normaler Nutzer weder starten noch beenden darf. Ob die Pipe die ID des beendeten Erzeugers weiter meldet, ist unter Windows nicht belegt; bleibt als Restrisiko, ein Challenge-Response über die Pipe würde es schließen (nicht Teil dieses Fixes; geplant, #377; Nachschärfung für nicht lesbare Programme: #375).
Weder Datei noch Ordner bis dorthin dürfen für Nicht-Administratoren schreibbar sein; jede andere Unklarheit lehnt ab.
Ist das Token ausnahmsweise lesbar (Administrator), muss es zusätzlich SYSTEM sein. Die Pipe-ACL (kein `CreateNewInstance` für Fremde) bleibt.

## Orte

Alles Folgende liegt unter „Programme“ (`UpdateServicePaths`), schreibbar nur für SYSTEM und Administratoren. Der Dienst prüft die Rechte
beider Ordner beim Start (`Ordnerrechte.FindeSchwachstelle`) und **verweigert sonst Updates** (Status `UpdatesPossible=false`).
`%ProgramData%\HaelpMi` fassen Dienst und Helfer **nie** an.

| Pfad | Inhalt |
|---|---|
| `C:\Program Files\HaelpMi` | Programmordner, den der Installer ersetzt |
| `C:\Program Files\HaelpMi-Update\anchor.json` | Kopie der Kundenwurzel (Vertrauensanker) |
| `…\trustlist.bin` | höchste angenommene Vertrauensliste |
| `…\state.json` | höchster Freigabestand, gescheiterte Versionen |
| `…\journal.json`, `result.json` | Stufe des laufenden Updates, Ergebnis des letzten |
| `…\backup\` | Sicherung des Programmordners; **zugleich der Helfer** |
| `…\backup-registry.json` | Sicherung des Deinstallations-Eintrags |
| `…\package\` | vom Dienst selbst abgelegtes Paket |
| `…\expected-agents.json`, `ready-agents.json` | Einmalwerte (nur als Hash) und Bereit-Meldungen |
| `…\service.log`, `audit.log`, `installer.log` | Dienst-Log, Audit-Protokoll mit Hash-Kette, Installer-Protokoll |

Zähler und Journal liegen bewusst **außerhalb** des Programmordners: Ein Rückweg spielt den Programmordner zurück und darf den Zähler
nicht mitdrehen (sonst wäre ein altes Update nach einem Rückweg wieder gültig). Die Datei `state.json` wird bei Beschädigung nie durch
einen leeren Zustand ersetzt, sondern führt zum Fehler.

## Die vier Befehle

Rahmenformat (`Protocol`): Art (2 Byte), Länge (4 Byte), Inhalt, Big Endian; Länge wird vor dem Reservieren von Speicher geprüft, ein Rahmen
hat höchstens 128 KiB. Der Dienst nimmt **keine Pfade, Argumente oder Versionsnummern** an, nur Daten.

| Befehl | Inhalt vom Agent | Antwort |
|---|---|---|
| Status | – | Versionen, Stand der Vertrauensliste und Freigabe, gescheiterte Versionen, letztes Ergebnis, `UpdatesPossible` |
| Update prüfen und installieren | Manifest und Freigabe; dann das Paket in Teilen; dann die Aktualitätsantwort | `Ok`, sonst nur die grobe Art der Ablehnung |
| Vertrauensliste übernehmen | die Liste (Umschlag) | `Ok` oder Ablehnung |
| Agent meldet sich bereit | Einmalwert und Selbsttest-Befund | `Ok` oder Ablehnung |

Die Pipe (`PipePeer.CreateSecurity`): SYSTEM und Administratoren voll, angemeldete Nutzer lesen und schreiben, **Zugriff über das Netz
ausdrücklich verweigert** (Deny vor Allow), niemand außer SYSTEM und Administratoren darf Instanzen anlegen. Die erste Instanz trägt
`FirstPipeInstance`: Ist der Name schon belegt, beendet sich der Dienst, statt neben einem fremden Server zu laufen. Bis zu 32 Verbindungen
gleichzeitig, 5 s bis zum ersten Rahmen, 30 s Lese-Zeitlimit je weiterem Rahmen, 15 min je Verbindung. Der Agent prüft vor jeder Nachricht, dass am anderen Ende SYSTEM läuft.
Die Prozess-ID des Clients stammt vom Betriebssystem (`GetNamedPipeClientProcessId`). Höchstens 6 Installationsversuche je 10 min, gezählt erst nach bestandener Vorprüfung (Müll verbraucht den Zähler nicht);
für Vertrauenslisten gibt es keinen Zähler. Immer nur ein Update gleichzeitig. Ist der Pipe-Name beim Start schon belegt, wartet der Dienst und
versucht es weiter, statt sich zu beenden; er arbeitet nie mit einem fremden Server. Ein Journal der Stufe „vorbereitet“ (Absturz in der
Sicherung) verwirft der Dienst beim Start.

## Prüfkette (`UpdateChecker`, Schritt 7 des Plans)

Alles auf **eigener Kopie** im geschützten Ordner. Jede Ablehnung steht mit Grund im Audit-Protokoll; dem Aufrufer wird der Grund nie genannt.

1. Vertrauensliste und Anker vorhanden.
2. Manifest: Rahmen, Anbieter-Signatur (eingebaute Schlüssel), Produkt, Architektur, Kanal (Testpaket nie auf Produktivgerät), Version höher
   als die installierte, installierte Version mindestens die kleinste Ausgangsversion.
3. Freigabe (`ApprovalChecker`): Umschlag der Art Freigabe mit gültigem **Admin**-Ausweis, nicht gesperrt, Geltungsbereich (nur dieser PC oder
   alle), Epoche passend zur Vertrauensliste, Nummer nicht niedriger als der höchste angenommene Stand. Der Stand wird **vor** den weiteren
   Prüfungen gemerkt, auch bei einer Stopp-Nachricht.
4. Gestoppt, Paket nicht in der Liste (Version, SHA-256 der Manifest-Datei und des Pakets), Version schon auf diesem PC gescheitert: Ablehnung.
5. Paket empfangen: genau so viele Bytes wie im Manifest, Hash prüfen, erst dann unter `package\HaelpMi-Update-<Version>.exe` ablegen.
6. Aktualität: Der Dienst erzeugt eine Challenge (32 Byte, einmal, 60 s). Der Agent holt von einem in der Freigabe genannten Admin-PC eine
   Antwort (Umschlag Art `Aktualitaetsantwort`, Geräteausweis Rolle User). Sie nennt Challenge, anfragendes Gerät, SHA-256 der Freigabe, Epoche
   und Nummer. Die Challenge gilt auch nach einer Ablehnung als verbraucht.
7. Vorbereitung (`UpdatePreparer`): Platz prüfen (3-fache Größe des Programmordners plus Paket), Journal, Sicherung des Programmordners und
   des Registry-Eintrags, Aufgabe „beim Hochfahren fortsetzen“, Helfer aus der Sicherung starten.

### Format der Freigabe (Inhalt des Umschlags, für Arbeitspaket 7)

```json
{
  "scope": "all",
  "deviceId": null,
  "packages": [{ "version": "1.0.1", "manifestSha256": "<64 hex>", "packageSha256": "<64 hex>" }],
  "epoch": 1,
  "number": 5,
  "stopped": false,
  "distributors": ["<Fingerabdruck des Geräteschlüssels eines Admin-PCs>"],
  "required": []
}
```

`scope` ist `all` (ohne `deviceId`) oder `device` (mit `deviceId`). `required` nennt spätere Angaben, ohne die die Freigabe falsch verstanden
würde; diese Version lehnt jede ab. Version nur als `HAUPT.NEBEN.FIX` mit Ziffern, weil sie in einen Dateinamen einfließt.

### Format der Aktualitätsantwort

```json
{ "challenge": "<Base64>", "requester": "<Geräte-ID des Anfragenden>", "approvalSha256": "<64 hex über den Inhalt der Freigabe>", "epoch": 1, "number": 5 }
```

## Journal und Wiederanlauf (`UpdateHelper`)

Das Journal hält die letzte erreichte Stufe fest, **bevor** der nächste Schritt beginnt. Aufruf des Helfers: direkt vom Dienst (`--helper`) oder
beim Hochfahren durch die Aufgabe (`--helper --resume`).

| Stufe | Bedeutung | Wiederanlauf |
|---|---|---|
| `Prepared`, `BackedUp` | nichts am Programmordner verändert | direkt: installieren; nach Neustart: **abbrechen**, nie blind installieren |
| `Installing` | Installer lief oder wurde unterbrochen, Ordner kann halb sein | Rückweg |
| `Installed`, `Started` | neuer Stand komplett | Dienst und Agents starten, Selbsttest, sonst Rückweg |
| `Succeeded` | Selbsttest bestanden | aufräumen |
| `RollingBack` | Rückweg läuft | Rückweg wiederholen (höchstens 3 Versuche, dann Aufgabe entfernen, Journal bleibt, Ergebnis `…:RueckwegGescheitert`) |
| `RolledBack` | alter Stand läuft | aufräumen |

Der Test `Absturz_AnJederStelle_AuchImRueckweg_HinterlaesstNieEinenHalbenStand` bricht an jeder Stelle des Ablaufs ab und danach noch einmal an
jeder Stelle des Wiederanlaufs (mehr als 100 Kombinationen, mit und ohne Installer-Fehler) und verlangt: Journal und Aufgabe weg, Programmordner
und Registry beide alt oder beide neu, Dienst läuft.

**Selbsttest** binnen 2 min (`HelperOptions`): Version in „Installierte Apps“ und der Agent-Datei, der neue Dienst antwortet mit der Version,
Port 51501 gebunden (nur wenn Agents gestartet wurden), und jeder gestartete Agent hat „bereit“ gemeldet. Konfiguration lesbar, Signieren und
Prüfen sowie der Port prüft der **Agent selbst** (`App.UpdateSelbsttest`, nutzt `Eigenpruefung`), weil nur er an `%ProgramData%\HaelpMi` und
den Schlüssel darf. „Bereit“ zählt nur vom Prozess, den der Helfer gestartet hat: Einmalwert als Umgebungsvariable (nicht als Argument),
auf der Platte nur als Hash, vom Agent sofort aus der Umgebung entfernt; der Helfer gleicht die vom Dienst gemeldete Prozess-ID mit den selbst
gestarteten ab.

**Rückweg**: Agents und Dienst beenden, Programmordner und Registry-Eintrag aus der Sicherung, Version als gescheitert merken, Dienst und
Agents (alter Stand) in den vorher erfassten Sitzungen starten, Audit-Eintrag, Ergebnis für den Admin in `result.json` (der Agent liest es über
„Status“; die signierte Meldung an das Dashboard folgt in Arbeitspaket 7). Der Rückweg nutzt nur die lokale Sicherung, er ist kein Downgrade von außen.

## Agent in jeder Sitzung (#178)

`UserSessions` erfasst vor dem Update jede Sitzung mit einem laufenden Agent aus dem Programmordner (`Process.SessionId`, auch getrennte
Sitzungen) und startet danach in jeder davon mit `WTSQueryUserToken` und `CreateProcessAsUser` einen Agent mit den Rechten des Nutzers
(AP 0, S1–S4). Gibt es die Sitzung nicht mehr, wird sie übersprungen. Nach einem Neustart gibt es die alten Sitzungen meist nicht mehr; dann
startet die Autostart-Aufgabe die Agents bei der Anmeldung und der Selbsttest verlangt keine Bereit-Meldung. #178 schließt der Merge nur, wenn
auch Reparatur und Update von Hand abgedeckt sind (siehe Ticket); das ist hier **nicht** der Fall.

## RedirectionGuard

Dienst und Helfer schalten ihn beim Start selbst ein (`ProcessHardening.EnableRedirectionGuard`, `SetProcessMitigationPolicy`) und lesen ihn
zurück. Gelingt das nicht, verweigert der Dienst Updates (`RedirectionGuard` im Status). Der Helfer bricht dann ab. `DirectoryMirror` folgt
außerdem selbst nie einer Umleitung und bricht ab, wenn es in Programm- oder Sicherungsordner eine gibt.

**Vererbung an den Agent (Frage aus AP 0):** Gemessen im CI (`RedirectionGuardTests`): Ein Prozess, den ein geschützter Prozess startet,
**übernimmt** den Schutz. Der vom Helfer in einer Sitzung gestartete Agent läuft also mit RedirectionGuard, ein per Autostart gestarteter
nicht. Der Schutz blockiert nur das Folgen von Verzeichnis-Umleitungen (Junctions), die ein nicht erhöhter Nutzer angelegt hat; der Agent nutzt
im Normalbetrieb keine, der Schutz wirkt für ihn eher zusätzlich. Dass der Agent dadurch nicht gestört wird, ist noch **nicht** am
echten System gezeigt; der E2E-Fall „Agent nach Update“ (AP 8) prüft, dass er nach dem Helfer-Start Konfiguration lesen und Alarm senden
kann, und mit einer Junction im Datenordner, dass er sie nicht folgt (Gegenprobe: ohne Junction läuft er).

## Audit-Protokoll

`audit.log` im Ordner des Dienstes, eine Zeile je Ereignis, Hash-Kette (jede Zeile trägt den Hash der vorigen), nur anhängend. Ereignisse:
`update.started`, `update.installed`, `update.rolledback`, `update.rollback.failed`, `update.aborted`, `update.rejected` (mit Grund, auch
abgelehnte Signatur), `update.selftest.failed`, `update.step.failed`, `trustlist.rejected`, `update.refused`, `request.failed`. Nie ein
Paketinhalt oder Schlüsselmaterial. Offen: Aufbewahrung 1 Jahr und Schutz gegen Löschen (`AGENTS.md` Teil A „Audit-Log“) sind hier nicht
umgesetzt; die Datei liegt im geschützten Ordner, aber ein lokaler Administrator kann sie ersetzen (Hash-Kette zeigt es, verhindert es nicht).

## Entscheidungen in diesem Arbeitspaket

Von der Projektleitung vertretbar selbst getroffen (Auftrag zu #323), hier und im PR begründet:

1. **Die Sicherung ist der Helfer.** Der Plan nennt den Helfer „eine Kopie der bisherigen Dienst-Version samt Laufzeit im geschützten Ordner“.
   Eine zweite Kopie wäre gleich groß und gleich alt; die Sicherung des Programmordners enthält ohnehin genau diesen Stand, samt
   selbstständiger .NET-Laufzeit (die Nutzlast wird mit `--self-contained` veröffentlicht). Der Helfer läuft deshalb aus
   `HaelpMi-Update\backup\HaelpMi.UpdateService.exe`. Sicherung und Journal macht noch der alte Dienst, damit der Helfer beim Start schon
   existiert.
2. **Format der Freigabe und der Aktualitätsantwort** legt dieses Paket fest (siehe oben), weil der Dienst sie prüfen muss und Arbeitspaket 7
   sie nur erzeugt. Die Kundengruppe steht im Umschlag, nicht im Inhalt.
3. **Vorbereitung im Dienst, Rest im Helfer.** Der Plan nennt Sichern und Journal als Schritte des Helfers; weil der Helfer aus der Sicherung
   läuft, muss sie vorher entstehen.
4. **Die Sicherung wird bei jedem Update neu aufgebaut** (Spiegeln, nicht Anhängen) und bleibt bis zum nächsten Update (Plan Schritt 6).
5. **Der Vertrauensanker ist eine Kopie** im Ordner des Dienstes (übernommen aus `deployment.json`, wenn die Ordnerrechte stimmen). Eine
   spätere Änderung der Datei im Programmordner ändert ihn nicht. Wird derselbe PC einer anderen Kundengruppe zugeordnet, muss die
   Deinstallation `HaelpMi-Update` entfernen (siehe „Offen“).
6. **Rückweg höchstens dreimal**, danach bleibt das Journal liegen und die Aufgabe wird entfernt, damit ein defekter PC nicht bei jedem
   Start Agents beendet. Das Ergebnis meldet `…:RueckwegGescheitert`.
7. **Nach einem Neustart wird nie blind installiert** (Stufen `Prepared`/`BackedUp`): Die Prüfung ist Stunden alt, das Update läuft nur nach
   neuer Anfrage.
8. **Alte Befehle des Dienstes entfallen** (`Install` mit Pfad, `StartTest`, `ConfirmSwap`, `Rollback`). Der Swap-Code (`UpdateOrchestrator`,
   `SwapDirectoryMover`, `UpdateServiceIpcClient`) bleibt als stillgelegter Code im Repo, ohne Verbindung zum neuen Dienst, bis Arbeitspaket 7
   ihn ersetzt. Er ist nirgends aufgerufen.

## Ergebnis des Sicherheitsreviews (frische Instanz)

Keine Rechteausweitung und keine Umgehung der Prüfkette gefunden. Behoben: hängendes Journal nach Absturz in der Vorbereitung, Zähler vor der
Prüfung (Aussperren durch lokale Nutzer), Besetzen aller Pipe-Plätze durch stille Verbindungen, Beenden des Dienstes bei besetztem Pipe-Namen,
irreführender Kommentar zum fehlgeschlagenen Rückweg. Bewusst offen (mittel/leicht), nicht Teil dieses Pakets:

- Der Helfer fragt den Dienst im Selbsttest über die öffentliche Pipe; ein Nutzer, der Plätze besetzt, kann einen Selbsttest scheitern lassen.
  Abgemildert durch kurze Wartezeit und mehr Plätze; Vorschlag für AP 7: Selbsttest-Abfrage ohne Pipe, und einen Fehlschlag durch
  Nichterreichbarkeit nicht als „Version gescheitert“ vermerken.
- `FailedVersions` ist pro Gerät dauerhaft; eine neue Freigabe hebt es nicht auf (AP 7: Aufheben mit höherer Freigabenummer).
- Endzustand „Rückweg gescheitert“: Journal bleibt, der Status zeigt es; die Behebung ist die Reparatur-Installation (Admin).
- Langsames Hochladen mit gültigen öffentlichen Unterlagen kann den Platz für ein Update bis 15 min blockieren (Gesamtdauer begrenzen: AP 7).
- Audit-Protokoll: kein Größenlimit, Kette nicht prozessübergreifend gesperrt (Dienst und Helfer), Hash des letzten Eintrags wird je
  Eintrag neu gelesen.
- Paket und Sicherung werden nicht aufgeräumt (Platz, später); `blockReason` wird nur beim Start berechnet.
- Der Rückweg stellt nur Programmordner und Registry-Eintrag her; ändert ein Paket Dienst-Konfiguration, Aufgaben oder Firewall, bleibt das stehen.
- `ConnectAsync` setzt keine Impersonation-Stufe `Identification`; RedirectionGuard unter Windows 10 ist nicht geprüft (Windows 11 vorausgesetzt).

## Installation (#346)

Admin- **und** User-Installer richten den Dienst ein: Auch ein User-PC lässt sich nur über seinen lokalen Dienst aktualisieren (der Agent holt das Paket
vom Admin-Gerät und reicht es dem Dienst; „User-PCs geben in 1.0 keine Pakete weiter“ betrifft nur das Weitergeben). Der Update-Installer
richtet ihn nicht ein und hält ihn nicht an; das tut der Helfer.

| Schritt | Wo | Was |
|---|---|---|
| Vor dem Kopieren | `CurStepChanged(ssInstall)` | `sc stop`, wartet bis zu 30 s. Nie über den Dateinamen beenden: Auch der Helfer eines laufenden Updates heißt so |
| Nach den endgültigen Ordnerrechten | `CurStepChanged(ssPostInstall)` | Ordner `{autopf}\HaelpMi-Update`: Besitzer Administratoren, keine Vererbung, nur SYSTEM und Administratoren Vollzugriff (vorhandener Inhalt bleibt); `sc create` bzw. `sc config` (LocalSystem, Autostart), `sc failure` (Neustart nach 1 min), `sc start` ohne den Start abzuwarten (scheitert er, steht nur eine Warnung im Setup-Log, die Installation gilt als erfolgreich) |
| Fehler beim Einrichten | `MeldeUpdateDienstFehler` | Installation bricht nicht ab (Alarme gehen vor), Meldung mit Lösungsweg und Eintrag im Setup-Log. Ein Dienst, der nur nicht anläuft, löst keine Meldung aus |
| Deinstallation | `EntferneUpdateDienst` | Dienst anhalten und löschen, Aufgabe `HaelpMiUpdateResume` löschen, Ordner `HaelpMi-Update` samt Sicherung und Anker entfernen |

Die Programmdatei liegt im Programmordner (Nutzlast des Install-Creators und der CI). Es gibt keine Firewall-Regel für den Dienst: Er spricht nie ins
Netz. `%ProgramData%\HaelpMi` wird vom Installer-Teil des Dienstes nicht angefasst. Upgrade von 0.46.1 (weder Dienst noch Ordner) und von 0.48.x
(Dienst vorhanden, wird gestoppt, ersetzt und neu eingerichtet) prüft der CI-Lauf „Installer-Lebenszyklus"; im E2E prüft T1 (Marke `[T1D]`),
dass Dienst und Ordner nach der Installation eingerichtet sind, nicht dass der Dienst läuft.

## Offen

- **Dienststart auf den E2E-VMs (#352):** Windows meldete beim Start Fehler 1053 („antwortete nicht rechtzeitig“, 30 s), auf VM C immer, auf VM A teils; als Konsolenprogramm startete dieselbe Datei binnen Sekunden. Die 30 s laufen vom Prozessstart bis zum Aufruf von `StartServiceCtrlDispatcher`. Bis dahin baute der Dienst den kompletten Generic Host (Konfiguration, DI, Logging, rund 25 Dateien) und lud `HaelpMi.Core.dll`, obwohl er davon nichts nutzt. Arbeitshypothese (Messdaten der Läufe lagen nicht vor): Auf einem frisch installierten PC mit Echtzeitscan und ohne Internet kostet jede neu geladene Datei Prüfzeit, die Summe überschritt 30 s. Behebung: Der Dienst ist ein schlankes `ServiceBase` (`ServiceEntry`, `UpdateServiceHost`); `ServiceBase.Run` ist der erste Aufruf, `OnStart` kehrt sofort zurück, Core und die Initialisierung laufen danach auf einem eigenen Thread (`ServiceRunner`). Das Dienst-Log (`service.log`) nennt beim Start „Prozessstart bis Main“ und „Main bis Dienst bereit“; so ist ein erneuter Fehler messbar. T1 prüft jetzt, dass der Dienst nach der Installation „Running“ erreicht (Marke `[T1D]`), der E2E-Lauf sammelt zusätzlich `dienst-diagnose.txt` (nur lesende Abfragen, keine Änderung an Defender oder Dienst). Weder ein Defender-Ausschluss noch ein größerer `ServicesPipeTimeout` wird verwendet. Der Installer wartet den Start weiterhin nicht ab; `StoppeUpdateDienst` wartet bis zu 40 s auf das Ende eines laufenden Starts, stoppt dann (bis zu 30 s) und beendet bei einem hängenden Dienst den Prozess (Wiederanlauf vorher abgeschaltet, zuerst `taskkill` mit Dienstfilter, danach über den Dateinamen).

- Die Wirkung gegen eine echte Umleitung des Datenordners, Stromausfall (VM hart aus), zwei Sitzungen und der Angriff „lokaler Nutzer spricht
  den Dienst über das Netz an“ brauchen den Sammel-E2E (AP 8). Vorgesehene Fälle (Nummern ab T43, T41 und T42 sind vergeben): defektes, echt
  signiertes Paket; Stromausfall während der Installation; zwei Sitzungen auf einem PC (eine getrennt); lokaler Nutzer spricht den Dienst direkt
  an, auch über das Netz; Datenordner durch Junction ersetzt (vor Update und Rückweg). Jeder Angriffstest mit Gegenprobe.
- Der Handtest unter Windows 11 mit „Benutzer wechseln“ (getrennte Sitzung) steht aus.
- Audit-Protokoll: Aufbewahrung und Schutz gegen Löschen (siehe oben).
- Hinweis zur Meldung an das Dashboard: Der Dienst schreibt das Ergebnis nur in `result.json`; Boot-Call mit Version bzw. Fehlercode und signierte Meldung sind Arbeitspaket 7.
