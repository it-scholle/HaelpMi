# AP 8 (#325): Lückenanalyse E2E gegen Testplan Abschnitt E

Stand: 2026-12-14, `develop` v0.48.53 (Endstand AP 8; Spalte „Stand“ der Tabelle „Soll gegen Ist“ ist der Fall→Status-Endstand, der Abschnitt „Umsetzungsstand“ unten nennt die Einzelheiten). Quelle der Sollfälle: `docs/plan/sicherheit-update-1.0.md`, Abschnitt E „Testplan“
(E2E wie beim Kunden). Quelle des Ist-Stands: `tests/HaelpMi.E2E.Tests` und `docs/wissen/test-strategie.md`, Abschnitt H.
Fälle mit AP 10 (Alarm-Angriffe, Latenzvergleich) sind nicht Teil von AP 8.

## Vergebene Nummern

| Nr. | Inhalt | Stand |
|---|---|---|
| T41, T42 | Schlüssel und Ausweise, Migration vom Kundenstand | vorhanden |
| T43, T44 | Angriffstests signierte Konfiguration (Abschnitt H) | gebaut |
| T45, T46 | FlaUI-Fenster Zulassen/Sperren | reserviert für #355 |
| T47 | Zulassung (Erstbestätigung, „Alle zulassen“) | vorhanden |
| T48 | Reiter „Updates“ | vorhanden |
| T49 ff. | neu in AP 8, siehe unten | T49 bis T54, T56, T58 bis T60, T62 bis T64 gebaut; T55 und T61 Handtest |

## Soll gegen Ist

