---
id: entwickler-generalprobe-1-0
titel: Generalprobe und Handtest 1.0 (Update-Kette 0.46.1 → 1.0.0 → 1.0.1)
kapitel: Entwicklung
reihenfolge: 22
zielgruppe: entwickler
ab_version: 0.48.35
schlagworte: [test, release, generalprobe, handtest, update, 1.0]
siehe_auch: [handtest-0-48-0, entwickler-alpha-testplan, admin-updates]
---

# Generalprobe und Handtest 1.0

**Wer nutzt das wofür?** Dieses Dokument ist für Entwickler und Testverantwortliche, die die Kette zum Release 1.0 durchspielen und abnehmen (Handtest und Generalprobe). Es ist keine Anleitung für den Betrieb beim Kunden; das steht im Handbuch für Administratoren (`admin-updates`). Mitarbeiter, die beim Handtest mitmachen, lesen nur „Probe für Mitarbeiter“ weiter unten. Begriffe: *Generalprobe* = automatisierter Lauf auf den E2E-VMs; *Handtest* = derselbe Ablauf von Hand auf eigenen VMs; *Brückenversion* = Zwischenversion, über die ein altes Gerät erst laufen muss; *Welle* = die PCs, die gleichzeitig ein Update holen; *Selbsttest* = Prüfung des Update-Dienstes nach der Installation, bei Fehlern Rückweg auf die alte Version; *V1 bis V4 und T-Nummern* = Vorschläge und Testfälle in `docs/plan/ap8-e2e-luckenanalyse.md` und `docs/wissen/test-strategie.md`.

Dieselbe Kette (0.46.1 → 1.0.0 → 1.0.1) wird zweimal durchgespielt, auf getrennten VMs:

| Lauf | Wer | VMs | Zweck |
|---|---|---|---|
| Generalprobe | automatisiert (`generalprobe.yml`: Stufe 1 und der volle E2E-Lauf) | E2E-VMs 9101 (A, Admin), 9102 (B, User), 9103 (C, User) auf pve-nzxt, Gruppe `e2e`, Zuordnung in `ci/e2e/geraete.json` | Beweis, dass ein Kunde ohne Handgriff an B und C von 0.46.1 über 1.0.0 auf 1.0.1 kommt |
| Handtest | von Hand, mit Protokoll | Handtest-VMs 9110 (Admin), 9111 (User), 9112 (User); gehören nicht zum E2E-Workflow | Vorstufe zur Abnahme durch den Repo-Owner; prüft, was die Automatik nicht sieht (zwei Windows-Sitzungen, Bedienung am Bildschirm) |

In den Schritten unten heißen die Geräte A (Admin), B und C (User); im Handtest sind das 9110, 9111 und 9112, in der Generalprobe 9101,
9102 und 9103. Die Vorbereitung macht die Entwicklung selbst (siehe „Vorbereitung“); die Abnahme (letzter Abschnitt) ist der einzige Teil, der beim Repo-Owner liegt.

Vorbedingung: Das echte Update-Paket 1.0.1 ist mit dem **echten** Anbieter-Schlüssel signiert (Platzhalter ersetzt, Release-Gate
grün, `docs/wissen/anbieter-schluessel.md`) und die Installer für den Handtest sind normale Kunden-Installer und keine Test-Variante (Kanal Produktiv). Das gilt für den
Handtest; die Generalprobe läuft mit dem Test-Anbieterschlüssel (V1), der nur in Test-Installern vertraut wird.

## Umgebung (Handtest)

| Gerät | VM | Rolle | Zugang |
|---|---|---|---|
| A | 9110 | Admin | SSH `hmadmin`, Desktop über die PVE-Konsole |
| B | 9111 | User | wie A |
| C | 9112 | User | wie A; zusätzlich ein zweites Windows-Konto für „Zwei Sitzungen“ (vorher anlegen) |

- SSH-Shell auf den VMs ist PowerShell 7. Dateien **nur mit `scp -O`** übertragen und immer SHA-256 auf beiden Seiten vergleichen
  (`Get-FileHash` bzw. `sha256sum`); der Standardmodus kürzt große Dateien still auf 200 KiB. Pfade in PowerShell einzeln mit
  `-LiteralPath` angeben.
- Vor dem Handtest alle drei VMs auf den Snapshot `clean-base` zurücksetzen, Uhrzeit synchron, Netz ohne Internetzugang für den
  Dienst-Start (so wie beim Kunden im Verwaltungsnetz).
- Ein Handtest zur Zeit; die Handtest-VMs gehören nicht zum E2E-Workflow, die E2E-VMs nicht zum Handtest.

## Vorbereitung (selbst, nichts an den Repo-Owner delegieren)

