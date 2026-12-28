# Status

Stand: 2026-12-28

## Aktueller Stand

- Release 1.0.0: Version, Versionshinweise, CHANGELOG und Handbuch stehen auf 1.0.0 (28.12.2026). Voller E2E a,b,c grün (111/111) auf dem Code-Stand `23eb82d`, https://github.com/it-scholle/HaelpMi/actions/runs/52181697271; Textliste am 27.12.2026 freigegeben. Offen: Release-PR `develop` → `main`, Tag `v1.0.0` und GitHub-Release (Freigabe Hannes). Ohne Nachweis im Repo: Handtest und Generalprobe 0.46.1 → 1.0.0 → 1.0.1 (#325), Übung zur Wiederherstellung des Reserveschlüssels, Rückweg auf 0.46.1. Test-PCs mit Handtest-Ständen 1.0.1 bis 1.0.6 nehmen den Installer 1.0.0 nicht an (Downgrade-Schutz): vorher deinstallieren.
- Admin-PC allein (#510, 0.48.79): Antwortet kein anderer Admin-PC, kann dieser PC nach dem ersten Versuch trotzdem einlesen, freigeben und verteilen; er fragt bei jedem Lebenszeichen eines Admin-PCs und alle 45 s nach, bis einer antwortet (Ausnahme von „kein Polling im Leerlauf“, Auftrag 27.12.2026). „Update-Dateien einlesen“ ist auch während des Abgleichs da. Keine neuen Texte. **Restrisiko, offen für Hannes:** Ein Stopp oder eine höhere Freigabe eines ausgeschalteten Admin-PCs ist unbekannt. Gibt der PC allein mit höherer Nummer frei, hebt das den Stopp auf; bei gleicher oder kleinerer Nummer lehnen Geräte, die den anderen Stand kennen, die Freigabe ab. Eine neue Epoche der Sicherheitsliste macht alte Freigaben ungültig. Offen: E2E-Fall „zweiter Admin-PC offline“; `Overview.SyncingAdmin` rät noch, einen weiteren Admin-PC einzuschalten.
- Ausgeschalteter Freigeber (#512, 0.48.80): Eine neue Freigabe nennt neben dem freigebenden PC jeden Admin-PC als Verteiler, dessen Admin-Ausweis dieser PC schon abgeholt hat (neue Anfrage `GetAdminPass` auf Port 51506, nur zwischen Admin-PCs) und dessen Geräteschlüssel im signierten Geräteverzeichnis steht, also verifiziert ist. User-PCs nie. Wirkt erst für Freigaben, die ein PC ab 0.48.80 ausstellt, wenn der andere Admin-PC auch schon 0.48.80 hat. Restrisiko: Ein zweiter Verteiler kennt einen Stopp des ausgeschalteten Freigebers eventuell nicht.
- Update-Verlauf am PC (0.48.80): War beim Start das Dashboard offen, öffnet es der Agent nach Erfolg oder Fehlschlag wieder (Reiter Geräte / Updates). Ein Fehlschlag zeigt auf jedem PC eine stehende Meldung mit Version, Zeit und Grund; höchstens eine. „Neue Version wird eingespielt“ steht mindestens 5 s, bevor der Dienst den Agent beendet; während der Installation selbst läuft kein Programm, das etwas zeigen könnte. Beenden und Neustart macht der Helfer der alten Version: Bei 0.48.78 oder 0.48.79 → 0.48.80 öffnet sich das Dashboard nur nach „Aktualisieren“ für diesen PC, und Fehlschläge meldet noch die alte Version. Offen: Knopf „Jetzt aktualisieren“ je Zeile (#442).
- **Platzhaltertexte 0.48.80, Freigabe durch Hannes:** `Toast.FailedDetails` („Version {0}, {1} Uhr. {2} Bitte melden Sie das. {3}“), `Toast.NoAnswer`, `Toast.RollbackFailed`, `State.PendingName`/`PendingHelp`, `State.OfflineName`/`OfflineHelp` (nennen, worauf der PC wartet und was zu tun ist; ersetzen die Zeilen „ausstehend“ und „wartet“ in der Tabelle unten). **Wortlaut freigegeben von Hannes 27.12.2026.**
- Zwischenschritt (#458, vor dem Update-Container aus #443): „Update einlesen“ verlangt nur eine Datei (`.exe` oder `.manifest`) und findet die Schwesterdatei im selben Ordner selbst; der Agent prüft unverändert beide Dateien. Fehlt die Schwesterdatei, nennt die Meldung ihren Namen. Entfällt mit #443.
- Release-Kandidat **0.48.21** (Owner-Entscheidung 32 in #204: zuerst 0.48.0, nach Handtest und
  Freigabe des Repo-Owners Umstellung auf 1.0.0, seit dem Beschluss vom 2026-12-07 erst nach #331; seit 0.48.0 kamen die Änderungen #254, #263, #267,
  #270, #275, die Kundenweg-Tests #259 und das 1.0-Paket mit #210, #269, #283, #285, #290, #295, #296,
  #302, #303, #304 und #305 hinzu). `CHANGELOG.md` Abschnitt „[0.48.21] –
  Release-Kandidat“, Versionshinweise `docs/release-notes/0.48.21.md`, Handtest
  `docs/handbuch/handtest-0.48.21.md`.
- Volle E2E-Suite (a,b,c) über das 1.0-Paket auf dem Sammel-Branch (PR #312): grün am
  2026-12-07, [47816454952](https://github.com/it-scholle/HaelpMi/actions/runs/47816454952), Produktstand wie
  v0.48.20 (v0.48.21 ändert nur Doku und Versionsnummer).
  Die Nachweise unten beziehen sich auf v0.47.40. `ci.yml` läuft nicht bei einem Push auf `develop` (#278).
- Nachweise (#204), alle auf `develop` v0.47.40 (`13acd97`):
  - DoD 1 (#136 weg, je 100 Zyklen, zwei Runden): T10
    [45908226232](https://github.com/it-scholle/HaelpMi/actions/runs/45908226232),
    [45925667421](https://github.com/it-scholle/HaelpMi/actions/runs/45925667421); T18
    [45915113014](https://github.com/it-scholle/HaelpMi/actions/runs/45915113014),
    [45932485136](https://github.com/it-scholle/HaelpMi/actions/runs/45932485136); T19
    [45920303984](https://github.com/it-scholle/HaelpMi/actions/runs/45920303984),
    [45937587078](https://github.com/it-scholle/HaelpMi/actions/runs/45937587078).
  - DoD 3 (volle E2E-Suite a,b,c zweimal grün):
    [45893361138](https://github.com/it-scholle/HaelpMi/actions/runs/45893361138),
    [45901072357](https://github.com/it-scholle/HaelpMi/actions/runs/45901072357).
  - DoD 4: CI (Build, Unit-Tests, gitleaks) grün, zuletzt auf dem RC-Stand (develop v0.47.40 plus
    Doku und Version 0.48.0): [45956263306](https://github.com/it-scholle/HaelpMi/actions/runs/45956263306).
- Entwicklung läuft auf `develop` (GitHub-Default) mit PATCH-Version und Tag pro Merge, Stand
  v0.48.38 (Release-Kandidat 0.48.21 plus InstallCreator mit Vaultwarden, #248, Plan für Auto-Update und Absicherung, #4, samt Machbarkeitsbericht, #317, stabilere Wartezeit in T17, #336, und die Arbeitspakete AP 1 bis AP 7 aus #331: Vertrauenskern, Kundenwurzel, Schlüssel und Ausweise, signierte Konfiguration, Anbieter-Signatur, Update-Dienst, Freigabe und Verteilung; Doku dazu #326). Milestone `v1.0` (geplant 08.01.2027). Alarmweg einschließlich
  Schließpfad (#136, #36), Empfangsbestätigung (#37, #182), Wiederholungstakt (#177), Erreichbarkeit
  beim Start (#73), Firewall (#150, #222), Erstinstallation (#229), Lizenz- und Sperrhinweise (#133,
  #179, #180, #181, #183), Betriebs-Log (#227, #214), „Kein Empfänger eingestellt!“ (#232) und
  sofort bedienbares Alarmfenster (#238) sind auf `develop` gemergt.
- `main` nimmt nur noch Releases auf und steht noch auf v0.16.5 (seither wurde kein Release nach
  `main` übernommen); `legacy/main-0.39.x` ist der alte,
  nicht mehr weiterentwickelte Stand (siehe `docs/entscheidungen/0001-neustart-auf-v0-16.md`).
- Programm-Updates laufen auf `develop` über den neuen Weg: stiller Update-Installer, Update-Dienst mit Selbsttest und Rückweg, Freigabe durch einen Admin-PC
  (`docs/architektur.md`, „Programm-Update“). Der frühere Swap-Ablauf ist nicht mehr vorgesehen; sein Code (`UpdateOrchestrator`, `SwapDirectoryMover`,
  `UpdatePackageDistributionService`, `UpdateLockoutStore`, `UpdatePackageVerifier`, `UpdateSeedImporter`, `UpdatePackageCacheStore`) liegt nur noch ungenutzt im Repo (Entfernen: siehe „Nächste Schritte“). Beim **Release-Kandidaten 0.48.21** gilt noch der manuelle Weg per Installer.
- Beschlossen am 2026-12-07: Auto-Update und signierte Konfiguration (#15) kommen in 1.0
  (`docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`, Abweichungen und Festlegungen der Umsetzung: `0013-umsetzung-1-0-abweichungen-vom-plan.md`, Plan `docs/plan/sicherheit-update-1.0.md`,
  Sammel-Ticket #331). **Umgesetzt (AP 1 bis 7 und Doku AP 9):** Vertrauenskern, Schlüssel und Ausweise, signierte Konfiguration mit Geräteverzeichnis, Anbieter-Signatur, Update-Dienst, Freigabe, Verteilung und Wellen; Handbuch,
  Betrieb, Architektur und Entwurf der Versionshinweise `docs/release-notes/1.0.0.md` (#326). **Noch offen für 1.0:** AP 8 (#325: E2E-Angriffsfälle, Generalprobe 0.46.1 → 1.0.0 → 1.0.1, Handtest), Bestätigung der Offline-Sicherung des Reserveschlüssels und Übung seiner Wiederherstellung (echte öffentliche Schlüssel sind seit 13.12.2026 eingetragen, #362),
  die Audit-Ereignisse aus `AGENTS.md` Teil B (Freigabe, Stopp, Installation, Rückweg, Sperre, abgelehnte Signatur) schreiben der Update-Dienst (`audit.log` mit Hash-Kette) und der Agent (Zeilen im bestehenden `audit.log`, weiter ohne Hash-Kette und Aufbewahrung, siehe „Bekannte Abweichungen“); Freigabe der Prüfwörter-Liste.
  Konfiguration, Gerätestatus, Abmeldung und Update-Freigabe prüfen die Ausweise; **Alarme, Quittungen, Rückmeldungen, Boot-Calls und Adressangaben noch nicht** (AP 10 und 11, 1.1), dort ist die Rolle eine Selbstauskunft des Geräts. **Sperren** kann der Anbieter noch nicht erstellen (AP 12, 1.1).
  Der Termin 08.01.2027 ist laut Plan damit nicht haltbar.
- Machbarkeit unter Windows geprüft (#317, AP 0): keine Grundannahme widerlegt, neun Planänderungen eingearbeitet,
  vier Punkte offen (in #320, #323 und #325). Bericht: `docs/plan/ap0-machbarkeit.md`.
- Vertrauenskern für Auto-Update und signierte Konfiguration (#318, AP 1): Umschlag, Ausweise, Rollen,
  Vertrauensliste und Replay-Schutz in `HaelpMi.Core/Vertrauen`, noch ohne Wirkung im Produkt. Formate und
  Pflichten der Aufrufer: `docs/wissen/vertrauenskern.md`.
- InstallCreator (#319, AP 2): Kundenwurzel, Beitrittsschlüssel und Vertrauensliste je Kundengruppe im Tresor (Schema 2),
  Schlüssel in den Installern, Pflichtpasswort für den Admin-Installer.
- Schlüssel und Ausweise bei der Installation (#320, AP 3): Jeder PC bekommt einen eigenen Schlüssel und Ausweis, der Admin-Schlüssel gehört dem im
  Installer bestätigten Windows-Konto, der Installationsordner ist fest. Signiert wird damit noch nichts (AP 4, siehe unten). Offen: Sammel-E2E
  (T41, T42 noch nie gelaufen) und der Handtest mit fremdem Administrator (Alpha-Testplan). `docs/wissen/installer-schluessel.md`.
- Signierte Konfiguration mit Deaktivierung (#321, AP 4, #15): Konfiguration, Gerätestatus und Geräteverzeichnis gelten nur mit der
  Signatur eines Admin-Geräts; geprüft beim Empfang und beim Laden von der Platte, Replay- und Konfliktregel (#184),
  signierte Abmeldung bei der Deinstallation, gemischter Betrieb mit 0.46.1. `docs/wissen/signierte-konfiguration.md`.
  Protokoll von Zulassen und Sperren mit Hash-Kette (#343). Oberfläche nach dem von Hannes freigegebenen Mockup
  (`docs/wissen/mockup-signierte-konfiguration.md`): Erstbestätigung, Spalte „Verifiziert“ im Geräte-Tab, Zulassen, Sammelzulassung, „Gerät hat sich
  verändert“, Wieder-Zulassen, Liste aller Änderungen und Info-Fenster im Agent mit Prüfwörtern. Wirkung der Sperre auf Alarme und Einstellungen
  ist umgesetzt. Offen: Sammel-E2E (T43, T44 sind seit #325 gebaut und noch nie gelaufen; die Fensterfälle T45, T46 fehlen); Wortliste der Prüfwörter ist Entwurf und wartet auf
  die Durchsicht durch Hannes (`docs/wissen/pruefwoerter-liste.md`); Kontakt des Installationspartners im Install-Creator; Zählung bestätigter Geräte
  in den Update-Wellen baut AP 7 (#324) ein. Rolle `Role` ist weiter Selbstauskunft in Boot-Calls und Lizenzkontingent (AP 11).
- Anbieter-Signatur und Update-Paket (#322, AP 5): Manifest v2 mit Signaturliste und Brückenversion, Prüfer in `HaelpMi.Core/Updates`,
  stiller Update-Installer `installer/HaelpMi-Update.iss`, Signieren im Install-Creator (Schlüssel aus Vaultwarden) und im
  `HaelpMi.UpdateSigner`, Release-Gate gegen Platzhalterschlüssel. Eingebaut sind seit 13.12.2026 die echten öffentlichen Schlüssel (Kennungen Update `68A7F2EA15A72152`, Reserve `BFE6D23D18925F1A`);
  die Offline-Sicherung der Reserve ist noch nicht bestätigt, die Übung der Wiederherstellung offen (`docs/wissen/anbieter-schluessel.md`). Prüfung und Installation auf
  dem PC folgen in AP 6. Die Schaltfläche im Install-Creator ist nur als Mockup vorgeschlagen. `docs/wissen/update-paket.md`.
  Offen: Installer-Skripte und CI-Lebenszyklus (Update, Deinstallation als SYSTEM) sind erst in der CI und im Sammel-E2E erprobt.
- Update-Dienst mit Selbsttest und Rückweg (#323, AP 6): Dienst (nur lokale Pipe), Prüfkette (Anbieter-Signatur, Admin-Freigabe,
  Paket-Hash, Aktualitäts-Challenge), Sicherung, Helfer mit Journal, Selbsttest, Rückweg und Wiederanlauf nach Neustart, Agent-Start in
  jeder Sitzung, RedirectionGuard. Logik in `HaelpMi.Core/UpdateService`, Tests „UpdateDienst“. **Nicht fertig verdrahtet:** Abruf, Freigabe und Wellen folgen in AP 7; E2E-Fälle ab
  T43 und der Handtest „Benutzer wechseln“ in AP 8. RedirectionGuard wird an den vom Helfer gestarteten Agent vererbt (im CI gemessen).
  `docs/wissen/update-dienst.md`.
- Update-Dienst im Installer (#346): Admin- und User-Installer legen Dienst `HaelpMiUpdateService` (SYSTEM, Autostart, Wiederanlauf) und den Ordner
  `Programme\HaelpMi-Update` (nur SYSTEM und Administratoren) an, die Deinstallation entfernt beides samt Aufgabe `HaelpMiUpdateResume`. Der
  Dienst gehört zur Nutzlast. Lebenszyklus (neu, Reparatur, Upgrade von 0.46.1 und 0.48.x, Update als SYSTEM, Deinstallation) prüft die CI, T1 im
  E2E die Einrichtung (`[T1D]`, nicht den Lauf). Der Installer wartet den Dienststart nicht ab; scheitert er (Fehler 1053 auf den Test-VMs), steht nur eine Warnung im Setup-Log. Offen: Der Dienst kann in der CI nur starten, nicht ein Update ausführen (AP 7, AP 8/#325).
- E2E deckt die Kundenaktionen über den Kundenweg ab (#259): Installation, Reparatur, Update vom
  Kundenstand 0.46.1, Downgrade, Deinstallation über das Startmenü, Tray, Einstellungen und die
  Dashboard-Aktionen laufen per Doppelklick bzw. Klick (T1, T28 bis T40). Inventar mit Abdeckung,
  Lücken und Ausnahmen: `docs/wissen/kundenaktionen-e2e.md`.
- CI (Windows-Build + Tests), gitleaks und Dependabot: aktiv seit v0.47.1 (#145).
- Ziel-Framework .NET 10 (`net10.0-windows`, LTS bis 14.11.2028) statt .NET 8 (Support seit
  10.11.2026 beendet), #154.
- Struktur an die MasterAgents-Vorlage angeglichen (v0.47.4, #151); die Ausnahmen von Teil A
  sind vom Repo-Owner am 2026-11-18 entschieden (`AGENTS.md` Teil B).
- Reiter „Updates“ (#452): kein Aktualisieren-Knopf mehr; der Reiter holt den Stand selbst neu, wenn `devices.json` (Dashboard-Watcher) oder `update\reports.json` (Watcher im Reiter) sich ändert. Keine neue Netzwerkmeldung. „aktuell“ gilt nur mit signiertem Erfolgsbericht (oder für den eigenen PC mit der lokal installierten Version); die unsignierte Announce-Version zeigt nur die Versionsnummer, der Zustand ist dann „wird geprüft“ (Platzhaltertext, siehe „Texte zur Freigabe 1.0.6“). Der Zustand endet mit dem Bericht (Fehlerbericht → „fehlgeschlagen“); der Bericht wird bis zur Zustellung an einen Admin-PC wiederholt. „Update beginnt“ als Meldung des Geräts: #456.
- #456: Jeder PC meldet den Beginn der Installation signiert an die Admin-PCs; „Geräte / Updates“ zeigt für jeden PC „wird installiert“, „keine Rückmeldung“ (nach 5 Minuten), „Fehler“ und „aktuell“ (`docs/wissen/update-verteilung.md`, Punkt 9). Abwärtskompatibilität: Maßgeblich ist die bisher installierte Version des PCs; PCs ohne diese Meldung (1.0.x und frühere 0.48.x) zeigen bis zum Bericht die Sanduhr, ältere Admin-PCs ignorieren die Meldung.

## Texte zur Freigabe 1.0.6
**Freigegeben von Hannes 27.12.2026** (Textliste mit 60 sichtbaren Texten; wo die Tabelle unten ältere Wortlaute nennt, gilt das Programm). Nicht Teil der Liste: reine Vorlesetexte für Bildschirmleser und der Install-Creator.
Alle neuen Platzhaltertexte dieses Stands (Handtest 1.0.6-d) in einer Liste; Wortlaut bis zur Abnahme durch Hannes vorläufig. Zustände, die zusammenpassen: ausstehend, wartet auf Erreichbarkeit, wird installiert, Fehler, aktuell, wird geprüft (plus angehalten, Alarm läuft, nicht verifiziert). „Warte auf Bestätigung“ und „Bestätigung steht aus“ gibt es nicht mehr.

| Text | Ort | Wofür |
|---|---|---|
| Version {0} ausrollen (ohne Doppelpunkt); Neues Update einlesen | Reiter Updates, Aufgabenzeile | Aufgabe nennen; Knopf steht rechts daneben |
| Aktualisieren / Alle aktualisieren (blau, Primärknopf) | Reiter Updates | Update für einen PC bzw. alle starten |
| Fertig: alle PCs auf Version {0}. / Fertig: dieser PC auf Version {0}. | Reiter Updates, Rückmeldung | Abschluss melden |
| Update läuft. / Stand wird abgeglichen … / Nur am Admin-PC möglich. | Reiter Updates, Rückmeldung | Zwischenzustand, Rolle |
| Update fehlgeschlagen. Lösung in der Liste. / Liste neu laden | Reiter Updates, Rückmeldung, Tooltip | Fehlerhinweis |
| aktuell (Symbol Haken im Kreis, Design-System) | Zustandsspalte | PC hat das Update (signierter Bericht); ab 1.0.6-f steht in der Spalte nur das Wort, das Symbol ist ein Design-System-Icon |
| ausstehend (Sanduhr); Tooltip „Der PC ist erreichbar und bekommt das Update als Nächster.“ | Zustandsspalte | PC wartet auf seine Runde |
| wartet (Power); Tooltip mit „PC aus oder nicht im Netz“ | Zustandsspalte | PC offline |
| wird installiert (Play); Tooltip „Das Update läuft gerade auf dem PC.“ | Zustandsspalte | Update läuft auf dem PC |
| Fehler (Kreis mit Ausrufezeichen); Tooltip „Das Update hat auf diesem PC nicht geklappt.“ | Zustandsspalte | Installation klappte nicht |
| wird geprüft (gestrichelter Kreis); außerdem angehalten (Quadrat), nicht verifiziert (Kreis), Alarm läuft (Glocke) | Zustandsspalte | PC nennt neue Version, signierte Meldung fehlt noch (#452) |
| Erklärsätze zu den Zuständen (State.*Name, State.*Help, u. a. „wird geprüft: Der PC nennt die neue Version, seine signierte Meldung ist noch nicht da.“) | Tooltip/Hilfe der Zustandsspalte | Zustand erklären |
| v 1.0.3 | Versionsspalte | Version mit „v“ |
| Update-Datei (.exe oder .manifest); Beispielzeile und Erklärsatz entfallen; Pfad einzeilig | Fenster Update einlesen | eine Datei genügt (#458) |
| Die zweite Datei „{0}“ fehlt im selben Ordner. … | Fenster Update einlesen, Fehler | Schwesterdatei fehlt |
| Zusätzlich nötig: Zwischen-Update {0}. / Bitte wählen Sie auch die Datei des Zwischen-Updates {0}. | Fenster Update einlesen | Zwischen-Update; bis es gewählt ist, bleibt der Knopf gesperrt und die „gehören zusammen“-Meldung erscheint nicht |
| 1 PC verifizieren / Diesen PC verifizieren (bei mehreren: „{0} PCs verifizieren“ / „Diese {0} PCs verifizieren“); Vergleichen Sie die Prüfwörter mit der Anzeige am PC: / Bestätigen Sie nur, was stimmt: Sonst könnte ein fremder PC Alarme empfangen. / Wird in den Änderungen vermerkt. | Fenster Verifizieren (mehrere PCs) und Fenster Neues Gerät | Zahlwort, gekürzte Texte |
| Verifizieren … / Wieder verifizieren … (Knopf in der Zeile; der Gerätename bleibt Name für Screenreader) | Reiter Geräte / Lizenz, Spalte Verifiziert | Knopftext ohne Gerätenamen, damit die Spalte nicht abschneidet |
| v 1.0.6 (einheitlich in Geräteliste, Updates-Liste und Fußzeile) | Reiter Geräte / Lizenz | eine Schreibweise für Versionen |
| Die Verteilung ist angehalten. / … wurde von selbst angehalten. (ohne Textzeichen, Icon Quadrat) | Reiter Updates, Banner | Zustand |
| Neue Version wird eingespielt / Aktualisiert / Update nicht möglich. HälpMi läuft wie bisher. | Meldung unten rechts | stilles Update (#445) |
| GERÄTENAME | Fenster Über HälpMi | Gerätename anzeigen (#451); Tray-Eintrag „Info“ entfällt |
| Hinweis über der Geräteliste, Fußtext Geräte/Lizenz, Fußtext Config-Sync | Reiter Geräte / Lizenz, Fußzeilen | gekürzte Hinweise (#437) |
| Erklärtext Hilfeknopf „Verifiziert“ (zwei Sätze) | Reiter Geräte / Lizenz | Verifizierung erklären |

## Offene Annahmen
- Anbieterprüfung B1–B3, N2, N3 (24.12.2026): **Platzhaltertexte, Freigabe durch Hannes.** Rückfragen vor dem Löschen (`LoeschRueckfragen`: Titel „PC/Gruppe/Alarm-Profil „…“ löschen?“, Folge, Knöpfe „Abbrechen“, „Endgültig löschen“, „Gruppe löschen“, „Alarm-Profil löschen“); Hinweis über der Geräteliste jetzt nur „N Gerät(e) … noch nicht verifiziert.“; Lizenzbanner „Dieser PC kann/Diese PCs können weder alarmieren noch Alarme empfangen, bis Sie …“ (`LicenseBlockTexts.DashboardBannerHint`); Updatekarte „1 PC fehlgeschlagen“ / „{0} PCs fehlgeschlagen“; gekürzte Sätze im Fehlerdialog (`Fail.*`, `Solution.HowBack`, `Solution.NotAgain` entfällt). **Wortlaut freigegeben von Hannes 27.12.2026.**
- Politur 0.48 (#476, #466, #467, #469, #490): **Platzhaltertexte, Freigabe durch Hannes:** Bildschirmleser-Vorsätze „Fehler: …“ und „Achtung: …“ in den Verifizier-Dialogen. Bedeutung von „NEU“ festgelegt als „neu entdeckt und noch nicht verifiziert“. Reine Vorlesetexte: nicht Teil der am 27.12.2026 freigegebenen Textliste, Wortlaut weiter offen.
- #456: **Platzhaltertexte, Freigabe durch Hannes:** `State.NoResponseName` („keine Rückmeldung: Der PC hat das Update begonnen, aber noch kein Ergebnis gemeldet.“) und `State.NoResponseHelp`. ANNAHMEN: Frist 5 Minuten ab Empfang; „keine Rückmeldung“ nutzt das Warnzeichen ohne Lösungsfenster und bleibt auch stehen, wenn der PC danach ausgeschaltet ist, bis ein Bericht oder eine neue Freigabe kommt (nennt er schon die neue Version, steht stattdessen „wird geprüft“). **Wortlaut freigegeben von Hannes 27.12.2026** (`State.NoResponseHelp`; `State.NoResponseName` ist Vorlesetext und war nicht Teil der Liste).
- #479 (ein Reiter „Geräte / Updates“): **Platzhaltertexte, Freigabe durch Hannes:** Reitername „Geräte / Updates“ (im Ticket fiel auch „Lizenzen / Updates“), Spaltenüberschriften „Aktiv“, „Gerät“, „Raum / Nutzer“, „Version“, „Verifiziert“, „Notiz“, „Aktionen“, Kartentext „Version {0} ist auf allen PCs.“, Zusatz in `State.HaltedHelp` („Weiter geht es erst mit einer neuen Freigabe.“), angepasster Satz in `State.NotConfirmedHelp` („den PC in der Spalte „Verifiziert“ verifizieren“). ANNAHMEN: Die Sanduhr steht für alle Wartezustände einschließlich „angehalten“ und „nicht verifiziert“. „Läuft“ (drehend) für andere PCs kommt aus der Beginn-Meldung (#456). „Alle aktualisieren“ bleibt auch bei unbekannter Version eines verifizierten PCs. Die Textliste unter „Texte zur Freigabe 1.0.6“ nennt für diesen Bereich den Stand vor #479. **Wortlaut freigegeben von Hannes 27.12.2026.**
- **Platzhaltertexte Reiter Updates (#437), Freigabe durch Hannes vor dem Merge:** „Version {0} ausrollen:“ (Aufgabenzeile, von Hannes), Knöpfe „Aktualisieren“ und „Alle aktualisieren“ (von Hannes; „Update starten“ aus dem Ticket entfällt, weil es dem Wunsch „Aktualisieren“ widerspricht), Rückmeldungen „Fertig: alle PCs auf Version {0}.“, „Fertig: dieser PC auf Version {0}.“, „Update fehlgeschlagen. Lösung in der Liste.“, „Liste neu laden“ (Tooltip), Zustände nach tatsächlichem Status (Symbol, Wort, kurzer Grund): „✔ aktuell“, „▶ wird installiert“, „⏳ ausstehend: erreichbar, kommt als Nächster an die Reihe“, „⏻ wartet auf Erreichbarkeit: PC aus oder nicht im Netz“, „! Fehler: Update fehlgeschlagen“; Version als „v 1.0.3“; „Wartet auf Bestätigung“ entfällt als eigener Text (nur noch alte Geräte 1.0.0 bis 1.0.2, #445), „Nur am Admin-PC möglich.“, „Update läuft.“, „Stand wird abgeglichen …“, „Update-Dateien einlesen:“. **Wortlaut freigegeben von Hannes 27.12.2026.**

- #437 (Handtest 1.0.6-b): Pro Zustand eine Aussage: Nach „Aktualisieren“ steht nur „Update läuft.“ (die zweite Meldung „Update gestartet.“ entfällt). Der Fußtext zum Config-Sync (kein Speichern-Knopf, exklusive Bearbeitung) ist nur im Reiter Updates ausgeblendet, in den anderen Reitern unverändert; sein Wortlaut ist Platzhalter. **Wortlaut freigegeben von Hannes 27.12.2026.**
- #437/#445 (Handtest 1.0.6-c, Version 1.0.6): Texte weiter gekürzt, alle Wortlaute sind Platzhalter bis zur Abnahme durch Hannes: Hinweis über der Geräteliste („… noch nicht verifiziert.“ ohne Erklärung zu Updates und Deinstallation), Fußtext Geräte/Lizenz (nur Lizenzkontingent und „Endgültig löschen“; der Hinweis zur automatischen Abmeldung bei Deinstallation entfällt, Verhalten unverändert), Fußtext Config-Sync („Änderungen werden beim Verlassen eines Feldes gespeichert und an alle Geräte verteilt.“; Hinweis zur exklusiven Bearbeitung entfällt). Fenster „Update einlesen“: Einleitung, Erklärtext, Beispieldateinamen und „Keine Update-Dateien?“ ausgeblendet, es bleiben Dateiauswahl, Meldung und Knopf; Zwischen-Update erscheint weiter nur, wenn das Update es braucht, mit einem Satz („Zusätzlich nötig: Zwischen-Update {0}. Wählen Sie dessen zwei Dateien:“). Offen: doppelte Geräte-Zeilen je PC (alte Geräte-ID) werden nicht ausgeblendet, weil das die Sicherheitslogik zur Verifizierung berührt; Vorschlag liegt bei der Projektleitung. **Wortlaut freigegeben von Hannes 27.12.2026.**
- #445 (stilles Update): **Platzhaltertexte, Freigabe durch Hannes vor dem Merge.** Meldungen unten rechts (`UpdateTexts.resx`): „Neue Version wird eingespielt“ (Beginn), „Aktualisiert“ (Ende; Wortlaut nah an Hannes' Vorgabe), „Update nicht möglich. HälpMi läuft wie bisher.“ (nur nach gesehener Startmeldung). Symbole vorläufig: Beginn `Icon.Power`, Ende `Icon.Check`, Fehler `Icon.TriangleAlert` (ein Lucide-Symbol „Aktualisieren“ fehlt im Katalog). Offen laut Skizze `docs/wissen/mockups/stilles-update-toast.md`: Fehler-Toast ja/nein, Toast nach Alarm nachholen, Schließen-Knopf. Die Eckenrundung des Toasts (14 px) weicht vom Stil (8 px) ab. Altlast, nicht angefasst: `UpdateOrchestrator.IsMyTurn`/`ApprovedDeviceQuota` ohne Schreiber. **Wortlaut freigegeben von Hannes 27.12.2026.**
<!-- Jede mit Fundstelle (Datei oder Ticket). Sonst „keine“. -->
- #437 (Teil 2), Platzhaltertexte (Wortlaut klären): `SpalteVerifiziertErklaerung`, `AmPcStehenDiePruefwoerter`, `CodesNochNichtSichtbar`, `VerifizierenOhneAusweis`, `VerifizierenHinweisAmPc`, Wort „verifizieren“ überall sichtbar (Zeilenknopf, Fenstertitel, Sammel-Verifizieren, „Neues Gerät verifizieren“, Fehlermeldungen, Protokollzeilen „PC verifiziert“, Handbuch, Update-Texte); Wortlaut der neu angepassten Sätze ist Platzhalter, insbesondere `EinleitungBestaetigen`, `SperrRueckfrage`, `SammelFehlgeschlagen`, `Aktionstext` und die Update-Texte `State.NotConfirmed*`, `All.Confirmed*` (Verweis jetzt auf den Reiter „Geräte / Lizenz“). Im Code bleiben die technischen Namen (Zulassung, Zugelassen, ZulassenKnopf, AutomationIds). Der Tray-Eintrag „Info“ entfällt (#451, Entscheidung Hannes 20.12.2026); „Über HälpMi“ zeigt zusätzlich den Gerätenamen. Beschriftung „GERÄTENAME“ im Fenster ist Platzhalter (Wortlaut klären). Hilfeknopf „Verifiziert“ jetzt runder Icon-Knopf (`HilfeKnopfStyle`, `Icon.CircleHelp`); Erklärungstext auf zwei Sätze gekürzt (Platzhalter, Wortlaut klären). Geräteliste: Name mit Ellipse und Tooltip, Kopfzeile fluchtet mit den Spalten, waagerechtes Scrollen bei sehr schmalem Fenster. Noch ohne Design-System-Stil: ToolTip, Expander, RadioButton, ProgressBar, GroupBox, ListView (offen). **Wortlaut freigegeben von Hannes 27.12.2026.**

- #321 (PR #341), Admin-PCs in der Spalte „Verifiziert“: Als Admin-Gerät gilt nur der eigene PC; ein anderer PC, der sich als Admin meldet, steht als „noch nicht verifiziert“, weil die Rolle in der Geräteliste Selbstauskunft ist. Echte Admin-PCs bleiben so unbestätigt, bis eine Ausweisprüfung für die Rolle Admin gebaut ist (Folge-Ticket). Das Windows-Konto des Admins steht bewusst nicht im Zulassungsprotokoll (Klarnamen, Abstimmung mit dem Personalrat offen).
- #321 (PR #341), E2E: T45/T46 (Fenster per FlaUI) sind nicht gebaut (Dialoge ohne AutomationIds, nur manuell im Testplan, `docs/handbuch/entwickler-alpha-testplan.md`); Folge-Ticket. Die Erstbestätigung ist entfallen (19.12.2026): Der Admin-PC übernimmt die vorhandene Konfiguration still und protokolliert das.
- #321 (PR #341), Fenster: (a) „Erstmals bemerkt am …“ in „Gerät hat sich verändert“ gilt nur für die Zeit, in der das Dashboard geöffnet ist
  (`AdminDashboardWindow.Freigabe.cs`, `_erstBemerkt`); ein dauerhafter Zeitpunkt bräuchte ein neues signiertes Feld. (b) Ob ein zugelassener PC
  sich verändert hat, prüft das Dashboard nur beim Öffnen des Geräte-Tabs (ein Abruf je zugelassenem PC, `AktualisiereGemeldeteAsync`), nicht im
  Leerlauf. (c) Der Kontakt für Kunden ohne eigene IT ist noch nicht hinterlegt (`AdminDashboardContext.SupportKontakt`); bis dahin steht
  „Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.“ (d) Die Fehlermeldung beim Wieder-Zulassen ist um
  Alarm-Auswirkung und Lösungsweg ergänzt (AGENTS.md Teil A „Code“ verlangt einen Lösungsweg).

- #326 (Doku): Das Handbuch beschreibt den Stand von `develop` v0.48.34 (Texte der Fenster aus dem Quelltext, nicht unter Windows geprüft). Die Seiten enthalten Aussagen zum Verhalten des Dienstes bei Rückweg und gescheiterter Version, die erst die Generalprobe (AP 8) unter Windows belegt.
- #326 (Doku): Die Wortliste der Prüfwörter ist Entwurf (`docs/wissen/pruefwoerter-liste.md`); das Handbuch nennt sie nicht als final.
- #324 (PR #349): Der Kontakt des Installationspartners ist ein Pflicht-Platzhalter `[Kontakt Installationspartner]`. Die Optik des Bereichs ist nur im Quelltext geprüft, nicht unter Windows (E2E T48 und Handtest).

- #73 (PR #220): Ursache des Original-Vorfalls (v0.34.1) nicht per Log belegt, Logs gibt es nicht
  mehr. Der Fix behebt die im Code belegten Wege (veraltete Adresse in der laufenden Session,
  Gossip überschreibt direkt gemeldete Adresse, Boot-Call vor Alarm-Port). Andere Ursachen aus dem
  Ticket (Mutex, Abbruch von `StartBackgroundServices`) sind damit nicht ausgeschlossen. In den
  Versionshinweisen 0.48.21 als bekannte Einschränkung („Startprobleme sind nicht sichtbar“, #226).
- #232 (PR #233): Absender „Arbeitsplatz-Dienst“ und neutrales Symbol der Windows-Benachrichtigung
  „Wartung erforderlich“ (eigenes Hilfsprogramm `HaelpMi.Notify.exe`): Die Dateibeschreibung prüft
  E2E (T1), die Anzeige von Absender und Symbol unter Windows ist nicht von Hand geprüft. Handtest
  0.48.21 Abschnitt 3.
- #224: Ursache vermutlich mit #238 beseitigt, nie reproduziert; `status:review`, Abschluss nach
  weiteren grünen T20/T26-Läufen bzw. dem Handtest 0.48.21 Abschnitt 2 („Erster Alarm nach dem
  Hochfahren“).
- #244 (Barrierefreiheit): Alarmfenster erst 2,5–6 s nach dem Öffnen per UI-Automation
  (Screenreader) erreichbar; Meldung „Kein Empfänger eingestellt!“ ohne Ansage. In den
  Versionshinweisen 0.48.21 als bekannte Einschränkung geführt.
- #180 (Owner-Entscheidung 22d): Altbestände mit `ForceEnabled` werden nicht migriert; Hinweis in
  den Versionshinweisen 0.48.21 („Update von einer Vorversion“).
- #248: Die Anbindung an Vaultwarden prüft die CI unter Linux mit der echten Bitwarden-CLI und einem
  Wegwerf-Server. Unter Windows ist die echte CLI noch nicht geprüft (dort nur Prozessaufruf und Attrappe), ebenso
  wenig der zweite Faktor.
- #248: Die Sicherung des echten Vaultwarden muss den Ordner `attachments` enthalten; vor dem Import prüfen
  (Entscheidung 0011).
- #248: Als Lizenz-ID in der Historie der gebauten Installer gilt die beim Bauen neueste Lizenz des
  Kundenkreises (`KundenDaten.BuildEintragen`); der Installer selbst enthält keine Lizenz.
- #324 (PR #349): Abgleich der Admin-PCs gilt als erledigt, wenn kein anderer Admin bekannt ist oder mindestens einer antwortet.
  Das Anhalten der Verteilung ist lokal ohne Admin-Schlüssel; der Update-Dienst prüft unabhängig. Verdrahtung im Agent (`UpdateDistributionHost`) und
  Oberfläche (Reiter „Updates“) sind gebaut und nur im Quelltext geprüft (`docs/wissen/mockup-updates.md`). Bestätigte Geräte sind seit #321 die zugelassenen PCs des Geräteverzeichnisses (`ApprovedDevices`).
- #324 (PR #349): Die Logik-Lücken aus dem Mockup sind entschieden (PO): Stopp bei 3 Fehlern oder 10 % der bestätigten PCs (L1),
  Name und Uhrzeit in der signierten Freigabe (L2, Formatänderung vor der ersten Auslieferung, Felder optional beim Lesen), Laufzeit
  und Fehlerzahl des eigenen PCs als Hinweis mit 30 Minuten (L4). Nicht in 1.0: Meldung „wegen Alarm verschoben“ (L3, Folgeticket 1.1)
  und eine Frist für die Neubestätigung (L5, bewusst keine). Die Prozent-Schwelle rechnet mit `IConfirmedDevices.Count`; solange das
  Geräteverzeichnis fehlt, ist die Zahl unbekannt und es gilt nur „3 Fehler“.

## Bekannte Abweichungen von `AGENTS.md` Teil A

Nicht als Ausnahme freigegeben, Umsetzung steht noch aus:

- Audit-Log ohne Hash-Kette, Aufbewahrung und Schutz (`src/HaelpMi.Core/Storage/AuditLog.cs`).
- Betriebs-Log (`BetriebsLog.cs`, #227) bisher nur mit Start, Ende, Startfehlern, unbehandelten
  Ausnahmen, Alarmempfang und Vordergrund (#238), verworfenen Nachrichten fremder
  Kundengruppen (#214), Lizenzprüfung (#275, #302), Fehlern beim Beenden eines Alarms (#304) und der
  Verbindung zwischen Dashboard und Agent (#295); die übrigen Module schreiben noch nicht hinein.
- Feste Werte im Code (z. B. Ports in `AppConstants.cs`, dort bewusst fest).
- Kein Linter/Formatierer konfiguriert.

## Offene Funde aus #151

Bei #151 aufgefallen, nicht Teil des Tickets, jeweils als eigenes Issue angelegt:

- Barrierefreiheit: Das Admin-Dashboard unterscheidet Zustände nur über Farbe („grün =
  zugeordnet“, „grün = Mitglied“). Teil A verlangt: Information nie nur über Farbe. (#157)
- `scripts/*.sh` sind nicht ausführbar (Mode 100644); nur `bash scripts/…` funktioniert. (#158)
- `docs/wissen/test-strategie.md` nennt `tests/HaelpMi.Audio.Tests` (nur im Legacy-Stand),
  `tests/HaelpMi.InstallCreator.Tests` fehlt dort. (#159)
- Repo-Ruleset „Block-all“ (alle Branches außer `develop`): GitHub meldet beim Push auf
  Ticket-Branches „Changes must be made through a pull request“ und beim Löschen „Cannot delete
  this branch“, nimmt beides per Owner-Bypass aber an. Signaturpflicht nur noch auf `main`
  (Ruleset „Signaturen main“), `develop` verlangt PR und grüne Pflicht-Checks ohne Approval
  (Ruleset „develop: Checks statt Approval“); Entscheidungen 11, 19 und 20 in #204. (#160)
- `.ico` ohne 20/24/40/64-px-Stufen (siehe `design/KATALOG.md`). (#161)
- Linter/Formatierer (`.editorconfig` + `dotnet format`) einrichten: eigenes Ticket, weil im
  Bestandscode viele Funde zu erwarten sind. (#162)

## Nächste Schritte

- 1.0-Auto-Update (#331): AP 8 (#325) mit E2E-Angriffsfällen, Generalprobe und Handtest; danach Umstellung auf 1.0.0 (Versionshinweise `docs/release-notes/1.0.0.md` vom Entwurf zur Endfassung, CHANGELOG, Version).
- Offene Folgetickets zu #326 (Vorschlag, noch nicht angelegt): Swap-Code entfernen (siehe oben); Prüfung der Rolle anderer Admin-PCs (Admin-Ausweis) in der Spalte „Zulassung“.

- Volle E2E-Suite (`a,b,c`, ohne Filter) grün auf dem Stand, der nach `main` geht
  (`AGENTS.md` Teil B „E2E-Tests“, Release nur mit grünem Lauf).
- Handtest des Repo-Owners nach `docs/handbuch/handtest-0.48.21.md`.
- Falls der Repo-Owner 0.48.21 als Zwischenstand freigibt: Release-PR `develop` → `main` (normaler Merge oder Fast-Forward, kein Squash) durch den
  Repo-Owner; Kundeninstaller baut der Repo-Owner.
- Nach Abschluss von #331 mit Generalprobe und Handtest: Umstellung auf 1.0.0 (eigener kleiner PR: Version, CHANGELOG, Versionshinweise,
  Datum), Tag `v1.0.0` durch den Repo-Owner. Der Handtest wurde für 0.48.21 bereits umbenannt
  (`handtest-0.48.21.md`); seine Handbuch-`id` bleibt `handtest-0-48-0`.
- Release-Weg klären: `AGENTS.md` Teil B (Ausnahme „Release-Stabilisierung“) sieht
  `develop` → `release-X.Y` → `main` vor, #204 DoD 5 einen Release-PR `develop` → `main`; dazu
  Konflikte mit drei älteren Lizenz-Commits auf `main` (README, THIRD-PARTY-NOTICES) und die
  lineare Historie (Owner-Frage 21). Entscheidung des Repo-Owners vor dem Merge nach `main`.
- Rulesets an das neue Modell anpassen (#160): Fast-Forward `develop` → `release-X.Y` kann ein
  GitHub-PR nicht; vor dem ersten Release klären.
- E2E-Fall mit drei Geräten für #303: #313.
- Offene E2E-Lücken aus #259 (Entscheidung des Repo-Owners): Installer mit Kundenpasswort (I14),
  Edit-Lock zweier Admins (D18), Kontingent-Hinweis „Gelesen“ (L8), Hinweis „Dashboard öffnen“ (L7),
  belegtes Tastenkürzel (F5, wartet auf Produktentscheidung).
- Auto-Update und Absicherung für 1.0: Reihenfolge der Arbeitspakete in #331; AP 0 (#317) ist abgeschlossen.
- Tickets im Milestone `v1.0`, danach `Regelentwicklung`; zurückgestellte Themen in `release-2.0-…` bzw. `Backlog`.