| Fall laut Testplan | Stand | Nr. | Bemerkung |
|---|---|---|---|
| Migration 0.46.1 → 1.0, Admin zuerst, Alarm in jedem Zwischenstand | ja | T42 | Konfiguration „knapp unter 8 KiB“ fehlt noch (T42 nutzt eine kleine Konfiguration); Ergänzung in T42 |
| Auto-Update 1.0.0 → 1.0.1, nur A bedient | gebaut | T49 | braucht Update-Paket im E2E (Voraussetzung V1) |
| C ist bei der Freigabe aus | gebaut | T50 | Variante von T49 |
| Neuer PC mit User-Installer 1.0.0 in Umgebung auf 1.0.1 | nein | T51 | |
| Schlüsselwechsel über Brückenversion, C aus | gebaut | T52 | braucht zwei Anbieter-Schlüssel im Test-Build (V1) |
| Defektes, echt signiertes Paket → Rückweg | gebaut | T53 | umfasst „Rückweg mit Registry-Eintrag, Journal und Neustart“ (Akzeptanz #325) |
| Rückweg nach Sprung über mehrere Versionen, Konfigänderung während der Verteilung | nein | T54 | |
| Stromausfall (VM hart aus) während der Installation | Handtest | T55 | braucht Hart-Aus der VM aus dem Lauf (V2) |
| Alarm während der Verteilung; zwei Sitzungen, eine getrennt | gebaut (Zwei Sitzungen: Handtest) | T56 | Alarm-Teil automatisierbar; zwei Windows-Sitzungen siehe V3 |
| Deinstallation nach Auto-Update mit laufendem Agent | gebaut (als T64) | T57 | T27/T32 decken nur die Deinstallation nach Handinstallation ab |
| Angriff: gefälschtes Update (fremd signiert, verändert, ohne Freigabe) mit Gegenprobe | gebaut | T58 | Unit-Tests der Prüfkette gibt es, E2E nicht |
| Angriff: Downgrade, gleiche Version, umbenannte Altversion mit Gegenprobe | nein | T59 | |
| Angriff: gefälschte Konfiguration und Deaktivierung durch B | gebaut | T43 | Beschreibung in Abschnitt H vorhanden |
| Angriff: Replay alter Konfiguration (Platte, Neustart) | gebaut | T44 | Beschreibung in Abschnitt H vorhanden; „frisch installierter PC“ bleibt in T44 |
| Angriff: Replay alter Freigabe, auch an frischen PC | nein | T60 | |
| Angriff: gesperrter Admin gibt Update frei | Handtest | T61 | braucht zweiten Admin und Sperre (V4) |
| Angriff: Datenordner durch Junction ersetzt, vor Update und vor Rückweg | nein | T62 | |
| Angriff: lokaler Nutzer spricht den Dienst direkt an, auch über das Netz | nein | T63 | |
| Alarm gefälscht/Quittung/Replay, Latenz signiert | – | – | AP 10, nicht in AP 8 |

Dazu aus der Akzeptanz von #325: zwei angemeldete Nutzer, einer getrennt („Benutzer wechseln“), Agent läuft nach dem
Update in beiden Sitzungen: nur im Handtest (V3).

## Voraussetzungen, die nicht im Test selbst liegen

- V1 Anbieter-Schlüssel: Im Repo stehen Platzhalter (`EingebauteAnbieterSchluessel.IstPlatzhalter = true`). Ein echt signiertes
  1.0.1-Paket kann kein E2E-Build prüfen, solange kein vertrauter Schlüssel eingebaut ist. Nötig ist ein Test-Anbieterschlüssel
  (wegwerfbar, nur im CI-Geheimnis), der **nur** in Test-Installern (`IsTestInstaller`, Kanal `Test`) als vertraut gilt, plus ein
  zweiter für den Schlüsselwechsel (T52). Das ändert das Vertrauensmodell und braucht die Freigabe des Auftraggebers.
- V2 Hart-Aus der VM: `ci/e2e/pve-lib.sh` kann zurücksetzen; ein Hart-Aus mitten im Lauf müsste der Orchestrator auf Zuruf des Tests
  ausführen (Rendezvous-Relay). Machbar, aber ein neuer Kanal zwischen Test und Orchestrator.
- V3 Zwei Sitzungen auf Windows 11: „Benutzer wechseln“ mit zweitem Konto ist per FlaUI nicht zuverlässig automatisierbar.
  Vorschlag: Handtest-Punkt.
- V4 Zweiter Admin-PC für T61: Die Umgebung hat nur A als Admin; T61 könnte B per Admin-Setup (Weg wie T38) zum zweiten Admin machen und
  ihn danach sperren.
- Flakes (nicht in AP 8 beheben): #357 (Installer-Lebenszyklus), #352 (Dienststart 1053, VM C immer): T49 ff. müssen einen
  Dienst-Startfehler von einem Produktfehler unterscheidbar melden. T42 legt für 0.46.1 eine Firewall-Freigabe an (Altstand).
- E2E-Vertrauensmodell (AP 4, T47): Neue Fälle laufen nach T47 (Priorität > 54); Testprofile signiert A mit dem echten Admin-Schlüssel.
  Frisch installierte PCs (T51) brauchen eine erneute Zulassung (Weg wie T47, „Alle zulassen“).

## Reihenfolge der Umsetzung

1. T43, T44 (kein Update-Paket nötig, nur A und B) und Ergänzung von T42 um die große Konfiguration.
2. Nach Freigabe von V1: Paketbau im Workflow (1.0.0, 1.0.1, defekt, Brücke) und T49, T50, T51, T53, T57, T58, T59.
3. T52, T54, T55, T60, T61, T62, T63 danach.
4. Generalprobe und Handtest-Anleitung (Schritt 3) unabhängig davon.

## Umsetzungsstand (Stand 2026-12-10, `develop` v0.48.39)

V1 ist freigegeben und umgesetzt: Test-Anbieterschlüssel nur für Test-Installer, Wegwerf-Paare pro Lauf im Workflow, kein Secret
(Entscheidung `docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`, Test `TestAnbieterSchluesselTests`). Abweichung von der
Nummerierung oben: Die Deinstallation nach Auto-Update heißt **T64**, weil T57 durch #347 vergeben ist. Pakete: gut (T49), defekt (T53),
defekt2 (T62), sprung (T54), fremd (T58), bruecke und nachbruecke (T52), alt (T59).

| Nr. | Stand | Bemerkung |
|---|---|---|
| T49 bis T54 | gebaut, Lauf in PR #358 | T49 über die Fenster, T50 bis T54 über die Schnittstelle des Dashboards (siehe Produktbefund) |
| T55 | Handtest (Endstand, Anleitung in `docs/handbuch/entwickler-generalprobe-1.0.md`) | V2: Ein Hart-Aus mitten im Lauf kappt den Runner auf der VM; ein Rendezvous-Relay reicht dafür nicht, die VM müsste von außen geführt werden (neuer Kanal zwischen Test und PVE). Vorschlag: eigener Auftrag oder Handtest „Stromausfall“ |
| T56 echter Fall | gebaut, Lauf in PR #358 | Alarmfenster auf B ist bei der Freigabe offen; der Zwei-Sitzungen-Teil bleibt Handtest (V3). Der Stellvertreter (Priorität 95) bleibt |
| T58, T59, T60, T63 | gebaut, Lauf in PR #358 | Prüfung am Agent und am Dienst, Grund im Audit-Protokoll des Dienstes. T60 „an einen frisch installierten PC“ nur als Unit-Test des Aktualitätsnachweises |
| T61 | Handtest (Endstand, Anleitung in `docs/handbuch/entwickler-generalprobe-1.0.md`) | V4: Die Sperre signiert die Kundenwurzel; ihr geheimer Teil liegt nur in Vaultwarden, nicht im CI. Ein zweiter Admin-PC wäre mit dem Weg von T38 machbar |
| T62 | gebaut, Lauf in PR #358 | Junctions im Datenordner der Nutzer vor Update und Rückweg (Paket „defekt2“, Sprung über eine Version) |
| T64 | gebaut, Lauf in PR #358 | Teil von T37 auf C |

Reihenfolge im Lauf (A): T49 (190), T58, T59, T63, T53, T62, T60, T54 (197), T52, T51, danach T37 (299; vorher 167, das mit C als
Gegenstelle von T49 nicht zusammenging). C ist seit T19 still; T49 startet seinen Agent.

### Produktbefund (nicht Teil von #325)

Nach „Für alle PCs freigeben“ zeigt der Reiter „Updates“ dauerhaft „Verteilung anhalten“ (`UpdateAreaService.ChooseTask`: Freigabe für
alle, nicht angehalten, ergibt die Aufgabe „Running“). Neue Update-Dateien einlesen geht danach im Dashboard nicht mehr; auch nach dem
Anhalten zeigt die Aufgabe nur „Für alle PCs freigeben“ für dieselbe Version. Einlesen geht nur nach einem eigenen Fehlschlag. Ein zweites
Release im Kundenweg ist damit nicht erreichbar. T50 ff. nehmen darum dieselben Aktionen über `UpdateAreaClient` (Schnittstelle zwischen
Dashboard und Agent); nur T49 geht über die Fenster.