1. Installer bauen: 0.46.1 (Kundenstand, Admin und User), 1.0.0 (Admin und User) und das Update-Paket 1.0.1 (Manifest, Datei) mit dem
   Install-Creator. Dieselbe Kundengruppe und derselbe Lizenzschlüssel für alle Stände (sonst ist es kein Update derselben Installation).
2. Auf jede VM kopieren: `scp -O <datei> hmadmin@<vm>:C:/Users/hmadmin/Downloads/`, Hash vergleichen und im Protokoll notieren.
3. Lizenz für mindestens 5 Geräte einspielen. Profile wie im Handtest 0.48.21: P1 A → B und C (Schwelle 2), P2 A → B (Schwelle 1); zusätzlich P4 für Schritt 9 (Auslöser B und C, Empfänger A, Anlage wie dort in Abschnitt 4).

## Ablauf

Zeiten (Uhr) und Ergebnis je Schritt in die Protokollvorlage eintragen. „Handgriff“ ist jede Bedienung an B oder C außer dem Schließen
von Alarm-Fenstern und dem Bestätigen des Update-Hinweises („Später“ darf einmal gewählt werden, um den Hinweis zu prüfen).

| # | Schritt | Gerät | Erwartung |
|---|---|---|---|
| 1 | 0.46.1 installieren (Admin-Installer auf A, User-Installer auf B und C), Profile anlegen, Alarm A → B, C | A, B, C | Alarme gehen, Schließen nach Schwelle |
| 2 | Admin zuerst: Admin-Installer 1.0.0 über 0.46.1 auf A (Konto des Dashboards bestätigen, Installer-Passwort) | A | Dashboard öffnet, Gruppen und Profile vollständig, Alarm A → B, C geht (B, C noch 0.46.1) |
| 3 | A: „Alle angezeigten verifizieren“ nur für B und C (die Prüfwörter am Gerät und im Dashboard müssen übereinstimmen, wenn das Dashboard sie zur Bestätigung anzeigt) | A | B und C stehen als verifiziert im Reiter „Geräte / Updates“ |
| 4 | User-Installer 1.0.0 auf B und C ausführen (das ist die letzte Handlung an B und C) | B, C | keine Raum-Abfrage, keine Firewall-Abfrage; Agent und Dienst `HaelpMiUpdateService` vorhanden |
| 5 | Alarm A → B, C in jedem Zwischenstand (nach Schritt 2, nach B, nach C) | A, B, C | geht |
| 6 | **Ab hier keine Bedienung mehr an B und C, außer dem Hinweis „HälpMi wird aktualisiert“ (Schritt 8).** A: Update 1.0.1 einlesen, „Nur diesen PC aktualisieren“ | A | A aktualisiert, Selbsttest ok, Dashboard öffnet |
| 7 | A: „Für alle PCs freigeben“ | A | Erste Welle ein PC, danach weitere; Reiter „Geräte / Updates“ zeigt Stand je PC |
| 8 | Warten, bis B und C 1.0.1 melden (Zeit notieren). Auf B und C erscheint vorher der Hinweis „HälpMi wird aktualisiert“; „Jetzt aktualisieren“ ist die einzige erlaubte Bedienung (ohne Klick wartet der PC; erst nach dreimal „In 1 Stunde erinnern“ beginnt das Update von selbst) | A, B, C | beide „aktuell“, keine Fehlermeldung |
| 9 | Alarm A → B, C, B → A (Profil P4), C → A | A, B, C | alle Richtungen gehen, Konfiguration unverändert (Version, Raum, Lizenz, Geräte-ID) |
| 10 | Dateiversion `HaelpMi.Agent.exe` und `HaelpMi.UpdateService.exe` auf allen drei prüfen; genau ein Agent je Sitzung | A, B, C | 1.0.1 |
| 11 | Audit-Log und Betriebs-Log auf A, B, C sichten (Ablageort: `docs/betrieb.md`, Abschnitt „Logs“) | A, B, C | keine FEHLER-Einträge außer erwarteten; Ergebnis des Selbsttests steht |

Erfolg: Schritte 6 bis 10 ohne Handgriff an B und C außer dem Klick auf den Hinweis. Jeder andere Handgriff macht den Handtest ungültig (ausgenommen sind die Zusatzläufe unten, die den Hinweis oder die VM gezielt anfassen und getrennt protokolliert werden); Ursache beheben und von Schritt 1
neu beginnen (VM zurücksetzen).

## Probe für Mitarbeiter

Für Mitarbeiter, die an B oder C sitzen. Das ist eine Übung, **kein echter Notfall**; im Notfall gilt wie immer 110 oder 112 (siehe `nutzer-kurzanleitung`).

