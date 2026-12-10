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

Die Generalprobe zeigt, dass ein Kunde ohne Handgriff an B und C von 0.46.1 über 1.0.0 auf 1.0.1 kommt. Sie läuft auf den
Handtest-VMs und ist die Vorstufe zur Abnahme durch den Repo-Owner. Die Vorbereitung macht die Entwicklung; die Abnahme (letzter
Abschnitt) ist der einzige Teil, der beim Repo-Owner liegt.

Vorbedingung: Das echte Update-Paket 1.0.1 ist mit dem **echten** Anbieter-Schlüssel signiert (Platzhalter ersetzt, Release-Gate
grün, `docs/wissen/anbieter-schluessel.md`) und die Test-Installer sind **keine** Test-Installer (Kanal Produktiv).

## Umgebung

| Gerät | VM | Rolle | Zugang |
|---|---|---|---|
| A | 9110 | Admin | SSH `hmadmin`, Desktop über die PVE-Konsole |
| B | 9111 | User | wie A |
| C | 9112 | User | wie A; zusätzlich ein zweites Windows-Konto für „Zwei Sitzungen“ (vorher anlegen) |

- SSH-Shell auf den VMs ist PowerShell 7. Dateien **nur mit `scp -O`** übertragen und immer SHA-256 auf beiden Seiten vergleichen
  (`Get-FileHash` bzw. `sha256sum`); der Standardmodus kürzt große Dateien still auf 200 KiB. Pfade in PowerShell einzeln mit
  `-LiteralPath` angeben.
- Vor der Generalprobe alle drei VMs auf den Snapshot `clean-base` zurücksetzen, Uhrzeit synchron, Netz ohne Internetzugang für den
  Dienst-Start (so wie beim Kunden im Verwaltungsnetz).
- Eine Generalprobe zur Zeit; Handtest-VMs gehören nicht zum E2E-Workflow.

## Vorbereitung (selbst, nichts an den Repo-Owner delegieren)

1. Installer bauen: 0.46.1 (Kundenstand, Admin und User), 1.0.0 (Admin und User) und das Update-Paket 1.0.1 (Manifest, Datei) mit dem
   Install-Creator. Dieselbe Kundengruppe und derselbe Lizenzschlüssel für alle Stände (sonst ist es kein Update derselben Installation).
2. Auf jede VM kopieren: `scp -O <datei> hmadmin@<vm>:C:/Users/hmadmin/Downloads/`, Hash vergleichen und im Protokoll notieren.
3. Lizenz für mindestens 5 Geräte einspielen. Profile wie im Handtest 0.48.21: P1 A → B und C (Schwelle 2), P2 A → B (Schwelle 1).

## Ablauf

Zeiten (Uhr) und Ergebnis je Schritt in die Protokollvorlage eintragen. „Handgriff“ ist jede Bedienung an B oder C außer dem Schließen
von Alarm-Fenstern und dem Bestätigen des Update-Hinweises („Später“ darf einmal gewählt werden, um den Hinweis zu prüfen).

