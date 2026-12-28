# Datenblatt HälpMi 1.0 – Vorlage für die Website

Stand: 2026-12-15, aktualisiert nach dem Stand von `develop` v0.48.57 (geschrieben am 2026-12-11 nach v0.48.46). Die Vorlage ist ein **Entwurf**: Sie ist noch nicht
vom Repo-Owner freigegeben, und die Generalprobe der Updates unter Windows (#325) steht noch aus.

> **OFFEN – nicht veröffentlichen, bevor Abschnitt 4 Punkt 11 geklärt ist (Ticket #409; Prüfsumme #381):** Prüfsumme/Bezugsweg der Installer, Zahl und Ersatz der Verwaltungsrechner, Datenschutz, stiller Installationsmodus, Skalierung, Windows Server/Terminalserver und Supportkontakt sind im Repo nicht belegt und im Text bewusst nicht beantwortet.

**Zielgruppe:** IT-Verantwortliche öffentlicher Verwaltungen und von Unternehmen mit Publikumsverkehr (Bürgerbüros, Ämter, Schalter, Empfang, Kundencenter). Sie prüfen technisch, ob sich HälpMi in ihr Netz einfügt, und wollen vorab einen Überblick. Das Datenblatt ist **kein Verkaufstext**: Es nennt auch, was HälpMi nicht kann. HälpMi ist nicht für Arztpraxen oder andere Einrichtungen mit Patientendaten gedacht; das Datenblatt macht dazu keine Aussage und bewirbt dafür nichts.

Zweck: Das Datenblatt auf der Website (Seite `haelpmi-datenblatt`, Repo der Website, gepflegt von Lio) soll für HälpMi 1.0 überarbeitet
werden. Dieses Dokument liefert dafür (1) den heutigen Text, (2) den neuen Text je Abschnitt, (3) die Liste der sichtbaren Änderungen
und (4) die offenen Punkte. Jeder **neue oder geänderte** Satz hat eine Fundstelle in diesem Repo (Spalte „Beleg“ bzw. `[Beleg: …]`).
Unveränderte Sätze stehen schon auf der Website und tragen keinen Beleg.

Dieses Repo ist öffentlich. Deshalb stehen hier **keine Kundennamen, Preise und Vertragsdetails**; die Abschnitte „Im Einsatz bei“, „Lizenz“
(Preistabelle, Einrichtung) und „Kontakt“ des Datenblatts sind unten nur als Platzhalter geführt und bleiben ganz bei Lio.

Nicht Teil von 1.0 und deshalb **nicht im Datenblatt**: signierte Alarme, Quittungen und Rückmeldungen, Sperren durch den Anbieter,
Verschlüsselung des Netzverkehrs und die Lizenzsperre nach Ablauf der Frist (#353). Beleg: `docs/release-notes/1.0.0.md`
(Abschnitt „Bekannte Einschränkungen und Restrisiken“), `docs/STATUS.md` („Beschlossen am 2026-12-07“). Die Vorlage nennt dafür keine Termine
und keine künftigen Versionen.

Die Sätze „HälpMi ist kein Notrufsystem …“ bleiben **wörtlich unverändert** (Abschnitt 1.6 und 2.6).

---

## 1. Heutiger Datenblatt-Text (aus den Bausteinen zusammengesetzt)

Quelle: Website-Repo, `src/seiten/haelpmi-datenblatt.html` mit den Bausteinen `haelpmi-einleitung`, `haelpmi-merkmale`, `haelpmi-ablauf`,
`haelpmi-funktionen`, `haelpmi-kein-notruf`, `haelpmi-stand` und den Werten aus `site.json`. Gelesen am 2026-12-11, nichts verändert.

### Teil „Für Anwender und Entscheider“

**1.1 Einleitung**
Ein stilles Alarmsystem für das Firmennetzwerk. Es läuft lokal – ohne Cloud und ohne Server. HälpMi ist im Einsatz und wird laufend weiterentwickelt.

**1.2 Das Wichtigste in Kürze**
- *Stiller Alarm:* Eine Tastenkombination schickt unauffällig eine Alarmmeldung an festgelegte Kollegen im selben Netzwerk.
- *Ohne Cloud:* Alles bleibt im eigenen Firmennetzwerk. HälpMi braucht kein Internet.
- *Ohne Server:* Es wird kein eigener Server gebraucht. Die Rechner sprechen direkt miteinander.

**1.3 So läuft ein Alarm ab**
1. *Auslösen:* Sie drücken eine Tastenkombination. Es kommt keine Rückfrage, Sie müssen nichts auswählen. Das klappt auch, wenn gerade ein Programm im Vollbild läuft.
2. *Der Alarm kommt an:* Bei den festgelegten Kollegen erscheint ein Fenster ganz vorne. Der Raum steht groß darin, der Name klein. Ein Signal ertönt, auch wenn der Ton aus ist oder Kopfhörer stecken. Ein laufender Bildschirmschoner geht aus.
3. *Kollegen melden sich:* Kollegen klicken auf „Bin unterwegs“. Wer den Alarm ausgelöst hat, sieht unten rechts auf dem Bildschirm, wie viele den Alarm bekommen haben und wer kommt.
4. *Der Alarm endet:* Der Alarm wird alle 5 Sekunden wiederholt. Er endet, sobald genug Kollegen unterwegs sind, nach spätestens 5 Minuten oder mit „Abbrechen“. Eine Minute nach dem letzten Signal schließt sich das Fenster bei den Kollegen von selbst.

**1.4 Wichtigste Funktionen**
- *Mehrere Alarme:* Zum Beispiel „Hilfe vom Nachbarbüro“ und „Hilfe von allen“. Jeder Alarm hat eine eigene Tastenkombination und eigene Empfänger.
- *Fenster bleibt offen:* Das Alarmfenster lässt sich erst schließen, wenn genug Kollegen unterwegs sind oder der Alarm beendet ist. Wie viele Kollegen das sein müssen, legen Sie fest.
- *Drei Signaltöne:* Für eingehende Alarme stehen drei verschiedene Signaltöne zur Wahl.
- *Testalarm:* Mit einem Testalarm an den eigenen Rechner prüfen Sie, ob Fenster und Signal funktionieren.
- *Mehrere Benutzer am Rechner:* Sind an einem Rechner mehrere Windows-Benutzer angemeldet, bekommt der Benutzer den Alarm, der gerade davor sitzt.

**1.5 Im Einsatz bei** – Platzhalter, Text bleibt bei Lio (Kundenbezug, nicht im öffentlichen Repo).

**1.6 Kein Notrufsystem**
HälpMi ist kein Notrufsystem. Es setzt keinen Notruf ab und ersetzt weder den Notruf 110 oder 112 noch vorgeschriebene Melde- und Alarmwege. HälpMi ist nur eine Ergänzung.

**1.7 Lizenz** – Platzhalter (Preise, Einrichtung, Vertragsbedingungen), Text bleibt bei Lio.

**1.8 Kontakt** – Platzhalter, Text bleibt bei Lio.

### Teil „Für Ihre IT“

**1.9 Rechner**
- Windows 11 oder Windows 10 (ab Version 1607), jeweils 64 Bit.
- .NET muss nicht extra installiert werden, HälpMi bringt alles mit.
- Kein Internet und kein eigener Server nötig.
- Für die Installation braucht man Administratorrechte. Im Alltag läuft HälpMi ohne diese Rechte.

**1.10 Netzwerk und Firewall**
- Alle Rechner im selben Netzwerk (gleiches Subnetz). Über VPN oder getrennte VLANs funktioniert es nicht.
- Die Windows-Firewall muss auf jedem Rechner eingehend UDP 51500 und 51502 sowie TCP 51501, 51503 und 51505 zulassen, auf Verwaltungsrechnern zusätzlich TCP 51504.

**1.11 Aktueller Stand**
Die Daten, die die Rechner untereinander schicken, sind aktuell nicht verschlüsselt. Die Verschlüsselung ist noch nicht umgesetzt.

---

## 2. Neuer Text für 1.0, Abschnitt für Abschnitt

Hinweis zur Wortwahl: Auf der Website heißt der Arbeitsplatz „Rechner“ und die verwaltende Person „Administrator“. Die Vorlage bleibt dabei.
Im Programm heißen sie „PC“ und „Admin“; das Datenblatt erklärt den Begriff „Verwaltungsrechner“ einmal (Abschnitt 2.10).

### 2.1 Einleitung

> Ein stilles Alarmsystem für das Firmennetzwerk. Es läuft lokal – ohne Cloud und ohne Server. HälpMi ist im Einsatz und wird laufend weiterentwickelt.

Unverändert. Die Aussagen „lokal, ohne Cloud, ohne Server“ gelten weiter: `AGENTS.md` Teil B „Architekturprinzipien“ („Kein zentraler Server-Prozess oder Broker“),
`docs/architektur.md`. Auch die Updates laufen über Admin-Rechner im eigenen Netz, nicht über einen Server des Anbieters (`docs/wissen/update-verteilung.md`, Punkt 4).

### 2.2 Das Wichtigste in Kürze

Die drei Karten bleiben. Dazu kommen zwei neue Karten. Die Gestaltung (Icons) wählt Lio.

> **Stiller Alarm** – unverändert.
> **Ohne Cloud** – unverändert.
> **Ohne Server** – unverändert.
>
> **Updates unter Ihrer Kontrolle** – Neue HälpMi-Versionen werden zentral vom Administrator freigegeben. Kein Rechner installiert ein Update ohne diese Freigabe.
>
> **Einstellungen sind geschützt** – Einstellungen und Gerätestatus gelten nur, wenn ein Verwaltungsrechner sie bestätigt hat.

| Satz | Beleg |
|---|---|
| „Neue HälpMi-Versionen werden zentral vom Administrator freigegeben.“ | `docs/handbuch/admin-updates.md`, „So läuft ein Update“, Absatz „Die Freigabe gilt …“ |
| „Kein Rechner installiert ein Update ohne diese Freigabe.“ | `docs/handbuch/admin-updates.md`, „Was Updates nicht können“, erster Punkt; `docs/architektur.md`, „Programm-Update“ Punkt 5 |
| „Einstellungen und Gerätestatus gelten nur, wenn ein Verwaltungsrechner sie bestätigt hat.“ | `docs/wissen/signierte-konfiguration.md`, erster Absatz; `docs/release-notes/1.0.0.md`, „Signierte Einstellungen“ |

Die Formulierung „geschützt“ ist bewusst auf die Einstellungen beschränkt. Alarme selbst sind in 1.0 noch nicht abgesichert (siehe 2.11 und Offene Punkte).

### 2.3 So läuft ein Alarm ab

Unverändert. Der Alarmweg ändert sich in 1.0 nicht sichtbar. Ein Satz kommt hinzu, weil Updates nun den Alarmablauf berühren können:

> Während eines Alarms erscheint am Rechner kein Update-Hinweis und es startet dort kein Update aus der Verteilung. **Ausnahme:** Der Administrator kann am eigenen Verwaltungsrechner „Nur diesen Rechner aktualisieren“ wählen; das beendet dort auch einen laufenden Alarm (siehe 2.12).

Beleg: `docs/handbuch/admin-updates.md`, „Wie die PCs vorgehen“, Punkt „Nie mitten im Alarm“; `docs/handbuch/nutzer-update-hinweis.md`, letzter Punkt der Liste.

### 2.4 Wichtigste Funktionen

Die fünf Karten bleiben. Neue Karten (nur Funktionen, die der Anwender oder Administrator sieht):

> **Update per Freigabe** – Der Administrator liest ein Update vom Installationspartner ein und aktualisiert zuerst seinen eigenen Rechner. Erst wenn das gut gegangen ist, gibt er es für alle frei. Die anderen Rechner holen es sich dann selbst.
>
> **Schrittweise Verteilung** – Die Rechner aktualisieren sich nacheinander, nicht alle gleichzeitig. Zuerst ist ein Rechner dran, mit jedem erfolgreich aktualisierten Rechner kommen weitere hinzu.
>
> **Automatischer Rückweg** – Gelingt ein Update an einem Rechner nicht, stellt er den alten Zustand selbst wieder her und meldet den Fehler an den Administrator.
>
> **Verteilung anhalten** – Scheitern zu viele Rechner, hält die Verteilung von selbst an. Der Administrator kann sie auch jederzeit selbst stoppen.
>
> **Rechner zulassen** – Neue Rechner erscheinen beim Administrator als „noch nicht zugelassen“. Er vergleicht sechs Prüfwörter, die der Rechner anzeigt, und lässt ihn zu oder sperrt diesen einzelnen Rechner im Dashboard. Ein Widerruf durch den Anbieter (Sperrliste für Verwaltungsrechner oder Installer) ist in 1.0 noch nicht möglich. Der Alarm funktioniert auch bei Rechnern, die noch nicht zugelassen sind.
>
> **Rechner deaktivieren** – Der Administrator kann einen Rechner im Dashboard deaktivieren. Auch das gilt nur mit Bestätigung eines Verwaltungsrechners.
>
> **Hinweis vor dem Update** – Am Rechner erscheint vor einem Update ein Hinweis. Der Nutzer kann die Erinnerung zweimal um eine Stunde verschieben; beim dritten Hinweis beginnt das Update eine Stunde später ohne weitere Frage. Wird der Hinweis gar nicht beantwortet, startet das Update nicht, der Rechner bleibt dann auf dem alten Stand.
>
> **Admin-Installer mit Passwort** – Der Installer für Verwaltungsrechner ist verschlüsselt und nur mit Passwort zu öffnen.

| Satz | Beleg |
|---|---|
| Update einlesen, zuerst eigener Rechner, dann alle; andere holen sich das Update selbst | `docs/handbuch/admin-updates.md`, „So läuft ein Update“ Schritte 1 bis 3 |
| Vom Installationspartner, der es erstellt und signiert | `docs/handbuch/admin-updates.md`, Schritt 1 |
| Nacheinander; zuerst ein Rechner, dann wachsend mit der Zahl schon aktualisierter | `docs/handbuch/admin-updates.md`, „Wie die PCs vorgehen“; `docs/architektur.md`, „Programm-Update“ Punkt 4 (`WavePolicy`) |
| Rechner stellt alten Zustand selbst wieder her und meldet den Fehler | `docs/handbuch/admin-updates.md`, „Wenn etwas nicht klappt“, erster Punkt; `docs/architektur.md`, Punkt 6 |
| Verteilung hält von selbst an, Admin kann stoppen | `docs/handbuch/admin-updates.md`, „Wenn etwas nicht klappt“, Punkte „hält … von selbst an“ und „Verteilung anhalten“ |
| Neue Rechner „noch nicht zugelassen“, sechs Prüfwörter, zulassen oder sperren | `docs/handbuch/admin-pcs-zulassen.md`, „Einen PC zulassen“; `docs/release-notes/1.0.0.md`, „PCs zulassen“ |
| Alarm funktioniert auch ohne Zulassung | `docs/handbuch/admin-pcs-zulassen.md`, Einleitung |
| Deaktivierung gilt nur mit Bestätigung eines Verwaltungsrechners | `docs/wissen/signierte-konfiguration.md`, erster Absatz („Gerätestatus (Deaktivierung, „deinstalliert“) … gelten nur noch, wenn ein Admin-Gerät …“) |
| Hinweis vor dem Update, zweimal eine Stunde verschieben | `docs/handbuch/nutzer-update-hinweis.md` |
| Admin-Installer verschlüsselt, nur mit Passwort | `docs/handbuch/admin-installer-passwort.md`, erster Absatz |

Der Begriff „Rechner deaktivieren“ ist bereits Teil der Dashboard-Funktionen (Lizenzkontingent); neu in 1.0 ist nur die Bestätigung durch einen Verwaltungsrechner.
Lio kann die Karte weglassen, wenn sie zu technisch wirkt (siehe Offene Punkte).

### 2.5 Im Einsatz bei

Platzhalter, bleibt bei Lio. Kein Inhalt aus diesem Repo.

### 2.6 Kein Notrufsystem

Unverändert, wörtlich:

> **HälpMi ist kein Notrufsystem.** Es setzt keinen Notruf ab und ersetzt weder den Notruf 110 oder 112 noch vorgeschriebene Melde- und Alarmwege. HälpMi ist nur eine Ergänzung.

### 2.7 Lizenz

Platzhalter, bleibt bei Lio. In 1.0 gibt es **keine Lizenzsperre nach Ablauf einer Frist**. Fehlt die Lizenz oder ist sie ungültig, senden und empfangen Rechner ohne Admin-Rolle keine Alarme (Hinweis „Keine gültige Lizenz“); Rechner mit Admin-Rolle senden und empfangen weiter (`docs/release-notes/1.0.0.md`). Diese Folge gehört in den Teil „Für Ihre IT“, damit ein Lizenzfehler nicht überrascht.
Beleg für die Abgrenzung: `docs/wissen/vertrag-anlage-lizenzkontrolle.md` („D – Sperre nach Frist (#353): nicht Teil von 1.0“); die Lizenz- und Sperrhinweise #133 ff. sind nur Hinweise (`docs/STATUS.md`).

### 2.8 Kontakt

Platzhalter, bleibt bei Lio. Der Kontakt des Installationspartners ist noch nicht bekannt und bleibt als Platzhalter im Text:

> **[Kontakt Installationspartner – OFFEN, vor Veröffentlichung eintragen]**

Im Programm ist er ebenfalls noch nicht hinterlegt (siehe Offene Punkte).

### 2.9 Für Ihre IT – Einleitung

> Technische Voraussetzungen für die Einrichtung durch den Administrator. Neu in 1.0: Updates laufen über einen Update-Dienst auf jedem Rechner.

Beleg zum zweiten Satz: `docs/betrieb.md`, „Installation und Start“, dritter Punkt.

### 2.10 Rechner

> - Windows 11 oder Windows 10, jeweils 64 Bit. Der Schutz gegen untergeschobene Verzeichnis-Umleitungen (Junctions und Symlinks) wirkt nur auf Windows 11 und Windows 10 22H2; auf anderen Windows-10-Ständen ist er nicht geprüft. Eine Mindestversion von Windows 10 nennt die Vorlage nicht (siehe Offene Punkte).
> - .NET muss nicht extra installiert werden, HälpMi bringt alles mit.
> - Kein Internet und kein eigener Server nötig.
> - Für die Installation braucht man Administratorrechte. Im Alltag läuft HälpMi ohne diese Rechte.
> - HälpMi wird immer nach `C:\Program Files\HaelpMi` installiert. Daneben legt der Installer den Ordner `C:\Program Files\HaelpMi-Update` an, der nur für das System und Administratoren zugänglich ist.
> - Der Installer richtet den Windows-Dienst „HaelpMiUpdateService“ ein. Er ist auf automatischen Start gestellt (der Installer wartet den Start nicht ab), läuft mit Systemrechten, installiert die freigegebenen Updates und spricht nie ins Netzwerk.
> - **Verwaltungsrechner:** Auf jedem Rechner, der das Dashboard bietet, wird der verschlüsselte Admin-Installer mit Passwort ausgeführt. Dabei legt der Administrator fest, welches Windows-Konto das Dashboard öffnen darf.
> - Die Installer sind in 1.0 noch nicht mit einer Windows-Codesignatur versehen. Windows zeigt daher bei der Installation eine Warnung („Der Computer wurde durch Windows geschützt“, Herausgeber „Unbekannt“); sie lässt sich mit „Weitere Informationen“ → „Trotzdem ausführen“ bestätigen. Wer Software zentral verteilt oder einen Virenscanner einsetzt, richtet für `C:\Program Files\HaelpMi` und `C:\Program Files\HaelpMi-Update` bei Bedarf eine Ausnahme ein.
> - Die Installer legen die Lizenztexte der verwendeten Fremdsoftware unter `C:\Program Files\HaelpMi\Lizenzen` ab.
> - Hängt ein Windows-Hilfsprogramm bei der Installation (zum Beispiel die Firewall-Verwaltung), bricht der Installer es nach einer Frist ab. Antwortet die Windows-Firewall nicht, legt er die Regeln nicht an und weist auf der Abschlussseite darauf hin; der Installer im Reparaturmodus holt das nach. Dann sind die Ports (siehe 2.11) von Hand oder per Richtlinie freizugeben.
> - Ausnahme: Auf Rechnern mit dem eingebauten Windows-Konto „Administrator“ läuft HälpMi nach einem Update mit erhöhten Rechten, weil es dort kein eingeschränktes Konto gibt.

| Satz | Beleg |
|---|---|
| Windows 10 oder 11, 64 Bit | `docs/release-notes/0.48.21.md` Zeile 15; `docs/release-notes/1.0.0.md`, „Systemvoraussetzungen“ |
| .NET nicht nötig | `docs/release-notes/1.0.0.md`, „Systemvoraussetzungen“ (letzter Satz) |
| Kein Internet nötig | Updates gibt der Admin-PC im eigenen Netz weiter: `docs/wissen/update-verteilung.md` Punkt 4; Update-Dateien kommen vom Installationspartner: `docs/handbuch/admin-updates.md`, Schritt 1 |
| Administratorrechte nur für die Installation | unverändert; `installer/HaelpMiCommon.iss.inc` (Kommentar vor `EnsureFirewallRules`: „the app itself never does“) |
| Fester Ordner | `docs/betrieb.md`, „Installation“, erster Punkt; `docs/release-notes/1.0.0.md`, „Feste Installationsordner“ |
| Ordner `HaelpMi-Update`, Zugriff nur SYSTEM und Administratoren | `docs/betrieb.md`, „Installation und Start“, dritter Punkt |
| Dienst: Name, SYSTEM, Autostart, spricht nie ins Netz | `docs/betrieb.md` (derselbe Punkt); `docs/release-notes/1.0.0.md`, „Update-Dienst“ |
| Admin-Installer verschlüsselt, Passwort, Windows-Konto | `docs/handbuch/admin-installer-passwort.md`, „Installieren“ Schritt 2 |
| Installer ohne Codesignatur, Windows-Warnung | `docs/handbuch/admin-installer-passwort.md`, „Windows-Warnung bei der Installation (SmartScreen)“; `docs/release-notes/1.0.0.md`, „Bekannte Einschränkungen“ |
| Lizenztexte im Installer | `installer/HaelpMiCommon.iss.inc` Zeilen 63 und 64 (`{app}\Lizenzen`); `docs/release-notes/1.0.0.md`, „Lizenztexte der Bestandteile“ |
| Frist für Hilfsaufrufe, Firewall-Regeln bei hängender Firewall übersprungen | `installer/HaelpMiGemeinsam.iss.inc` (`ExecMitFrist`, `FirewallAntwortetNicht`, `FirewallHinweis`); `installer/HaelpMiCommon.iss.inc` Zeile 531 (Abschlussseite) |
| Eingebautes Administratorkonto | `docs/handbuch/admin-updates.md`, „Wenn Sie das eingebaute Administratorkonto nutzen“; `docs/release-notes/1.0.0.md`, „Bekannte Einschränkungen“ |

Nicht aufgenommen, weil nicht belegt oder technisch zu tief für ein Datenblatt: die Sicherung des Update-Dienstes beim Rückweg (Details in `docs/wissen/update-dienst.md`).

### 2.11 Netzwerk und Firewall

> - Alle Rechner im selben Netzwerk (gleiches Subnetz). Über VPN oder getrennte VLANs funktioniert es nicht.
> - Der Installer legt auf jedem Rechner eine eingehende Windows-Firewall-Regel für das Programm „HaelpMi.Agent.exe“ an, auf Verwaltungsrechnern zusätzlich für „HaelpMi.Config.exe“. Die Deinstallation entfernt sie.
> - Wer die Firewall zentral (Gruppenrichtlinie) verwaltet und lokale Regeln nicht zulässt, gibt stattdessen die Ports frei: eingehend UDP 51500 und 51502 sowie TCP 51501, 51503 und 51505 auf jedem Rechner. Auf Verwaltungsrechnern zusätzlich TCP 51504 (Bearbeitungssperre) und **neu TCP 51506** (Update-Abruf).
> - Port 51506 brauchen nur Verwaltungsrechner. Auf den anderen Rechnern lauscht dort kein Programm. Sie verbinden sich ausgehend mit einem Verwaltungsrechner.
> - Der Update-Dienst selbst braucht keine Firewall-Regel.

| Satz | Beleg |
|---|---|
| Subnetz, kein VPN | unverändert (Broadcast-Erkennung): `docs/architektur.md`, Port-Tabelle (51500 UDP-Broadcast) |
| Installer legt Programmregeln an, Deinstallation entfernt | `docs/betrieb.md`, „Installation und Start“, vierter Punkt; Code: `installer/HaelpMiCommon.iss.inc` (`EnsureFirewallRules`), `installer/HaelpMiGemeinsam.iss.inc` (`ErneuereAgentRegel`), `installer/HaelpMiDeinstallation.iss.inc` |
| GPO: Programme oder Ports freigeben | `docs/betrieb.md`, „Installation und Start“, Schluss des vierten Punkts |
| Ports 51500 bis 51505 | `src/HaelpMi.Core/Models/AppConstants.cs` Zeilen 10 bis 36; `docs/architektur.md`, Port-Tabelle |
| TCP 51504 nur Verwaltungsrechner | `docs/architektur.md`, Port-Tabelle (51504); `installer/HaelpMiCommon.iss.inc` (Kommentar „HaelpMi.Config.exe öffnet nur in der Admin-Rolle Sockets (Config-Sync, Edit-Lock)“) |
| TCP 51506, nur Admin-PCs lauschen | `src/HaelpMi.Core/Models/AppConstants.cs` Zeile 72 (`UpdatePackageTcpPort = 51506`); `docs/architektur.md`, Port-Tabelle (51506: „nur Admin-PCs lauschen“); `docs/wissen/update-verteilung.md`, Punkt 4 und „Firewall und Installer“; `src/HaelpMi.Agent/UpdateDistributionHost.cs` Zeile 201 |
| Update-Dienst braucht keine Regel | `docs/betrieb.md`, „Installation und Start“, dritter Punkt |

Zu den Ports 51507 und 51508: In 1.0 nicht belegt, sie gehören zum alten Stand (`docs/architektur.md`, „Nicht im aktuellen Stand“). Sie stehen **nicht** im Datenblatt.

Die bisherige Website-Notiz „Kein Satz, dass die Installation die Firewall selbst einrichtet“ ist mit dem aktuellen Installer überholt (Beleg oben). Sie war für einen älteren Stand geschrieben.
Ob die Programmregeln auch bei GPO-verwalteten Firewalls greifen, ist nicht Gegenstand dieser Vorlage; deshalb steht der Hinweis auf die Port-Freigabe in der Liste.

### 2.12 Aktueller Stand

Der bisherige Satz zur Verschlüsselung bleibt. Ergänzt wird, was 1.0 absichert und was nicht, damit Entscheider die Lage richtig einschätzen. Das ist eine Empfehlung; Hannes entscheidet, ob sie ins Datenblatt kommt (Offene Punkte).

> - Die Daten, die die Rechner untereinander schicken, sind aktuell nicht verschlüsselt. Die Verschlüsselung ist noch nicht umgesetzt.
> - Einstellungen, Gerätestatus und freigegebene Updates sind dagegen auf Echtheit geprüft: Ein Rechner übernimmt sie nur mit der Signatur eines Verwaltungsrechners.
> - Alarme selbst sind in 1.0 noch nicht auf diese Weise geprüft.
> - Das Update über „Nur diesen Rechner aktualisieren“ beendet am Verwaltungsrechner alle HälpMi-Programme, auch bei einem laufenden Alarm. Der Administrator führt es deshalb nur außerhalb eines Alarms aus.
> - Der Signalton ertönt bei jedem eingehenden Signal neu (etwa alle 5 Sekunden), bis der Alarm beendet ist.
> - Ist ein Rechner gesperrt (Windows-Taste + L), wird das Alarmfenster nicht auf dem Sperrbildschirm erzwungen. Nach dem Entsperren erscheint es, solange der Auslöser noch wiederholt (höchstens etwa 5 Minuten). Verpasste Alarme werden nicht nachgereicht.
> - HälpMi zeigt am Rechner nicht an, ob die Verbindung zu den anderen Rechnern besteht. Der Selbsttest prüft Fenster und Ton am eigenen Rechner.
> - Die Installer sind nicht von Microsoft signiert (siehe 2.10); Windows zeigt dafür eine Warnung.
> - Ein Update dauert an einem Rechner etwa 10 bis 40 Sekunden. In dieser Zeit ist er nicht alarmbereit und kann keinen Alarm auslösen. Ein Alarm, der in dieser Zeit eintrifft, wird bis zu fünf Minuten lang wiederholt und erreicht den Rechner danach.

| Satz | Beleg |
|---|---|
| Nicht verschlüsselt | `docs/release-notes/1.0.0.md`, „Mitlesen bleibt möglich“ |
| Einstellungen, Gerätestatus signiert geprüft | `docs/wissen/signierte-konfiguration.md`; `docs/release-notes/1.0.0.md`, „Signierte Einstellungen“ |
| Updates nur mit Anbieter-Signatur und Admin-Freigabe | `docs/handbuch/admin-updates.md`, „Was Updates nicht können“; `AGENTS.md` Teil B „Architekturprinzipien“, Punkt „Automatische Programm-Updates“ |
| Alarme noch nicht geprüft | `docs/release-notes/1.0.0.md`, „Alarme, Quittungen und Rückmeldungen sind in 1.0 noch ungeprüft“; `docs/STATUS.md` („Beschlossen am 2026-12-07“) |
| Update „Nur diesen PC“ beendet alle Programme auch im Alarm (#393) | `docs/handbuch/admin-updates.md`, „Achtung bei „Nur diesen PC aktualisieren““; `docs/release-notes/1.0.0.md` |
| Signalton je Signal, gesperrter PC, keine Nachlieferung, kein Verbindungshinweis | `docs/release-notes/1.0.0.md`, „Bekannte Einschränkungen“; `docs/handbuch/nutzer-kurzanleitung.md`, „Was passiert, wenn ich nicht am Platz bin“ |
| 10 bis 40 Sekunden, Alarm danach erreicht | `docs/handbuch/admin-updates.md`, „Wie die PCs vorgehen“, Punkt „Kurze Unterbrechung“; `docs/handbuch/nutzer-update-hinweis.md` |

---

## 3. Sichtbare Änderungen 1.0 (für Lio)

Was sich gegenüber dem heutigen Datenblatt-Stand (0.46.x, Kundenstand) ändert und auf der Website sichtbar werden kann.
Alle Punkte stehen so in `docs/release-notes/1.0.0.md` (Entwurf) und im Handbuch.

| # | Änderung | Wo im Datenblatt | Beleg |
|---|---|---|---|
| 1 | **Updates über das Dashboard:** Der Administrator liest ein Update ein, aktualisiert zuerst seinen Rechner und gibt es dann für alle frei. Kein Rechner installiert ohne Freigabe. | 2.2, 2.4 | `docs/handbuch/admin-updates.md`; `docs/release-notes/1.0.0.md` |
| 2 | **Verteilung in Wellen:** nacheinander, zuerst ein Rechner, dann wachsend; nie mitten im Alarm (Ausnahme: „Nur diesen Rechner“ am eigenen Verwaltungsrechner). | 2.3, 2.4 | `docs/handbuch/admin-updates.md`, „Wie die PCs vorgehen“; `docs/architektur.md` |
| 3 | **Anhalten:** von selbst bei 3 gescheiterten Rechnern oder 10 % der bestätigten (zugelassenen) Rechner (was zuerst eintritt); jederzeit auch per Hand. | 2.4 | `docs/handbuch/admin-updates.md`, „Wenn etwas nicht klappt“; `docs/wissen/update-verteilung.md` |
| 4 | **Automatischer Rückweg** bei einem fehlgeschlagenen Update. Ob er im Alltag unter Windows zuverlässig greift, belegt erst die Generalprobe (#325). | 2.4 | `docs/handbuch/admin-updates.md`; `docs/STATUS.md` („Noch offen für 1.0“, AP 8) |
| 5 | **Signierte Einstellungen:** Gruppen, Alarmarten, Zuordnungen, Gerätestatus und Geräteverzeichnis gelten nur mit der Signatur eines Verwaltungsrechners. | 2.2, 2.12 | `docs/wissen/signierte-konfiguration.md`; `docs/release-notes/1.0.0.md` |
| 6 | **Rechner zulassen oder sperren** mit sechs Prüfwörtern (Wörter, Emojis oder Zeichen wählbar). Die Wortliste ist noch Entwurf. | 2.4 | `docs/handbuch/admin-pcs-zulassen.md`; `docs/wissen/pruefwoerter-liste.md` |
| 7 | **Deaktivierung** eines Rechners gilt nur mit Bestätigung eines Verwaltungsrechners. | 2.4 | `docs/wissen/signierte-konfiguration.md`, erster Absatz |
| 8 | **Admin-Installer mit Passwort**, legt das Windows-Konto für das Dashboard fest. Datei und Passwort getrennt weitergeben. | 2.4, 2.10 | `docs/handbuch/admin-installer-passwort.md` |
| 9 | **Installer mit Update-Dienst** `HaelpMiUpdateService` und Ordner `C:\Program Files\HaelpMi-Update`. | 2.10 | `docs/betrieb.md`, „Installation und Start“; `docs/STATUS.md` (#346) |
| 10 | **Fester Installationsordner** `C:\Program Files\HaelpMi`; ein anderer Ordner wird abgelehnt. | 2.10 | `docs/betrieb.md`, „Installation“ |
| 11 | **Firewall:** neu TCP 51506 (Update-Abruf) auf Verwaltungsrechnern; Programmregeln legt der Installer an. | 2.11 | `src/HaelpMi.Core/Models/AppConstants.cs`; `docs/architektur.md`, Port-Tabelle; `docs/betrieb.md` |
| 12 | **Hinweis am Rechner** vor dem Update (zweimal um eine Stunde verschiebbar; nie im Alarm). | 2.4 | `docs/handbuch/nutzer-update-hinweis.md` |
| 13 | **Kurze Unterbrechung** beim Update: etwa 10 bis 40 Sekunden nicht alarmbereit. | 2.12 | `docs/handbuch/admin-updates.md` |
| 14 | **Migration:** 1.0 wird einmal an jedem Rechner von Hand installiert, Verwaltungsrechner zuerst. Geräte-ID, Lizenz und Einstellungen bleiben erhalten. Alarme gehen in jedem Zwischenstand in alle Richtungen. Kein direkter Rückweg, nur Deinstallation und Neuinstallation der alten Version. | Handbuch, nicht ins Datenblatt (zu detailliert); höchstens ein Satz in 2.10 | `docs/handbuch/admin-migration-1-0.md`; `docs/release-notes/1.0.0.md` |

Hinweis zu Punkt 14: Der Migrationsablauf gehört ins Handbuch bzw. in die Versionshinweise, nicht ins Datenblatt. Vorschlag für einen Satz, falls gewünscht:
„Der Umstieg von früheren Ständen geschieht einmalig von Hand an jedem Rechner; Einstellungen und Lizenz bleiben erhalten.“ (Beleg: `docs/handbuch/admin-migration-1-0.md`, Einleitung.)

Nicht sichtbar bzw. nicht im Datenblatt: Schlüsselarten, Ausweise, Replay-Schutz, Hash-Ketten und weitere Interna (`docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`).

---

## 4. Offene Punkte

Vor der Veröffentlichung klären oder bewusst als Einschränkung stehen lassen:

1. **Platzhalter `[Kontakt Installationspartner]` (offen, bewusst stehen gelassen):** Im Dashboard-Bereich „Updates“ ist der Kontakt des Installationspartners noch nicht hinterlegt
   (`docs/STATUS.md`, Offene Annahmen zu #321 und #324; `docs/handbuch/admin-updates.md`, letzter Absatz). Das Datenblatt nennt den Kontakt nur über den bestehenden Kontaktblock von Lio.
2. **Prüfwörter-Liste ist Entwurf** und wartet auf die Durchsicht durch Hannes (`docs/wissen/pruefwoerter-liste.md`). Ein Release mit den Prüfwörtern darf erst nach der Freigabe erscheinen. Das Datenblatt sagt deshalb nur „sechs Prüfwörter“, nennt keine Wörter und keine Anzahl der Wörter in der Liste.
3. **Windows-Mindestversion:** Die Website nennt „ab Version 1607“. Das ist im Repo nicht belegt und steht deshalb **nicht** in der Vorlage; belegt ist nur „Windows 10 oder Windows 11, 64 Bit“ (`docs/release-notes/0.48.21.md`, `docs/release-notes/1.0.0.md`). Der Schutz gegen untergeschobene Verzeichnis-Umleitungen wirkt nur auf Windows 11 und Windows 10 22H2, Windows 10 ist damit nicht geprüft (`docs/release-notes/1.0.0.md`, „Systemvoraussetzungen“). Empfehlung: „ab 1607“ auf der Website streichen oder durch den Repo-Owner belegen lassen.
4. **Generalprobe und Handtest stehen aus** (#325, `docs/STATUS.md`): Aussagen zum Rückweg, zum Dienst nach Neustart und zur Wellenverteilung sind aus Code und Handbuch belegt, aber noch nicht unter Windows in der Generalprobe bestätigt. Das Datenblatt erst nach deren Abschluss veröffentlichen.
5. **Anbieter- und Reserveschlüssel:** Die öffentlichen Teile sind seit v0.48.52 eingetragen (#362, `docs/release-notes/1.0.0.md`); die Wiederherstellung des Reserveschlüssels wird vor dem Release geübt. Die Datenblatt-Texte zu Updates gelten erst mit dem Release.
6. **Offene Entscheidung für Hannes – Ehrlichkeit zur Absicherung:** Abschnitt 2.12 nennt, dass Alarme in 1.0 noch nicht geprüft sind und dass der Netzverkehr unverschlüsselt ist. Der Verschlüsselungs-Satz steht schon im heutigen Datenblatt. Ob der Zusatz zu Alarmen ins Datenblatt kommt, entscheidet der Repo-Owner; er enthält absichtlich keine Termine.
7. **Karte „Rechner deaktivieren“ (2.4)** ist für Entscheider unter Umständen zu technisch; Lio kann sie weglassen. Fachlich belegt ist sie.
8. **Begriffe:** Website sagt „Rechner“ und „Administrator“, das Programm „PC“ und „Admin“. Vorschlag: im Datenblatt „Rechner“ und „Administrator“ beibehalten, den Begriff „Verwaltungsrechner“ einmal erklären („Rechner mit dem Admin-Installer, auf dem das Dashboard läuft“).
9. **Medien, die veralten:** Was in HälpMi-Seite und Datenblatt an Bildern oder Videos hängt (Videos laut `site.json` mit `videos`-Einstellungen, Vorführung des Alarms), zeigt Dashboard und Alarmfenster des Stands 0.46.x. Neu sind in 1.0 der Reiter „Updates“, die Spalte „Zulassung“, die Erstbestätigung, das Info-Fenster mit Prüfwörtern und der Update-Hinweis am Rechner. Alles, was das Dashboard (Geräte/Lizenz, Updates) zeigt, muss neu aufgenommen werden. Das Alarmfenster ist unverändert. Die Optik des Bereichs „Updates“ ist bisher nur im Quelltext geprüft, nicht unter Windows (`docs/STATUS.md`, Offene Annahmen zu #324).
10. **Kundenbezug und Preise:** Die Abschnitte „Im Einsatz bei“, „Lizenz“ (Preise, Einrichtung) und „Kontakt“ bleiben allein auf der Website. Nichts davon gehört in dieses öffentliche Repo.
11. **OFFEN – Fund aus dem Nutzertest IT, noch zu klären (nicht aus dem Repo belegbar; Ticket #409, Prüfsumme #381; Datenblatt nicht veröffentlichen, bevor das geklärt ist):** Prüfsumme oder anderer Echtheitsnachweis der Installer neben der Windows-Warnung (belegt ist nur: in 1.0 gibt es keine Prüfsumme und keine Signatur, Verlass auf den Übergabeweg und bei Zweifel telefonische Rückfrage, `docs/handbuch/admin-installer-passwort.md`, „Echtheit“; diese Einschränkung gehört offen ins Datenblatt, ob und wann eine Prüfsumme kommt, ist #381) und Bezugsweg der Installer und Update-Dateien; Zahl und Ersatz der Verwaltungsrechner; Datenschutz (welche Daten, wo, wie lange); stiller Installationsmodus für Softwareverteilung (im Repo belegt: `/VERYSILENT /SUPPRESSMSGBOXES /PASSWORTDATEI= /KONTO=`, `docs/handbuch/admin-installer-passwort.md`, `docs/betrieb.md`; fehlt nur noch im Datenblatt-Text, ein Verteilprogramm mit Signaturpflicht lehnt die unsignierten Installer ab); Umfang und Skalierung; Windows Server und Terminalserver; Support- und Sicherheitskontakt. Dieses Dokument ist ein internes Arbeitspapier für die Website; Belegtabellen und interne Hinweise gehören nicht in den Kundentext. „Ohne Server“ in 2.2 ist zu präzisieren: Verwaltungsrechner liefern Updates aus (TCP 51506), ein zentraler Server des Anbieters oder Kunden ist trotzdem nicht nötig. Die Einschränkungen aus 2.12 gehören in der Veröffentlichung nach vorn.
12. **Nicht versprochen:** signierte Alarme und Quittungen, Sperren durch den Anbieter, Verschlüsselung und die Lizenzsperre nach Frist (#353) kommen im Datenblatt 1.0 nicht vor.

## 5. Fundstellen (Übersicht)

- `docs/release-notes/1.0.0.md` (Entwurf der Versionshinweise)
- `docs/handbuch/admin-updates.md`, `admin-pcs-zulassen.md`, `admin-installer-passwort.md`, `admin-migration-1-0.md`, `admin-schluesselverlust.md`, `nutzer-update-hinweis.md`
- `docs/betrieb.md`, `docs/architektur.md`, `docs/STATUS.md`
- `docs/wissen/signierte-konfiguration.md`, `update-verteilung.md`, `update-dienst.md`, `pruefwoerter-liste.md`
- `src/HaelpMi.Core/Models/AppConstants.cs`, `src/HaelpMi.Agent/UpdateDistributionHost.cs`, `installer/HaelpMiCommon.iss.inc`, `installer/HaelpMiGemeinsam.iss.inc`, `installer/HaelpMiDeinstallation.iss.inc`