1. Der Tester sagt Ihnen vorher, ob Sie **auslösen** oder **warten**. Zum Auslösen nutzen Sie Ihr Tastenkürzel (nachsehen: `nutzer-kurzanleitung`, „Vorab: Ihr Tastenkürzel nachsehen“).
2. Kommt ein Alarm, sehen Sie ein rotes Fenster mit Raum und hören einen Signalton. Klicken Sie **„Bin unterwegs“**, danach bei Bedarf **„Schließen“**.
3. Erscheint **„HälpMi wird aktualisiert“**, klicken Sie **„Jetzt aktualisieren“** und warten Sie; das dauert einige Minuten und der PC bleibt dabei bedienbar. Nichts anderes anfassen, den PC nicht neu starten.
4. Sperren oder Neustarten Sie den PC nur, wenn der Tester es ausdrücklich verlangt (z. B. Win+L zum Sperren, Win+L und Anmelden zum Entsperren); schreiben Sie dann auf, ob Ton und Fenster kamen.
5. Kommt nichts oder erscheint eine Meldung: Wortlaut abschreiben oder Foto machen und dem Tester sagen. Weitere Hilfe: Tabelle „Sie sehen / Das tun Sie“ in der Kurzanleitung.

Dauer: etwa 30 Minuten; fertig sind Sie, wenn der Tester es sagt. Rückmeldung an den Tester: Uhrzeit, Fenster ja/nein, Ton ja/nein, Wortlaut einer Meldung.

## Automatisierte Generalprobe