| # | Schritt | Gerät | Erwartung |
|---|---|---|---|
| 1 | 0.46.1 installieren (Admin-Installer auf A, User-Installer auf B und C), Profile anlegen, Alarm A → B, C | A, B, C | Alarme gehen, Schließen nach Schwelle |
| 2 | Admin zuerst: Admin-Installer 1.0.0 über 0.46.1 auf A (Konto des Dashboards bestätigen, Installer-Passwort) | A | Dashboard öffnet, Gruppen und Profile vollständig, Alarm A → B, C geht (B, C noch 0.46.1) |
| 3 | A: Erstbestätigung der Einstellungen, „Alle zulassen“ nur für B und C (Prüfwörter vergleichen, falls nötig) | A | B und C stehen als zugelassen im Reiter „Geräte / Lizenz“ |
| 4 | User-Installer 1.0.0 auf B und C ausführen (das ist die letzte Handlung an B und C) | B, C | keine Raum-Abfrage, keine Firewall-Abfrage; Agent und Dienst `HaelpMiUpdateService` vorhanden |
| 5 | Alarm A → B, C in jedem Zwischenstand (nach Schritt 2, nach B, nach C) | A, B, C | geht |
| 6 | **Ab hier keine Bedienung mehr an B und C.** A: Update 1.0.1 einlesen, „Nur diesen PC aktualisieren“ | A | A aktualisiert, Selbsttest ok, Dashboard öffnet |
| 7 | A: „Für alle PCs freigeben“ | A | Erste Welle ein PC, danach weitere; Reiter „Updates“ zeigt Stand je PC |
| 8 | Warten, bis B und C 1.0.1 melden (Zeit notieren) | A | beide „aktuell“, keine Fehlermeldung |
| 9 | Alarm A → B, C, B → A (Profil P4), C → A | A, B, C | alle Richtungen gehen, Konfiguration unverändert (Version, Raum, Lizenz, Geräte-ID) |
| 10 | Dateiversion `HaelpMi.Agent.exe` und `HaelpMi.UpdateService.exe` auf allen drei prüfen; genau ein Agent je Sitzung | A, B, C | 1.0.1 |
| 11 | Audit-Log und Betriebs-Log auf A, B, C sichten (Ablageort: `docs/betrieb.md`, Abschnitt „Logs“) | A, B, C | keine FEHLER-Einträge außer erwarteten; Ergebnis des Selbsttests steht |

Erfolg: Schritte 6 bis 10 ohne Handgriff an B und C. Ein Handgriff macht die Generalprobe ungültig; Ursache beheben und von Schritt 1
neu beginnen (VM zurücksetzen).

## Zusatzläufe

- **C aus bei der Freigabe:** C vor Schritt 7 herunterfahren (nicht ausschalten per Schalter, ACPI), nach Schritt 8 für A und B
  wieder starten und anmelden. Erwartung: C aktualisiert sich nach der Anmeldung selbst.
- **Zwei Sitzungen** (V3 der Lückenanalyse, nicht automatisierbar): Auf C zusätzlich zu `hmadmin` das zweite Konto
  anmelden, dann „Benutzer wechseln“, die erste Sitzung bleibt getrennt. Update 1.0.1 verteilen. Erwartung: In **beiden** Sitzungen
  läuft danach `HaelpMi.Agent.exe` (`tasklist /v` bzw. Task-Manager → Benutzer), Alarm erreicht die aktive Sitzung; in der
  getrennten Sitzung zeigt sich nach dem Zurückwechseln kein zweiter Agent.
- **Rückweg:** defektes, echt signiertes 1.0.2-Testpaket nur auf A freigeben. Erwartung: Selbsttest schlägt fehl, Rückweg auf 1.0.1,
  Meldung im Dashboard auf A, Registry-Eintrag der Version wieder 1.0.1, Journal abgeschlossen. Danach A hart ausschalten (PVE „Stop“)
  mitten im Update, einschalten: nach dem Start läuft 1.0.1 oder 1.0.2 vollständig, nie ein Mischstand.
- **Deinstallation nach Auto-Update:** auf B über das Startmenü „HälpMi entfernen“ mit „Daten entfernen“. Erwartung: Programmordner,
  `%ProgramData%\HaelpMi`, Autostart-Aufgabe, Dienst `HaelpMiUpdateService`, `Programme\HaelpMi-Update` und
  Agent-Prozess sind weg.

## Protokollvorlage

Kopieren nach `docs/generalprobe/generalprobe-<Datum>.md`, ausfüllen, im PR verlinken.

```markdown
# Generalprobe <Datum> (Stand <Commit>)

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

Zusatzläufe: C aus ☐ · Zwei Sitzungen ☐ · Rückweg ☐ · Stromausfall ☐ · Deinstallation ☐

Funde (Issue-Nummer oder „Vorschlag“): …
Anhänge: agent.log, audit.log, Betriebs-Log des Update-Dienstes je Gerät.
```

## Abnahme durch den Repo-Owner

Der Repo-Owner führt nur die Abnahme aus: Er sieht das ausgefüllte Protokoll durch, wiederholt auf A einen Alarm in alle Richtungen,
öffnet im Dashboard den Reiter „Updates“ und gibt die Abnahme im Ticket #325 frei. Alles andere (Installer bauen, Dateien kopieren,
VMs zurücksetzen, Protokoll füllen) ist erledigt, bevor er beginnt.