`.github/workflows/generalprobe.yml` (nur `workflow_dispatch`; GitHub erlaubt den Start erst, wenn die Datei im Default-Branch `develop` liegt, deshalb wird die erste Generalprobe nach dem Merge von #358 gestartet und ihr Lauf-Protokoll danach im Ticket nachgetragen) führt die Kette auf den E2E-VMs aus:

| Stufe | Inhalt | Stand |
|---|---|---|
| 1 | 0.46.1 → 1.0.0, Admin zuerst, Alarm in jedem Zwischenstand: startet `e2e.yml` mit `Bereich=Migration` auf `a,b` (T42) | gebaut |
| 2 und 3 | Der volle E2E-Lauf auf `a,b,c` (derselbe Workflow, dieselben VMs): Pakete werden im Build gebaut und mit Wegwerf-Anbieterschlüsseln signiert; Auto-Update ohne Handgriff an B und C (T49), C aus (T50), neuer PC (T51), Brückenversion (T52), Rückweg (T53), Sprung und Konfigänderung (T54), Alarm während der Verteilung (T56), Angriffe (T58 bis T60, T62, T63), Deinstallation nach Auto-Update (T64). Die Fälle stehen in `docs/wissen/test-strategie.md`, Abschnitt H | gebaut |
| – | Stromausfall (T55), gesperrter Admin (T61) | nicht automatisiert, Handtest (Abschnitt „Zusatzläufe“) |

Die Zwei-Sitzungen-Prüfung bleibt Handtest (V3).

## Zusatzläufe (Handtest)

- **C aus bei der Freigabe:** C vor Schritt 7 herunterfahren (nicht ausschalten per Schalter, ACPI), nach Schritt 8 für A und B
  wieder starten und anmelden. Erwartung: C aktualisiert sich nach der Anmeldung selbst.
- **Zwei Sitzungen** (V3 der Lückenanalyse, nicht automatisierbar): Auf C zusätzlich zu `hmadmin` das zweite Konto
  anmelden, dann „Benutzer wechseln“, die erste Sitzung bleibt getrennt. Update 1.0.1 verteilen. Erwartung: In **beiden** Sitzungen
  läuft danach `HaelpMi.Agent.exe` (`tasklist /v` bzw. Task-Manager → Benutzer), Alarm erreicht die aktive Sitzung; in der
  getrennten Sitzung zeigt sich nach dem Zurückwechseln kein zweiter Agent.
- **Rückweg, Stromausfall (T55):** defektes, echt signiertes 1.0.2-Testpaket nur auf A freigeben. Erwartung: Selbsttest schlägt fehl, Rückweg auf 1.0.1,
  Meldung im Dashboard auf A, Registry-Eintrag der Version wieder 1.0.1, Journal abgeschlossen. Danach A hart ausschalten (PVE „Stop“)
  mitten im Update, einschalten: nach dem Start läuft 1.0.1 oder 1.0.2 vollständig, nie ein Mischstand.
- **Gesperrter Admin (T61):** zweiten Admin-PC einrichten (Admin-Setup auf B), per Sicherheitsliste sperren, dann von ihm ein Update freigeben. Erwartung: A, B und C nehmen die Freigabe nicht an, Meldung im Reiter „Geräte / Updates“.
- **Zusatzknopf „Update-Dateien einlesen“ (#370):** Im Reiter „Geräte / Updates“ des Dashboards auf A nach einer Freigabe „Update-Dateien einlesen“ drücken und
  eine neuere Version (1.0.2) wählen. Erwartung (Mockup `docs/wissen/mockup-updates.md`): Die neuere Version wird jederzeit eingelesen, auch wenn die Verteilung der alten noch läuft oder fertig ist.
- **Alarm auf gesperrtem PC (Win+L), ungetestet:** Auf B mit Win+L sperren, auf A einen Alarm auslösen. Erwartung: Alarmton und Popup kommen an, sobald
  der PC entsperrt wird oder, soweit Windows es zulässt, schon auf dem Sperrbildschirm; Befund im Protokoll festhalten (nicht automatisiert, bisher nie geprüft).
- **Zwei Windows-Sitzungen, eine getrennt:** siehe „Zwei Sitzungen“ oben; zusätzlich Alarm auslösen, während die zweite Sitzung getrennt ist.
- **Neustart oder Stromausfall während des Updates:** Auf B während der Installation von 1.0.1 (Fortschritt im Update-Fenster sichtbar) den PC neu starten
  bzw. per PVE „Stop“ hart ausschalten. Erwartung: nach dem Start entweder 1.0.0 vollständig oder 1.0.1 vollständig, nie ein Mischstand; der Dienst setzt das
  unterbrochene Update fort oder macht es rückgängig.
- **Hinweis „Jetzt aktualisieren“ ignorieren (#382, offene Frage):** Auf B den Update-Hinweis weder bedienen noch schließen, in einem zweiten Durchgang mit X schließen.
  Beobachten und im Protokoll festhalten: Bleibt B unbegrenzt auf dem alten Stand? Erscheint der Hinweis nach dem Schließen wieder? Zeigt das Dashboard „wartet auf Nutzer“?
  Der Soll-Zustand ist in #382 noch nicht entschieden; der Alarmbetrieb darf in keinem Fall gestört sein.
- **Admin-Update mitten im Alarm (#393, bekannte Lücke):** Auf A einen Alarm auslösen und währenddessen „Nur diesen PC aktualisieren“ freigeben. Bekannt: Der Update-Helfer beendet
  alle Agents des PCs, auch mitten im Alarm (der PC kann 10 bis 40 Sekunden keinen Alarm auslösen, laufende Alarme enden). Im Protokoll festhalten, ob Dialog bzw. Handbuch davor warnen; kein Fehler der Generalprobe, solange #393 offen ist.
- **Deinstallation nach Auto-Update** (automatisiert in T64): auf B über das Startmenü „HälpMi entfernen“ mit „Daten entfernen“. Erwartung: Programmordner,
  `%ProgramData%\HaelpMi`, Autostart-Aufgabe, Dienst `HaelpMiUpdateService`, `Programme\HaelpMi-Update` und
  Agent-Prozess sind weg.

## Protokollvorlage

Kopieren nach `docs/generalprobe/handtest-<Datum>.md` (Protokolle der automatisierten Generalprobe liegen als Lauf-Artefakte im Workflow, die Lauf-URL steht im Ticket), ausfüllen, im PR verlinken.

```markdown
# Handtest 1.0 <Datum> (Stand <Commit>)

Durchgeführt von: …    Ergebnis: ✅ / ❌    Handgriffe an B und C ab Schritt 6: 0 / <Anzahl, wo>

| Datei | SHA-256 | Quelle |
|---|---|---|
| Admin-Setup 0.46.1 | | |
| User-Setup 0.46.1 | | |
| Admin-Setup 1.0.0 | | |
| User-Setup 1.0.0 | | |
| Update-Paket 1.0.1 (Manifest, Datei) | | |

| # | Uhrzeit | Gerät | Ergebnis ✅/❌ | Beobachtung (Meldungen im Wortlaut, Fundstelle im Log) |
|---|---|---|---|---|
| 1 | | | | |
| … | | | | |

Zusatzläufe: C aus ☐ · Zwei Sitzungen ☐ · Rückweg ☐ · Stromausfall ☐ · Gesperrter Admin ☐ · Update-Dateien einlesen ☐ · Win+L ☐ · Neustart im Update ☐ · Hinweis ignorieren ☐ · Admin-Update im Alarm ☐ · Deinstallation ☐

Funde (Issue-Nummer oder „Vorschlag“): …
Anhänge: agent.log, audit.log, Betriebs-Log des Update-Dienstes je Gerät.
```

## Abnahme durch den Repo-Owner

Der Repo-Owner führt nur die Abnahme aus: Er sieht das ausgefüllte Protokoll durch, wiederholt auf A einen Alarm in alle Richtungen,
öffnet im Dashboard den Reiter „Geräte / Updates“ und gibt die Abnahme im Ticket #325 frei. Alles andere (Installer bauen, Dateien kopieren,
VMs zurücksetzen, Protokoll füllen) ist erledigt, bevor er beginnt.
