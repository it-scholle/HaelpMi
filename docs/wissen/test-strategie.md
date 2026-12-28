# HälpMi Test-Strategie

Dieses Dokument ist die Antwort auf die Nutzerfrage vom 06.08.2026 ("build ui tests for
every mandatory function... is this feasible or too much?") und ersetzt keine der
bestehenden Dateien, sondern verbindet sie:

- `tests/HaelpMi.Core.Tests/` — coded, läuft bei jedem `dotnet test`, keine Systemänderung.
- `tests/HaelpMi.Installer.Tests/` — coded, **verändert das ausführende System** (Program
  Files, ProgramData, Dienste, Registry, Firewall-Regeln). Siehe Warnhinweis dort.
- `tests/HaelpMi.InstallCreator.Vaultwarden.Tests/` — coded, startet mit Docker einen eigenen
  Wegwerf-Vaultwarden und spricht ihn mit der echten Bitwarden-CLI an; Konto und Kunden sind erfunden.
  Läuft in der CI (Linux, je einmal mit SQLite und MariaDB). Lokal: Docker und `bw` im `PATH`, dann
  `dotnet test tests/HaelpMi.InstallCreator.Vaultwarden.Tests`; MariaDB mit `HAELPMI_VW_DATENBANK=mariadb`.
- `tests/HaelpMi.Audio.Tests/` — coded, **spielt hörbar den echten Alarmton auf jedem
  aktiven Wiedergabegerät ab** (seit 13.08.2026 aus `HaelpMi.Core.Tests` ausgelagert,
  siehe README dort). Läuft ebenfalls nicht automatisch bei jedem `dotnet test`.
- `docs/handbuch/entwickler-alpha-testplan.md` — manuelle Checkliste für alles, was (noch) nicht coded ist
  (UI-Erreichbarkeit, Ton, erzwungener Vordergrund). Wird schrittweise kleiner, je mehr
  hier automatisiert wird.

## Warum nicht "alles jetzt automatisieren"

"UI-Tests" wurde in der Anfrage für drei sehr unterschiedliche Testarten benutzt:

1. **Installer-/Lebenszyklus-Tests** (Update über laufende Installation, Deinstallation,
   Neuinstallation über behaltener Config, User-Installer-Export) — keine Bildschirm-
   Interaktion nötig, nur stiller Installer-Aufruf + Datei-/Registry-/Dienst-Prüfung.
   Deterministisch, günstig, ändert sich kaum. **→ jetzt coded (dieses Update).**
2. **Kernlogik** (Config-Sync, Empfänger-Auflösung, Geräte-Abgleich, Nachrichten-
   Validierung) — größtenteils schon in `HaelpMi.Core.Tests` (111 Tests). **→ läuft
   bereits, wird bei jedem neuen Feature erweitert.**
3. **Echte WPF-UI-Automatisierung** (Dashboard-Buttons klicken, Popup-Inhalt prüfen) —
   technisch machbar (z. B. mit FlaUI statt der rohen Koordinaten-Klicks von heute), aber
   die Oberfläche verändert sich gerade wöchentlich strukturell (Sender/Empfänger-Grid,
   Tray-Menü, Plus-Button - alles in dieser einen Sitzung umgebaut). Jetzt geschrieben,
   wären das größtenteils Tests, die beim nächsten Layout-Wunsch wieder kaputt sind.
   **→ Testfälle unten dokumentiert, Umsetzung erst wenn die Oberfläche sich beruhigt hat
   (Zielmarke: ab 1.0 oder wenn ein Bereich seit 2+ Versionen strukturell stabil war).**
4. **Ton-Wiedergabe-Prüfung** ("Ton wird wirklich abgespielt", "auch bei stummgeschaltetem
   Gerät") — braucht eine virtuelle Audio-Loopback-Aufnahme, um wirklich zu verifizieren
   statt zu vermuten. Eigene Infrastruktur, hoher Aufwand gegenüber Nutzen im Alpha-
   Stadium. **→ dokumentiert, vorerst manuell (docs/handbuch/entwickler-alpha-testplan.md, Test 6).**

## Versions-Gates (wie im Chat vorgeschlagen, jetzt festgeschrieben)

| Version-Sprung | Was läuft |
|---|---|
| Patch (x.x.**Y**) | **Smoke-Set**: die mit 🔹 markierten Tests unten (~15 Stück, wenige Minuten) |
| Minor (x.**Y**.0) | **Volles coded Set**: alle `HaelpMi.Core.Tests` + alle `HaelpMi.Installer.Tests` |
| Major/1.0+ | Zusätzlich: FlaUI-UI-Suite (E2E auf PVE-VMs, siehe Abschnitt H) + Audio-Loopback-Suite, sobald gebaut |

Vor jedem Release zusätzlich: `docs/handbuch/entwickler-alpha-testplan.md` von Hand durchgehen (das schrumpft mit
der Zeit, siehe oben).

E2E: Wann neue Tests oder ein Lauf Pflicht sind und welches E2E-Gate je Versionssprung gilt, regelt
`AGENTS.md` Teil B, Abschnitt "E2E-Tests". Suite und Testfälle: siehe E2E-Suite
(`tests/HaelpMi.E2E.Tests`, PR #170).

---

## A. Identität & Deployment (Installer-Lebenszyklus)

Alle mit `[Installer.Tests]` sind ab jetzt coded — siehe Projekt-README dort für den
Ausführungs-Hinweis (verändert das System, läuft NICHT automatisch in jedem `dotnet test`).

| # | Test | Status |
|---|---|---|
| A1 🔹 | Frische Installation schreibt gültige `settings.json` (DeviceId-GUID-Format, Raum/-nummer, Rolle) | `[Installer.Tests]` ✅ |
| A2 🔹 | Frische Installation schreibt gültige `deployment.json` (CustomerGroupId, Role, IsTestInstaller) | `[Installer.Tests]` ✅ |
| A3 | Erneuter Lauf derselben Version = Reparatur, DeviceId bleibt unverändert | `[Installer.Tests]` ✅ |
| A4 | Downgrade wird verweigert (silent UND interaktiv) | `[Installer.Tests]` ✅ |
| A5 🔹 | Update über laufende Installation: alte Prozesse beendet, neue Dateien da, danach genau EIN Agent-Prozess, Ports binden ohne Kollision | `[Installer.Tests]` ✅ |
| A6 🔹 | Silent-Deinstallation entfernt `{app}`, ProgramData, Dienste, Autostart-Task, Firewall-Regeln vollständig | `[Installer.Tests]` ✅ |
| A7 | Interaktive Deinstallation, Rückfrage mit "Nein" beantwortet: ProgramData/Einstellungen bleiben erhalten | `[Installer.Tests]` ✅ (steuert die native MsgBox) |
| A8 | Neuinstallation über behaltener Config: Raum-Seite wird übersprungen, DeviceId bleibt gleich | `[Installer.Tests]` ✅ |
| A9 🔹 | Admin- vs. User-Installer: korrekte Rolle, korrekte Startmenü-Verknüpfung, Firewall-Programmregel für den Agent bei beiden, für `HaelpMi.Config.exe` nur beim Admin | `[Installer.Tests]` ✅ |
| A10 | User-Installer-Export (Install-Creator → eingebettete Datei) trägt dieselbe CustomerGroupId wie der Admin-Installer | `[Installer.Tests]` ✅ |
| A11 🔹 | Zwei unabhängige CustomerGroupId-Installationen im selben Netz beeinflussen sich nie (Kreis-Isolation) | `HaelpMi.Core.Tests` ✅ (DiscoveryService/AlarmTcpListener) |
| A12 🔹 | Autostart-Task-Prinzipal ist nach frischer Installation BUILTIN\Users (nicht nur der installierende Admin-Account) - Regressionstest 11.08.2026, siehe `docs/handbuch/entwickler-alpha-testplan.md` Test 2 | ❌ **Nicht coded** — braucht ein zweites, nicht-lokal-admin Windows-Konto auf der Testmaschine, das `Installer.Tests`-Setup hat nur eines |
| A13 | (überholt, Swap nicht mehr vorgesehen) Swap-Update repariert einen fehlenden/veralteten Autostart-Task als Nebeneffekt (LocalSystem-Kontext von `HaelpMi.UpdateService`, greift für vor diesem Fix installierte Geräte) | ❌ **Lücke** — `AutostartRegistrar.EnsureRegistered`-Aufruf in `ConfirmSwapAsync` ist neu, noch nicht durch A5 mitabgedeckt |

## B. Netzwerk / Discovery

| # | Test | Status |
|---|---|---|
| B1 🔹 | Boot-Call Announce+Reply entdeckt ein neues Gerät automatisch | ✅ |
| B2 | Gossip: bekannte Geräte werden über eine Reply mit übernommen | ✅ |
| B3 | Geräte-Abgleich über DeviceId, nicht IP | ✅ |
| B4 | Config-Sync Hot-Reload verteilt eine Änderung ohne Neustart | ✅ (`ConfigSyncService`-Roundtrip, siehe `NetworkingTests`) |
| B5 | Exklusiv-Edit-Lock: Kollision → beide lehnen ab → zufälliger Backoff → Retry | ❌ **Lücke** — nur der Port-belegt-Fall ist getestet, nicht die eigentliche Lock-Logik |
| B6 | Edit-Lock Auto-Freigabe nach 10 Min. Inaktivität | ❌ **Lücke** |
| B7 🔹 | Alarm-Anfrage/Ack Roundtrip über TCP | ✅ |
| B8 | Alarm-Feedback-Kanal ("bin unterwegs") Roundtrip, inkl. Primary/Satellite bei Fast User Switching (Issue #9-Nachtrag 2) | ✅ (26.08.2026, `AlarmFeedbackChannelTests.cs` - Regressionstest für live gemeldeten Bug: Sender-Gerät mit FUS bekam die Antwort nicht mit, Empfänger pingte endlos weiter) |
| B9 🔹 | Alle 4 TCP-Dienste degradieren bei belegtem Port ohne Absturz | ✅ (dieser Sitzung's Regressions-Tests) |
| B10 🔹 | Repeating-Alarm-Session stoppt bei Erreichen des PRO PROFIL konfigurierten Schwellwerts (nicht eines festen Default) | ✅ (07.08.2026, Regressionstest für live gemeldeten Bug - siehe SendingTests.cs) |
| B11 | Multi-VLAN-Bridge-Seed: AnnounceAsync unicastet zusätzlich zum lokalen Broadcast an eine konfigurierte Bridge-Seed-Adresse | ✅ (13.08.2026, siehe NetworkingTests.cs) |
| B12 | Multi-VLAN-Bridge-Seed: ein über die Brücke neu gelerntes Gerät löst einen sofortigen lokalen Re-Announce aus (statt erst beim nächsten eigenen Boot) | ✅ (13.08.2026, Regressionsschutz - gleiche Fehlerklasse wie der PeerConfigVersionObserved-Fix vom 11.08.2026) |
| B13 | Multi-VLAN-Bridge-Seed: ein reiner Refresh eines bereits bekannten Geräts löst KEINEN zusätzlichen Re-Announce aus | ✅ (13.08.2026, Gegenprobe zu B12) |

## C. Konfigurationslogik

| # | Test | Status |
|---|---|---|
| C1 🔹 | Direktes Gerät als Sender → direkter Empfänger | ✅ |
| C2 🔹 | Gruppen-Sender/-Empfänger-Auflösung | ✅ |
| C3 🔹 | Raum-basierte Sender/Empfänger (gleiche Raumnummer) | ✅ |
| C4 | Empfänger-Zählung ohne Doppelzählung bei Mehrfach-Erreichbarkeit | ✅ |
| C5 | Save-on-Blur: `PublishAsync` speichert+verteilt sofort, kein Save-Button nötig | ❌ **Lücke** — nur die reine Auflösungslogik ist getestet, nicht der Publish/Broadcast-Zyklus selbst |
| C6 | Änderungshistorie + Undo pro Gruppe/Profil | ❌ **Lücke** |

## D. Update-Pipeline (D4, D5 gehören zum alten Swap-Ablauf und sind überholt; die Tests des neuen Wegs stehen in `tests/HaelpMi.Core.Tests/UpdateDienst` und `UpdateVerteilung`)

| # | Test | Status |
|---|---|---|
| D1 🔹 | Signaturprüfung: akzeptiert/verwirft (manipuliert, falscher Schlüssel, kaputtes Base64) | ✅ |
| D2 🔹 | Versionsvergleich numerisch, nicht als String | ✅ |
| D3 | Gestaffelter Rollout: Quote/Reihenfolge nach stabiler DeviceId | ✅ |
| D4 | Lockout nach N aufeinanderfolgenden Fehlschlägen | ❌ **Lücke** |
| D5 | Alter Swap-Durchlauf (Test-Port-Parallelinstanz, Peer-Bestätigung, Port-Übernahme, Alt-Deinstallation): **überholt**, der Ablauf ist nicht mehr vorgesehen (0012); der neue Weg (Update-Dienst, Rückweg) wird mit den E2E-Fällen und der Generalprobe aus AP 8 geprüft (#325) | ❌ **Nicht coded, absichtlich** — siehe `docs/handbuch/entwickler-alpha-testplan.md` Test 9 ("nur auf Wegwerf-VMs"), zu riskant/aufwändig für automatisierte Ausführung im jetzigen Stadium |

## E. UI-Erreichbarkeit & Bedienung (geplant, noch nicht coded)

Ziel-Tool: [FlaUI](https://github.com/FlaUI/FlaUI) (.NET-natives UI-Automation-Wrapper,
robuster als die rohen Koordinaten-Klicks, die in dieser Sitzung für die Bug-Verifikation
improvisiert wurden). Aufbau erst, wenn ein Bereich strukturell 2+ Versionen stabil war.

| # | Test | Aktuell |
|---|---|---|
| E1 | Dashboard: jeder Tab öffnet ohne Fehler | Manuell (`docs/handbuch/entwickler-alpha-testplan.md` Test 3) |
| E2 | Neues Profil ist sofort editierbar (Name/Text/Hotkey/Schwellwert befüllt) | Heute per Hand mit Screenshots verifiziert, siehe Chat-Verlauf 06.08. — guter erster FlaUI-Kandidat |
| E3 | Save-on-Blur aktualisiert sichtbar UND bleibt nach Fenster-Neustart erhalten | Manuell |
| E4 | Sender/Empfänger-Zuordnung per Klick | Manuell |
| E5 | Popup: erzwungener Vordergrund, auch über Vollbild-Anwendungen | Manuell (am wenigsten automatisierbar - Vollbild-Interaktion) |
| E6 | Popup: Raum/Raumnummer groß, Benutzername klein (Datenschutz-Vorgabe) | Manuell — **könnte aber schon jetzt günstig als reiner XAML/FontSize-Vergleich coded werden**, kein Live-UI nötig |
| E7 | Popup: "Schließen" bleibt bis Schwellwert-Erreichen deaktiviert | Manuell |
| E8 | Tray-Menü zeigt "Dashboard öffnen" nur bei Admin-Rolle | Manuell (heute per Screenshot stichprobenartig geprüft) |
| E9 | "Empfängerliste übertragen" nur aktivierbar, wenn gewählter Sender mindestens einen Empfänger hat | 07.08.2026 per Screenshot live verifiziert, siehe Chat-Verlauf — guter FlaUI-Kandidat |
| E10 | Sender-Auswahl bleibt erhalten, wenn währenddessen ein Empfänger (de-)markiert wird | 07.08.2026 live gefundener und gefixter Bug (WPF `ItemsSource=null`-Reload-Race), per Screenshot verifiziert - **hoher Regressions-Wert, da die Ursache strukturell ist (jeder ComboBox/ListBox-Reload-Reset), nicht nur dieser eine Klickpfad** |
| E11 | ConfigWindow "Meine Alarme" zeigt ein Profil, bei dem das eigene Gerät (direkt/Gruppe/Raum) selbst zu seinen Empfängern zählt | 08.08.2026 live gefundener und gefixter Bug (`ConfigWindowContext` fehlte `LoadOwnDevice`, das eigene Gerät fiel beim finalen Geräteliste-Abgleich in `RecipientResolver.ResolveRecipientsForSender` heraus - Profil verschwand komplett aus der Liste), per Screenshot verifiziert. Der WPF-Wiring-Teil selbst bleibt ungetestet (siehe Abschnitt "Warum nicht alles jetzt automatisieren"), aber die darunterliegende Resolver-Annahme ist seit 11.08.2026 durch drei coded Tests abgesichert (`RecipientResolver_IncludesSenderDevice_*`, `HaelpMi.Core.Tests/ModelsTests.cs`) |

## F. Ton-Wiedergabe (geplant, noch nicht coded)

Braucht eine virtuelle Audio-Loopback-Senke (z. B. VB-Cable) zur Aufnahme+Analyse, sonst
lässt sich "wurde wirklich etwas hörbar abgespielt" nicht von "NAudio hat keine Exception
geworfen" unterscheiden.

| # | Test | Aktuell |
|---|---|---|
| F0 🔹 | `PlayOnAllActiveDevicesAsync` kehrt in begrenzter Zeit zurück, hängt sich nie auf | ✅ (07.08.2026, `[Audio.Tests]` - Regressionstest für live gefundenen Hang: NAudios `SampleToWaveProvider` + `WasapiOut.Dispose()` blieben auf mind. einer Testumgebung unbegrenzt hängen, siehe Kommentar in `MultiDeviceAlarmPlayer.cs`. Seit 13.08.2026 in einem eigenen Projekt statt in `HaelpMi.Core.Tests` - spielt hörbar echten Ton ab, siehe README dort) |
| F1 | Ton wird beim Alarmempfang tatsächlich HÖRBAR abgespielt (Loopback-Aufnahme zeigt Audiopegel) | Manuell — F0 prüft nur "hängt nicht/wirft nicht", nicht "war wirklich etwas zu hören" |
| F2 | Ton wird auch bei stummgeschaltetem Standard-Windows-Ausgabegerät abgespielt (Mehrgeräte-Ausgabe, NAudio) | Manuell — der unsicherste Punkt im ganzen Testplan |
| F3 | Korrekter Ton je `IncomingSoundId` wird gewählt | Teilweise coded (`IncomingSoundCatalog_Resolve_FallsBackToFirstOption_ForUnknownId`), Wiedergabe selbst nicht |

## H. E2E (FlaUI auf PVE-VMs)

Projekt `tests/HaelpMi.E2E.Tests` (xUnit + FlaUI.UIA3), Workflow `.github/workflows/e2e.yml`.
Läuft auf bis zu drei Wegwerf-VMs auf pve-nzxt (A = Admin-Gerät, B und C = User-Geräte, Zuordnung in
`ci/e2e/geraete.json`), die vor jedem Lauf auf den Snapshot `clean-base` zurückgesetzt werden. Betrieb der Umgebung: `docs/betrieb.md`, Abschnitt
"E2E-Umgebung".

Vor jedem Test-Job laufen zwei Schritte gegen die Hintergrundlast der frisch zurückgesetzten VMs (Belege: Store- und Defender-Updates in Schüben nach dem Reset, `netsh` hängt im Update-Fenster):

- Updates-Ruhe (`ci/e2e/vm-updates-pause.ps1`, Entscheidung des Auftraggebers): hält Windows Update und die automatischen Store-App-Updates an. Es **ändert Einstellungen**: Dienste `wuauserv`, `UsoSvc`, `WaaSMedicSvc` gestoppt und deaktiviert, geplante Aufgaben unter `\Microsoft\Windows\WindowsUpdate\` und `\Microsoft\Windows\UpdateOrchestrator\` deaktiviert, Richtlinien `WindowsStore\AutoDownload=2`, `NoAutoUpdate=1`, `AUOptions=1`, `NoAutoRebootWithLoggedOnUsers=1`. Betroffen sind **nur die Wegwerf-VMs 9101–9103 und nur im Lauf**; der Reset auf `clean-base` zu Beginn des nächsten Laufs macht alles rückgängig. Defender-Einstellungen und Echtzeitschutz bleiben unverändert; Signaturen, die über den angehaltenen Windows-Update-Dienst kämen, laufen im Lauf nicht mehr nach. Mehrere geschützte Aufgaben (SYSTEM-eigen) und `WaaSMedicSvc` lassen sich nicht abschalten (Zugriff verweigert, im Protokoll vermerkt, kein Fehler). Fail-open mit Frist je Schritt; Protokoll `vm-updates-ruhe-<gerät>.txt` im Artefakt.
- Ruhe-Gate (`ci/e2e/vm-quiet-gate.ps1`, nur lesen und warten): ruhig, wenn CIM, CPU, `netsh` und die beobachteten Prozesse unauffällig sind **und** 2 min am Stück kein Windows-Update-Prozess (TiWorker, TrustedInstaller, WaaSMedicAgent, MoUsoCoreWorker) und kein Store-Installationsprozess läuft; längstens 20 min, danach Warnung und weiter. Protokoll `vm-ruhe-<gerät>.txt`.

Updates-Ruhe bleibt auch dann als Absicherung, wenn der Snapshot `clean-base` erneuert wird.

| # | Test | Gerät | FR-Bezug |
|---|---|---|---|
| T1 | Installation wie beim Kunden per Doppelklick über den Assistenten (`InstallerAssistent`, seit #259; erkennt die Knöpfe über ihren Namen unabhängig vom UIA-Typ, ein Fehlschlag nennt die letzten Schritte: gefundene Fenster, Seiten, Klicks und bei einer Seite ohne erkannten Weiter-Knopf ihre Bedienelemente): auf A zuerst die Pflichtfeld-Meldungen der Raum-Seite, dann Raum und Raumnummer eintragen, „Installieren“, auf der Fertig-Seite ist der Haken „Dashboard öffnen“ (A) bzw. „HälpMi Konfiguration öffnen“ (B, C) gesetzt und öffnet das Fenster; beim Update auf C läuft der alte Agent weiter und die Lizenz wird nicht neu hingelegt; jedes andere Fenster des Installers macht T1 rot, ein Laufzeitfehler mit Marke `[T1A]`. Auf C ist es das Update vom Kundenstand aus T30 (keine Raum-Seite). Mit `produkt_ref` weiter still mit vorab geschriebener `settings.json` (`Altstand.Kundenweg`; das Kürzel mit Marke, z. B. `T1A`, genügt). Geprüft werden: Programmordner mit `HaelpMi.Notify.exe` (Dateibeschreibung „Arbeitsplatz-Dienst“, Agent nicht, #232), ProgramData, Rolle in `deployment.json`, unveränderte DeviceId/Raum in `settings.json`, Startmenü-Verknüpfung, geplante Aufgabe, Agent läuft; eingehende Firewall-Programmregel „HälpMi Agent“, nur A zusätzlich „HälpMi Konfiguration“, beide laut Setup-Log vor dem ersten HälpMi-Start angelegt; keine Inbound-Block-Regel mit HälpMi-Programmpfad (#222); `agent.log` liegt neben `crash.log`, jede Zeile ist JSON mit Zeit (mit Zone), Stufe, Prozess, Modul und Meldung, der Start steht als INFO darin, DEBUG ist aus (#227). Mit `produkt_ref` laufen die Firewall- und Log-Prüfungen nur ab ihrer Einführungsversion (siehe „Altstände“) | A, B, C | FR-3, FR-4, FR-34, FR-35, FR-37, NFR-2 |
| T2 | Verknüpfung "HälpMi Dashboard" öffnet das Admin-Dashboard ohne neuen `crash.log`-Eintrag | A | FR-4 |
| T3 | Selbsttest: Alarmfenster im Vordergrund mit "Raum (Nummer)", "Bin unterwegs", Schließen erst danach aktiv | A | FR-27, FR-40, FR-51 |
| T4 | Discovery: die Gegenseite steht nach spätestens 60 s mit Adresse in `devices.json` | A, B | – |
| T5 | Alarm per Hotkey von A an B: Banner auf A, Popup auf B mit Raum von A (Latenz wird gemessen), Rückmeldung von B, "Empfangen: 1 von 1" auf A. Seit #238 muss A "Empfangen: 1 von 1" binnen 8 s nach dem Hotkey zeigen (spätestens mit der zweiten Welle, `ZweiGeraete.QuittungFrist`), Messwert in `out\t5-latenz-a.txt` | A, B | FR-40, FR-50, FR-51, FR-53 |
| T6 | Zwei Alarm-Profile über das Dashboard (UI-Automation): P1 A an B, Schwelle 1; P2 B an Gruppe mit A, Schwelle 2. Jeder Hotkey erreicht nur die eigenen Empfänger, auf einem Nicht-Sender löst er nichts aus (kein Banner, #232), Schwelle 2 hält Schließen gesperrt, bis B abbricht | A, B | FR-50, FR-51 |
| T7 | Config-Sync: A ändert Name, Schwelle und Hotkey von P2, B übernimmt ohne Neustart (Version, Audit-Zeile, "Meine Alarme"; Latenz wird gemessen), altes Kürzel wirkungslos, neues wirkt. Das neue Kürzel nutzt die Sondertaste `^` und muss unter „Meine Alarme“ mit ihrem Zeichen laut Tastaturlayout stehen, nicht als „VK 0x…“ (#285) | A, B | – |
| T8 | Gerät B im Dashboard deaktivieren: B empfängt nicht (auch nicht bei Direktversand am Filter von A vorbei; A zeigt für P1 mit B als einzigem Empfänger sofort das Popup „Kein Empfänger eingestellt!“ ohne Zähler und „Abbrechen“, das sich selbst ausblendet) und sendet nicht, Toast und Hinweis auf B; nach dem Aktivieren steht B in `devices.json` von A auf `LicenseOverride` None (#180) und beide Richtungen gehen wieder. Solange B deaktiviert ist, fehlt es in der Sender-, Empfänger- und Gruppenauswahl des Dashboards und unter „Meine Alarme“ auf A (Marke `[T8D]`), die gespeicherte Zuordnung A an B bleibt und B erscheint nach dem Aktivieren wieder (#296) | A, B | – |
| T9 | Lizenz in fünf Stufen, Dateiwechsel jeweils mit gestoppten Agents auf beiden Geräten (sonst Übernahme per Gossip). L1 ohne Lizenz: A Erinnerungs-Toast, Banner, Bearbeitung gesperrt, Selbsttest geht; B Sperr-Toast, Hotkey nur mit Hinweis, Direktversand unbestätigt. L2 Import im Dashboard ohne Neustart: Toast weg, Bearbeitung frei, B übernimmt per Gossip (Latenz wird gemessen), Alarm A an B. L3 läuft in 10 Tagen ab: Warnung ohne Sperre, Alarm geht, "Später erinnern" hält über einen Neustart. L4 abgelaufen: Alarme in beide Richtungen (Soft-Expiry), A Toast und Sperre (A öffnet das Dashboard dafür über „Dashboard öffnen“ im Toast, der Toast schließt sich), B Hinweis-Toast „Lizenz … abgelaufen … Alarme weiter“ (#181). L5 gültige Lizenz zurück | A, B | – |
| T10 | Regression #136, `zyklen` Durchläufe (Default 25) mit eigenem Profil A an B (Schwelle 1, Config-Version 5000). Variante N: "Bin unterwegs" mit Versatz von -400 bis +400 ms zur nächsten Repeat-Welle (Phase aus den ms-Zeitstempeln "alarm received" in `audit.log` von B), sofort schließen, 8 s auf ein zweites Fenster achten. Variante W: A schickt nach dem Schließen dieselbe Session per `AlarmSender` noch einmal (Nachwelle), B beobachtet 8 s. Ergebnis je Zyklus in `out\r136-<Agent-Version>.csv`, Quoten in `r136-zusammenfassung.json`. Rot (Marke `[T10W]`), wenn W ein zweites Fenster zeigt, auch mit `produkt_ref`; rot ohne Marke, wenn alle Nachwellen übersprungen wurden; Gegenprobe auf dem Altstand als Negativtest mit `ERWARTET_ROT=T10W` | A, B | – |
| T11 | Discovery mit drei Geräten: A und B kennen C, C kennt A und B (je nach spätestens 60 s mit Adresse in `devices.json`) | A, B, C | – |
| T12 | Alarm per Hotkey von A an B und C mit Schwelle 2 (eigenes Profil, Config-Version 1100): Popup auf B und C mit Raum von A. B meldet "Bin unterwegs", Schließen bleibt auf B 5 s gesperrt, C zeigt "noch 1". Nach der Meldung von C wird Schließen auf beiden frei; A zeigt beide Räume unter "Auf dem Weg" und "Empfangen: 2 von 2". Danach beendet C seinen Agent | A, B, C | FR-47, FR-50, FR-51, FR-53 |
| T13 | Regression #182: eigenes Profil A an B (Schwelle 1, Config-Version 6000), kein "Bin unterwegs". Nach "Empfangen: 1 von 1" auf A beendet B seinen Agent, A beobachtet das Banner 15 s lang. Rot, wenn trotz mindestens einer weiteren, unquittierten Welle (`audit.log` von A) ein anderer Text als "Empfangen: 1 von 1" erscheint; danach startet B den Agent wieder | A, B | FR-14, FR-53 |
| T14 | Regression #183: A mit `lizenz.json`, B mit `lizenz-abgelaufen-neuer.json` (später ausgestellt, abgelaufen); B startet nach A neu, damit Boot-Call und Antwort die Lizenzen austauschen. A behält die gültige Lizenz (kein "Lizenz von Peer" im `audit.log`), B übernimmt sie binnen 60 s. Danach beide wieder `lizenz.json` | A, B | – |
| T15 | Regression #133: A deaktiviert B im Dashboard, das Banner "Lizenzkontingent überschritten" bleibt 10 s aus; B zeigt den Sperr-Toast mit Grund "Gerät deaktiviert" (Titel und Text je Sperrgrund aus `LicenseBlockTexts`). A aktiviert B danach in einem neu geöffneten Dashboard wieder, der Toast auf B ist weg | A, B | – |
| T16 | Regression #180: A deaktiviert B im Reiter "Geräte / Updates", wartet, bis B `ForceDisabled` übernommen hat, und aktiviert es wieder. Rot, wenn B danach in `devices.json` von A nicht auf `LicenseOverride` None steht (vor dem Fix: ForceEnabled, B umgeht dann das Kontingent). B prüft, dass es None per Gossip in `settings.json` übernimmt | A, B | – |
| T17 | Regression #181: A und B bekommen aus `lizenz-kurz/` die Lizenz, die als nächste, aber frühestens 3 min später abläuft (gleiche Ausstellungszeit wie `lizenz.json`). A schließt den Start-Toast „läuft in 0 Tag(en) ab“. Rot, wenn ohne Agent-Neustart bis 60 s nach dem Ablauf auf A kein Toast „Lizenz seit … abgelaufen“ bzw. auf B kein Hinweis „… abgelaufen … Alarme weiter …“ erscheint. Danach beide wieder `lizenz.json` | A, B | – |
| T18 | Regression #136 mit drei Geräten, `zyklen` Durchläufe: A alarmiert B und C mit Schwelle 2 (eigenes Profil, Config-Version 1200). B und C klicken "Bin unterwegs" wie in T10 Variante N mit demselben Versatz von -400 bis +400 ms zur nächsten Repeat-Welle (je eigene Wellenphase), schließen sofort, sobald frei, und achten 8 s auf ein zweites Fenster; keine Nachwelle. Läuft nach einem Neustart eines Empfängers der Alarm noch, bricht A ihn ab. Ergebnis je Empfänger in `out\r136-drei-<b\|c>-<Agent-Version>.csv` und `r136-drei-<b\|c>-zusammenfassung.json`. Rot (Marke `[T18F]`), wenn ein zweites Fenster erscheint, Schließen nicht frei wird oder das Fenster offen bleibt, auch mit `produkt_ref`. Danach beendet C seinen Agent wieder | A, B, C | FR-47, FR-50, FR-51 |
| T19 | Regression #136 "Mehrfach-Nachwelle", `zyklen` Durchläufe, Trait `Teil=MehrfachNachwelle` (zusätzlich zu `Teil=DreiGeraete`): A alarmiert B und C mit Schwelle 2 (eigenes Profil, Config-Version 1300). B und C klicken sofort "Bin unterwegs" und "Schließen", sobald frei. Danach schickt A per `AlarmSender` 3 bis 5 weitere Wellen derselben Session an beide, jeweils nach 0,5 bis 2 s (zufällig, pro Zyklus reproduzierbar). B klickt jedes wieder erscheinende Fenster sofort erneut weg ("Bin unterwegs", "Schließen", wie beim Kunden), C zählt nur. Gezählt wird je Zyklus und Empfänger die Zahl der verschiedenen Alarmfenster (Fenster-Handles, erwartet 1) und, ob "Bin unterwegs" wieder aktiv war (Rücksetzung); beobachtet wird bis 3 s nach der letzten Nachwelle. Ergebnis in `out\r136-mehrfach-<b\|c>-<Agent-Version>.csv` und `r136-mehrfach-<b\|c>-zusammenfassung.json`. Rot (Marke `[T19F]`) bei mehr als einem Fenster, einer Rücksetzung, nie freiem Schließen oder offen gebliebenem Fenster, auch mit `produkt_ref`; rot ohne Marke, wenn in einem Zyklus keine Nachwelle ankam (`alarm received` im `audit.log`, Messung sagt nichts aus). Danach beendet C seinen Agent wieder | A, B, C | FR-50, FR-51 |
| T20 | Regression #177, Wiederholungstakt (Trait `Bereich=R177`): eigenes Profil A an B (Schwelle 1, Config-Version 6100), B startet seinen Agent vorher neu, der Alarm ist also sein erster Empfang. B misst die Abstände der ersten drei Wellen (`alarm received` im `audit.log`) und die Dauer einer UI-Automation-Abfrage am frisch geöffneten Alarmfenster, beendet dann seinen Agent. A beobachtet danach 20 s lang die Wellen ohne Quittung (`alarm sent`). Rot, wenn ein Abstand über 6 s liegt, A in 20 s weniger als 3 Wellen sendet oder die UIA-Abfrage länger als 2 s dauert. Ergebnisse in `out\t20-takt-a.txt` und `out\t20-takt-b.txt`. Vor dem Fix: erste Welle nach Agent-Start 6,3–6,8 s, ohne Quittung 15 s (Quittungs-Timeout + Relay-Timeout + Pause) | A, B | FR-50 |
| T21 | Regression #176 (Trait `Bereich=R176`, Priorität 25, direkt nach T1): Selbsttest auf A ohne Alarm-Profil. Erwartet eine Meldung des Einstellungsfensters mit Grund („Alarm-Profil“) und Lösungsweg („Dashboard“), kein Alarmfenster; „Ja“ öffnet das Admin-Dashboard. Rot, wenn keine Meldung erscheint (vor dem Fix: nichts passiert) | A | FR-27 |
| T22 | Regression #41 (Trait `Bereich=R41`, Priorität 155, nach T17): eigenes Profil ohne Empfänger für A (Config-Version 1400), A drückt das Tastenkürzel. Erwartet nach Owner-Entscheidung 29 (Entwurf B2) das Sender-Popup sofort mit „Kein Empfänger eingestellt!“, den Hinweis „Info: Ein Admin muss im Dashboard Empfänger für dieses Profil einrichten.“ (`NoRecipientsText`), keinen Zähler und kein „Abbrechen“; das Popup blendet sich nach einigen Sekunden selbst aus; 12 s nach dem Drücken genau eine Welle im `audit.log` (keine Wiederholung). Rot, wenn kein Popup erscheint (vor #41) oder es „Alarm nicht zugestellt“ meldet (vor #232). Die Windows-Benachrichtigung nach ~30 s prüft der Handtestplan | A | FR-50, FR-53 |
| T23 | Regression #73 (Trait `Bereich=R73`, Priorität 158, nach T22): eigenes Profil A an B (Schwelle 1, Config-Version 7000). B beendet seinen Agent; A setzt mit gestopptem Agent die Adresse von B in `devices.json` auf eine nie vergebene Adresse (192.0.2.73) und startet neu. A löst aus, erst danach startet B seinen Agent und meldet per Boot-Call die aktuelle Adresse. Rot, wenn A nicht rechtzeitig "Empfangen: 1 von 1" zeigt bzw. auf B kein Alarmfenster erscheint (Fristen 90 s bzw. 45 s nach dem Start von B; vorher lief die ganze Session an die beim Auslösen gespeicherte Adresse). Danach bricht A ab, B startet den Agent neu | A, B | FR-14, FR-22 |
| T24 | Regression #222 (Trait `Bereich=R222`, Priorität 160): vor einer Reparatur-Installation des Admin-Installers zwei lokale Inbound-Block-Regeln anlegen, eine für `HaelpMi.Agent.exe` im Programmordner, eine Kontrollregel für eine gleichnamige `.exe` außerhalb. Nach der Reparatur ist die erste weg, die Kontrollregel noch da, die Allow-Regeln „HälpMi Agent“ und „HälpMi Konfiguration“ sind vorhanden, das Setup-Log zeigt das netsh-Löschen nach Programmpfad (`delete rule name=all dir=in program=…HaelpMi.Agent.exe`, Rückgabecode 0) und keine Zeile zur Kontrollregel. Das Löschen nach Pfad entfernt auch eine Allow-Regel, die der Installer danach neu anlegt; die CI „Installer-Lebenszyklus“ prüft zusätzlich die Reparatur mit Block-Regeln für Agent und Konfiguration, einer fremden Block-Regel und einer ausgehenden Regel (beide bleiben). Läuft nach allen übrigen Tests außer T27 (die Reparatur startet den Agent neu), braucht T1 | A | – |
| T25 | Regression #229 (Trait `Bereich=R229`, Priorität 12, direkt nach T1): Im Setup-Log der Erstinstallation aus T1 stehen „Installationsdatei …: settings.json“, „…: installed-by.json“ und „…: deployment.json“ vor dem ersten [Run]-Start von Agent oder Konfiguration, die Dateien liegen danach vor, und der vom Installer gestartete Agent lief in der Sitzung des Tests und zeigte bis 5 s nach dem Installer-Ende kein Fenster „HälpMi - Installation unvollständig“ (in T1 festgehalten; ohne Agent in der eigenen Sitzung ist das nicht prüfbar und T25 rot). Rot, wenn das Fenster da war, eine Zeile fehlt oder erst danach kommt (vor dem Fix schrieb der Installer die Dateien erst in `ssPostInstall`, der Agent brach beim ersten Start mit „Installation unvollständig“ ab). Ändert nichts am Gerät, braucht T1 | A, B, C | FR-35 |
| T26 | Regression #238 (Trait `Bereich=R238`, Priorität 159, nach T23): eigenes Profil A an B (Schwelle 1, Config-Version 7100). B schaltet das Betriebs-Log auf DEBUG und startet seinen Agent neu, der Alarm ist also sein erster Empfang. B prüft zwei Zeiten getrennt: die Zeit vom ersten „Alarm empfangen.“ bis „Popup sichtbar“ und „UI-Thread frei“ (Zeitstempel im Betriebs-Log des Agents, gleiche Vorgangs-ID), und die Zeit vom eigenen `alarm received` im `audit.log` bis das Alarmfenster per UI-Automation gefunden, sein Text lesbar und „Bin unterwegs“ aktiv ist (beides Uhr von B). A misst die Zeit vom Hotkey bis "Empfangen: 1 von 1". Rot, wenn eine Produktzeit über 2 s liegt, die UIA-Bedienbarkeit über 10 s oder A die Quittung nicht binnen 8 s zeigt. Messwerte (Stand #238): Log-Zeiten 0,32–0,78 s; UIA-Bedienbarkeit 2,8–3,5 s in Teilläufen, 6,0 s in der vollen Suite bei 0,44 s Log-Zeit. Die Differenz entsteht nach „UI-Thread frei“ beim ersten Automation-Aufbau (UIA-Peers im Agent und Abfragen von FlaUI), deshalb hat die UIA-Grenze mehr Puffer; beide Grenzen liegen deutlich unter dem Fehlerbild (vor dem Fix: Fenster bis ~24 s ohne Reaktion, keine Quittung, weil Ton und Vordergrund-Broadcast Quittung bzw. UI-Thread blockierten). Ergebnisse in `out\t26-latenz-a.txt`, `out\t26-latenz-b.txt`, Zeitmessungen des Empfangspfads in `out\t26-betriebslog-b.txt`. Danach stellt B die vorherige Log-Stufe wieder her (wirkt ab dem nächsten Agent-Start); schlägt T26 auf B fehl, startet B den Agent neu, damit kein Alarmfenster offen bleibt | A, B | FR-9, FR-13 |
| T27 | Regression #254 (Trait `Bereich=R254`, Priorität 170, nach T24, danach auf A nur noch T38): Erstinstallation ohne vorab geschriebene `settings.json`. A deinstalliert still (entfernt auch `%ProgramData%\HaelpMi`), wartet dabei auf das Ende der zweiten Phase des Deinstallers („Log closed.“ im Deinstallations-Log; `unins000.exe` selbst kehrt vorher zurück) und führt den Admin-Installer interaktiv per UI-Automation durch, ohne die Seitenfolge festzuschreiben (nach jedem Klick wartet er auf den Seitenwechsel): Auf der Raum-Seite trägt er Raum („<Raum> T27“) und Raumnummer ein, sonst klickt er „Weiter“, „Installieren“ bzw. „Fertigstellen“. Nur dieser Fall erreicht `WriteSettingsJson`/`GenerateDeviceId` im Installer, T1 schreibt `settings.json` vorab. Erwartet: kein Dialog des Installers, Exit-Code 0, im Setup-Log keine Laufzeitfehler und „Installationsdatei geschrieben: settings.json“ bzw. „…: deployment.json“, `settings.json` mit DeviceId im Format 8-4-4-4-12 (Hex), eingegebenem Raum und Rolle Admin, `deployment.json` mit Rolle Admin. Danach legt A `lizenz.json` wieder hin und startet den Agent rechtelos wie nach T24. Rot mit Marke `[T27A]`, wenn der Installer einen Laufzeitfehler zeigt oder ins Setup-Log schreibt (vor dem Fix: „Access violation … combase.dll“, wenn mit Inno Setup ≥ 7.1 gebaut); jedes andere Fenster des Installers neben dem Assistenten (z. B. eine Pflichtfeld-Meldung) macht T27 ohne Marke rot. Auf dem Altstand bleibt der Absturz in etwa jedem achten Lauf aus: Ein Teil der GUID wird als Pufferlänge gelesen, ist er negativ, scheitert `StringFromGUID2` ohne Speicherzugriff, und nach drei Fehlversuchen schreibt der Installer eine ebenfalls gültige Ersatz-ID. Ein Negativtest mit `ERWARTET_ROT=T27A` ist deshalb nicht in jedem Lauf rot. Gibt A eine neue Geräte-ID und entfernt alle Daten, deshalb als letzter Test | A | FR-3, FR-37 |
| T28 | Stille Erstinstallation ohne `settings.json` (Trait `Bereich=Installer`, Priorität 5, vor T1): `/VERYSILENT` zeigt die Meldung „nicht unbeaufsichtigt (silent)“, „OK“ beendet den Installer mit Exit-Code ≠ 0; mit `/SUPPRESSMSGBOXES` muss er ohne Meldung ebenso enden. Danach ist nichts installiert (kein Programmordner, keine `settings.json`). Zeigt er trotz `/SUPPRESSMSGBOXES` die Meldung, beantwortet T28 sie (damit kein Installer T1 stört) und wird rot mit Marke `[T28S]`: eine Softwareverteilung bliebe dort stehen | B | FR-37 |
| T29 | Reparatur per Doppelklick (Trait `Bereich=Installer`, Priorität 165, nach T24): gleicher Installer erneut, Rückfrage „Reparatur?“ mit „Nein“ ändert nichts und der Agent läuft weiter; mit „Ja“ ohne Raum-Seite, Haken auf der Fertig-Seite öffnet das Dashboard, Geräte-ID und Raum bleiben, Marke `[T29A]` bei einem Laufzeitfehler. Danach startet A den Agent rechtelos neu | A | FR-35 |
| T30 | Kundenstand installieren (Trait `Bereich=Basis`, Priorität 5, vor T1): User-Installer v0.46.1 (im Build-Job mit Inno Setup 7.0.2 und derselben Kunden-Gruppen-ID gebaut, Artefakt `installer-kundenstand`) per Assistent mit Raum-Seite, Marke `[T30A]`; Lizenz hinlegen, Agent starten. T1 ist auf C danach das Update. Nur ohne `produkt_ref` | C | FR-35 |
| T31 | Update-Ergebnis und Downgrade (Trait `Bereich=Basis`, Priorität 13, nach T1): Agent mit neuer Version, genau ein Agent-Prozess, Geräte-ID, Raum und Lizenz unverändert; der Kundenstand-Installer danach zeigt „Eine neuere Version von HälpMi“, „OK“ bricht mit Exit-Code ≠ 0 ab, nichts geändert. Danach stellt T31 immer den aktuellen Stand wieder her, auch wenn er rot ist (ging der Downgrade durch, installiert der aktuelle Installer still darüber, Agent rechtelos neu); scheitert das, Marke `[T31W]` | C | FR-35 |
| T32 | Deinstallation über das Startmenü (Trait `Bereich=Installer`, Priorität 175): „HälpMi entfernen“, Frage nach den Einstellungen mit „Nein“ (Programm, Aufgabe, Verknüpfung weg, `settings.json` bleibt), Neuinstallation per Assistent ohne Raum-Seite mit gleicher Geräte-ID; dann Deinstallation mit „Ja“ (Datenordner und Firewall-Regeln weg) und Neuinstallation mit Raum-Seite, Marke `[T32A]`. Danach Lizenz und Agent wie vorher | B | FR-35, FR-37 |
| T33 | Tray-Symbol und Startmenü (Trait `Bereich=Bedienung`, Priorität 161): Doppelklick auf das Symbol (auch im Überlauf „Ausgeblendete Symbole“) öffnet die Einstellungen, Kontextmenü „HälpMi konfigurieren“, „Dashboard öffnen“ nur auf A, „Über HälpMi“ zeigt die Version des Agents und schließt mit „Schließen“; auf B zusätzlich die Startmenü-Verknüpfung | A, B | FR-4 |
| T34 | Einstellungsfenster (Trait `Bereich=Bedienung`, Priorität 162): Klick ins Raum-Feld zeigt den Hinweis, „Verstanden“ schließt ihn; geänderter Raum wird beim Verlassen gespeichert („Gespeichert …“), ein leeres Feld nicht; Eingangston wechseln; „Erneut suchen“ ohne Fehlermeldung; „Admin-Dashboard öffnen“ nur auf A. Raum und Ton werden über die Oberfläche zurückgesetzt | A, B | FR-27, FR-37 |
| T35 | Dashboard, Profile und Gruppen (Trait `Bereich=Bedienung`, Priorität 163): eigenes Profil und eigene Gruppe, Alarmtext, Raum als Sender und Raum als Empfänger, Gruppe als Sender mit B als Empfänger, Anzeige „Nutzer / Gerät / Beides“, „Empfängerliste übertragen“ mit „Abbrechen“ und mit „Auswahl übernehmen“, „Rückgängig“; zum Schluss Profil und Gruppe löschen (Profil zuerst mit „Abbrechen“ in der Rückfrage: es bleibt; dann bestätigt). Jede Änderung wird in `shared-config.json` geprüft. Der Klick auf die Sender-Gruppe gilt erst, wenn „Empfängerliste übertragen“ gesperrt wird (die Gruppe hat noch keine Empfänger); bleibt das nach zwei Klicks aus, wird T35 rot und nennt Klickpunkt, das Element dort und die Bedienelemente der Listen. Dasselbe Muster gilt für den Empfänger-Raum, den Empfänger B und den Wechsel zurück auf Raum A vor dem Übertragen (erst ein Nutzer ohne Empfänger, der den Knopf sperrt, dann Raum A, der ihn wieder freigibt). Der Ziel-Klick im Übertragen-Modus schaltet nur eine Markierung um und wird nicht wiederholt; schlägt „Auswahl übernehmen“ fehl, nennt die Meldung seinen Klickpunkt und den Listenzustand | A | FR-50 |
| T36 | Reiter „Geräte / Updates“ (Trait `Bereich=Bedienung`, Priorität 164): Notiz zu B (lokal in `devices.json`), „User-Installer exportieren“ legt genau eine `.exe` im Downloads-Ordner ab, „Ordner öffnen“ im Hinweis öffnet den Explorer; „Lizenz einspielen“ mit ungültigem Schlüssel zeigt „nicht als Lizenzschlüssel erkannt“, „Abbrechen“ schließt, danach mit gültigem Schlüssel | A | – |
| T37 | Gerät markieren und löschen (Trait `Bereich=Bedienung`, `Teil=DreiGeraete`, Priorität 299 auf A, 300 auf C: nach den Update-Fällen T49 bis T52, weil C sie als Gegenstelle braucht): A markiert C als deinstalliert, C zeigt „Jetzt deinstallieren“; Markierung aufheben, der Hinweis verschwindet; erneut markieren, C deinstalliert über den Knopf im Hinweis (Daten entfernen „Ja“); A löscht C, C ist aus `devices.json` verschwunden. C wartet dafür bis zu 90 min auf A | A, C | – |
| T38 | Rollenwechsel (Trait `Bereich=Installer`, Priorität 180, letzter Test auf A): vollständig deinstallieren, User-Setup frisch, Admin-Setup per Assistent darüber; Haken „Dashboard öffnen“, Tray, Startmenü (auch bei offenem Einstellungsfenster) öffnen das Dashboard, die Einstellungen nennen „Admin“. Danach User-Setup darüber: kein Dashboard, Rolle „User“. Geräte-ID und Raum bleiben, Marke `[T38A]` | A | FR-28, FR-33, FR-35 |
| T39 | Tastenkürzel-Feld (Trait `Bereich=Bedienung`, Priorität 166, nur A): eigenes Profil mit Strg+Alt+^ und A als Sender; das Kürzel löst außerhalb des Felds aus, im Feld nicht (Marke `[T39A]`) und bleibt eingetragen; nach der Eingabe verlässt das Feld den Eingabemodus selbst, danach und nach dem Ende des Dashboards mit Fokus im Feld löst es wieder aus (#295) | A | – |
| T66 | Dashboard, „Rückgängig“ nur für den gewählten Eintrag (Trait `Bereich=Bedienung`, Priorität 167, #490): zwei eigene Gruppen und ein eigenes Profil; Gruppe 1, dann Gruppe 2, dann das Profil umbenennen; „Rückgängig“ bei Gruppe 1 nimmt nur deren Umbenennung zurück, „Rückgängig“ beim Profil nur die des Profils; das Namensfeld zeigt danach den alten Namen, und Betreten und Verlassen speichert nichts Neues. Zum Schluss alles löschen. Negativtest auf dem Stand vor dem Fix: `produkt_ref=fc309e458204bb00f80de9eee04f659440386ac4`, `erwartung=negativ`, `erwartet_rot=T66`, `filter=Bereich=Basis\|FullyQualifiedName~T66_` | A | FR-50 |
| T40 | Downgrade mit dem aktuellen Installer (Trait `Bereich=Installer`, Priorität 168, nach T29, vor T27): Die Registry meldet für die Dauer des Tests die installierte Version 99.0.0. Der Installer zeigt „Eine neuere Version von HälpMi“ und endet mit Exit-Code ≠ 0; still mit `/SUPPRESSMSGBOXES` endet er ohne Meldung mit Exit-Code ≠ 0 und dem Grund im Setup-Log. Beide Male bleiben Version, Geräte-ID und Raum, der Agent läuft weiter. Danach steht die echte Version wieder in der Registry. Deckt #267 ab; T31 prüft dagegen den Installer des Kundenstands 0.46.1: Er enthält den Fehler selbst und bricht nur ab, weil der aktuelle Installer die Version zusätzlich unter `…\Uninstall\{{4B6C…}_is1` hinterlegt | A | FR-28 |
| T41 | Schlüssel und Ausweise (Trait `Bereich=Migration`, Priorität 14, nach T1): Geräteausweis (A zusätzlich Admin-Ausweis) passt zu Schlüssel, Geräte-ID und Kundengruppe, auf A ist das Dashboard an die SID der angemeldeten Person gebunden, auf C gibt es keinen Admin-Ausweis, kein Beitrittsschlüssel (`*.p8`) liegt auf dem PC. Auf C ist das der Stand nach dem Update von 0.46.1. Dieselben Prüfungen laufen in T29 (Reparatur behält beide Schlüssel) und T38; dieselbe Funktion prüft auch, dass `Lizenzen\THIRD-PARTY-NOTICES.txt` und `Lizenzen\THIRD-PARTY-NOTICES-dotnet.txt` im Programmordner liegen (#396, nur ohne `produkt_ref`); T32 prüft, dass der Schlüssel bei „Einstellungen behalten“ bleibt; T27, T32, T38 und T42, dass er nach der Deinstallation mit Daten weg ist. Braucht T1 | A, C | – |
| T42 | Migration vom Kundenstand, Admin zuerst (Trait `Bereich=Migration`, `Teil=ZweiGeraete`, Priorität 185 auf A nach T38, 180 auf B nach T32): A und B deinstallieren mit Daten und beginnen mit 0.46.1 und einer gemeinsamen Konfiguration (Version 9000). Alarm A → B mit „Bin unterwegs“ in jedem Zwischenstand: beide alt, A aktualisiert, beide aktualisiert. Nach jedem Update sind Geräte-ID, Raum, Lizenz und Konfiguration unverändert und die Ausweise gültig. Für 0.46.1 legt der Test Firewall-Freigaben für Agent und Dashboard (`HaelpMi.Config.exe`) an, entfernt vorher übrig gebliebene Block-Regeln einer abgebrochenen Windows-Abfrage, prüft die Regeln vor und nach der Installation des Kundenstands und entfernt sie vor dem Update (Bezug T38: dort scheiterte ein Kundenstand-Umstieg an einer Abfrage für `HaelpMi.Config`) Marke `[T42A]`. Nur ohne `produkt_ref` | A, B | FR-35 |
| T47 | Zulassung (Trait `Bereich=Vertrauen`, `Teil=ZweiGeraete`, Priorität 54 auf A, B und C, nach T11, vor T12): Der Kundenweg des Vertrauensmodells, einmal je Lauf. A bestätigt im Dashboard die vorhandene unsignierte Konfiguration (Erstbestätigung, alle fünf Listen aufklappen, „Diese Einstellungen übernehmen“) und lässt B (und C) über „Alle zulassen“ zu. B und C warten, bis die signierte Konfiguration mit ihrer Zulassung per Config-Sync da ist. Danach gilt im Lauf nur noch die signierte Konfiguration; die Testprofile aller übrigen Tests signiert A mit seinem echten Admin-Schlüssel (Kern-Weg `ConfigSyncService`), B und C holen sie per Sync. Vor T47 (T5) und nach der Neuinstallation vom Kundenstand (T42) schreiben die Geräte weiter den unsignierten Altbestand (`vorErsterSignatur`), den die Erstbestätigung übernimmt bzw. der Migrationsstand 0.46.1 kennt | A, B, C | – |
| T48 | Reiter „Geräte / Updates“ im Dashboard (Trait `Bereich=Bedienung`, Priorität 169): Updatekarte und Geräteliste stehen in einem Reiter, einen Reiter „Updates“ gibt es nicht, „Sicherheitsliste einlesen“ öffnet das Einlese-Fenster, Esc schließt es. Deckt #324 AP 7 (Bedienung); Freigeben und Update einlesen brauchen ein signiertes Paket und sind Handtest | A | – |
| T43 | Gefälschte Konfiguration und Deaktivierung (Trait `Bereich=Angriff`, Priorität 55, nur A und B, nach T47): B beendet seinen Agent, bietet A über einen echten Boot-Call eine „neuere“ Konfiguration an (Version 999000, Epoche der Vertrauensliste) und beantwortet den Abruf von A auf Port 51503 mit einer Konfiguration, die B selbst mit seinem Geräteschlüssel und Geräteausweis (User-Rolle) signiert hat (`AttackSupport`, Umschlag ohne die Schutzprüfungen des Erstellers). Im selben Boot-Call: der alte Weg (Gossip-Eintrag mit Deaktivierung und „deinstalliert“ für A und C, Selbstbericht „deinstalliert“ von B) und eine echte, aber für A ausgestellte signierte Abmeldung. Erwartet: A ruft ab und lehnt ab (`audit.log`: „Konfiguration von device=… abgelehnt (…)“ und „Abmeldung von device=… abgelehnt“), `settings.json` (Removed, LicenseOverride, übernommene Version und Epoche), `shared-config.signiert` (Hash) und die Einträge von B und C in `devices.json` bleiben unverändert. Gegenprobe: A signiert über den Kern-Weg die Deaktivierung von B, B übernimmt `LicenseOverride=ForceDisabled`; danach Aktivieren. Ein Negativtest auf dem Stand vor AP 4 (v0.48.33) muss rot werden. Marken `t43-…` | A, B | – |
| T44 | Replay einer alten Konfiguration (Trait `Bereich=Angriff`, Priorität 59, A und B): B sichert seine signierte Konfiguration (alter Stand), A signiert einen zweiten Stand, B übernimmt ihn. Dann beendet B seinen Agent und bietet A den alten, gültig signierten Umschlag mit hoher angekündigter Version an. Erwartet: A ruft ab und lehnt mit „abgelehnt (Veraltet)“ ab, Stand und Datei von A bleiben. Danach legt B den alten Umschlag auf die Platte und startet den Agent: der übernommene Stand in `settings.json` sinkt nicht. Gegenprobe: A signiert einen dritten Stand, B ersetzt die alte Datei (gleicher Hash wie auf A) und zeigt die Profile des dritten Stands. Der Fall „frisch installierter PC nimmt den alten Stand an“ ist nur als Unit-Test abgedeckt (`SignierteKonfigurationNetzTests`); T7 (Config-Sync) bleibt anzupassen, sobald er auf den signierten Weg umgestellt wird. | A, B | – |
| T56 | Alarm während der Verteilung, Stellvertreter (Trait `Bereich=Verteilung`, Priorität 95 nach T9 und vor T10, weil der Test die Profile ersetzt, die T6 anlegt und T7, T8 brauchen; A und B): A signiert einen neuen Stand und startet den Agent, B übernimmt ihn; sobald beide Seiten bereit sind, löst A den Alarm aus, B meldet „Bin unterwegs“ und schließt, A zeigt „Empfangen: 1 von 1“ binnen `QuittungFrist`. Der eigentliche Fall (Alarm, während ein Update-Paket verteilt und installiert wird; zwei Windows-Sitzungen) braucht den Test-Anbieterschlüssel (V1 der Lückenanalyse) und folgt mit T49 | A, B | – |
| T57 | Belegter Port der Alarm-Rückmeldung (Trait `Bereich=R347`, Priorität 55, nur C, nach T47, #347): C beendet den Agent, ein Testprozess belegt 51505, der Agent startet. Erwartet: `agent.log` enthält eine WARNUNG (Modul `Alarmrückmeldung`, „Port 51505 … niemand antwortet“); nach der Freigabe des Ports bindet der Agent von selbst („Port 51505 ist nach … Versuchen gebunden“). C lässt den Agent wie vorgefunden laufend zurück. T37 (A) prüft zusätzlich, dass „Gerät löschen“ im signierten Protokoll als „Delete“ steht (#351) | C | – |
| T49 | Auto-Update im Kundenweg (Trait `Bereich=Update`, `Teil=ZweiGeraete`/`DreiGeraete`, Priorität 190, nur ohne `produkt_ref`): A liest das mit dem Test-Anbieterschlüssel signierte Paket „gut“ (Basisversion + 1) im Dashboard über die Fenster ein, aktualisiert „Nur diesen PC“ und gibt „Für alle PCs“ frei; B und C bekommen es ohne jeden Handgriff (das Update läuft still, kein Dialog am PC) (Registry-Version, Agent-Datei, Dienst „Running“, Agent in der Sitzung). A sieht dabei im Dashboard ohne Klick hinter B und C erst „wird installiert“, dann kein Symbol (#456). Die Fotos u7 bis u7c entstehen zwischen den Beobachtungsrunden. Während des eigenen Updates liegt auf A die bald ablaufende Testlizenz: Die Meldung „Aktualisiert“ muss erscheinen, 7 s nach der ersten Sichtung noch stehen und darf den Lizenzhinweis nicht überschneiden (#466, Fotos u5b, u5c); ein Befund macht T49 erst am Ende rot. Pakete baut `ci/e2e/pakete-bauen.ps1` (Wegwerf-Schlüssel pro Lauf, Kanal Test, nur in Test-Installern vertraut) | A, B, C | – |
| T50 | C ist bei der Freigabe aus (Priorität 197, Gegenstück zu T54): C beendet Agent und Dienst, A gibt „sprung“ frei, B aktualisiert; danach schaltet C ein, holt das Update und die in der Zwischenzeit geänderte Konfiguration nach | C (mit A, B) | – |
| T51 | Neuer PC in aktualisierter Umgebung (Priorität 199, `Teil=DreiGeraete`): C wird deinstalliert und mit dem User-Installer des Ausgangsstands über den Assistenten neu installiert (neue Geräte-ID), A lässt ihn über „Alle zulassen“ zu, C holt über die Brückenversion die aktuelle Version | A, C | – |
| T52 | Schlüsselwechsel über Brückenversion (Priorität 198): Paket „nachbruecke“ (nur mit Schlüssel 2 signiert, kleinste Ausgangsversion = „bruecke“) verlangt die Brücke; der Agent meldet sie vor dem Einlesen (`BridgeVersion`). A, B und C gehen über beide Stufen, C war bei der Freigabe aus. Grenze: Alle Test-Installer kennen beide Test-Schlüssel von Anfang an; der Fall prüft den Brückenpfad, nicht, dass ein Altbestand den neuen Schlüssel erst über die Brücke lernt | A, B, C | – |
| T53 | Rückweg (Priorität 194): Paket „defekt“ (echt signiert, Nutzlast mit falscher Agent-Version, der Selbsttest scheitert) nur auf A. Erwartet: Rückweg auf die alte Version (Registry-Eintrag, Dateien, Dienst, Agent), Journal abgeräumt (`UpdatePhase` leer), Version in `FailedVersions`, Fehlercode im Ergebnis, Audit-Zeile; B und C bleiben unverändert. Neustart des PCs mitten im Rückweg: Handtest | A (mit B, C) | – |
| T54 | Sprung über mehrere Versionen und Konfigänderung während der Verteilung (Priorität 197): A aktualisiert auf „sprung“, signiert während der Verteilung eine neue Konfiguration (Agent-Neustart, auch der Paketquelle), B und C übernehmen Version und Konfiguration. Der Rückweg nach einem Sprung über mehrere Versionen ist T62 | A (mit B, C) | – |
| T55 | Stromausfall (VM hart aus) während der Installation: nicht automatisiert, Handtest (V2, `docs/plan/ap8-e2e-luckenanalyse.md`) | – | – |
| T56 | (zweiter Teil, Priorität 197) Alarm während der Verteilung, echter Fall: B hält ein offenes Alarmfenster, wenn A „Für alle freigeben“ gibt. Erwartet: 90 s lang kein Update-Start auf B (`UpdatePhase` leer, Version unverändert, Fenster offen); nach „Bin unterwegs“ und Schließen kommt das Update; A zeigt „Empfangen: 1 von 1“. Zwei Windows-Sitzungen: Handtest (V3) | A, B | FR-40, FR-51 |
| T58 | Angriff: gefälschtes Update (Trait `Bereich=Update`, Priorität 191, A): fremd signiert, Manifest verändert, Paket verändert und verlängert werden vom Agent beim Einlesen abgelehnt (`ImportInvalid`, `ImportMismatch`), das echte Paket besteht (Gegenprobe). Der Dienst lehnt fremd signiert, verändert und echt ohne Freigabe (auch mit der Freigabe eines anderen Pakets) ab; Grund im Audit-Protokoll; Zustand des Dienstes unverändert | A | – |
| T59 | Angriff: Downgrade (Priorität 192, A): alte Version, gleiche Version und umbenannte Altversion lehnt der Dienst mit `manifest:VersionNichtNeuer` ab (die Version steht im signierten Manifest, nicht im Dateinamen); Gegenprobe: ein neueres Paket kommt an der Versionsprüfung vorbei und scheitert erst an der Freigabe | A | – |
| T60 | Angriff: Replay einer alten Freigabe (Priorität 196, A, nach T53 und T62): die Freigabe aus T53 wird erneut eingespielt, der Dienst lehnt sie als `freigabe:Veraltet` ab; Gegenprobe: die geltende Freigabe wird angenommen. „An einen frisch installierten PC“ deckt nur der Unit-Test des Aktualitätsnachweises ab | A | – |
| T61 | Angriff: gesperrter Admin gibt ein Update frei: nicht automatisiert (V4: zweiter Admin-PC und Sperre durch die Kundenwurzel, deren geheimer Teil nicht im CI liegt); Handtest | – | – |
| T62 | Angriff: Junctions im Datenordner (Priorität 195, A): Verknüpfungen `backup`, `package`, `staging`, `journal` im Datenordner der Nutzer zeigen auf einen Köderordner; Paket „defekt2“ (Sprung über eine Version) scheitert und geht zurück. Erwartet wie T53; hinter den Verknüpfungen bleibt alles unberührt, die Verknüpfungen bestehen weiter. Läuft vor Update und Rückweg. Grenze: Die Verknüpfungen liegen auf Namen unter `%ProgramData%\HaelpMi`, die der Dienst laut Entwurf nie anfasst; sie belegen das, nicht die Ordner `update\…` des Agents | A (mit B, C) | – |
| T63 | Angriff: Dienst direkt ansprechen (Priorität 193): ein lokaler Nutzer schickt erfundene Vertrauenslisten, Bereit-Meldungen, Install-Befehle, unbekannte Rahmenarten, eine riesige Länge, einen abgeschnittenen Kopf und schweigt; der Dienst lehnt ab oder trennt, Zustand unverändert, Dienst läuft. B und C können die Pipe auf A über das Netz nicht öffnen (ohne Positivkontrolle: auch eine gesperrte SMB-Verbindung besteht) | A, B, C | – |
| T64 | Deinstallation nach Auto-Update mit laufendem Agent (Teil von T37 auf C, Priorität 300): C steht auf der Zielversion von T51, Agent und Dienst laufen; nach „Jetzt deinstallieren“ sind Dienst, Aufgabe „HaelpMiUpdateResume“, Programmdateien und Prozesse weg | C | – |
| T65 | Regression #477 (Trait `Bereich=Update`, Priorität 96, nach T56; A und B): A startet seinen Agent neu, B meldet ihm aus dem Testprozess den alten Stand 0.0.1, danach startet B seinen echten Agent (Stand wie A). Erwartet: Die Liste im Reiter „Updates“ (Stand über die Schnittstelle des Dashboards) zeigt für B den echten Stand. Rot mit `[T65V]`, wenn sie 0.0.1 behält | A, B | – |
| T45 | GEPLANT, noch nicht coded (#321, Sammel-E2E, AP 8): Zulassen über die Fenster (Trait `Bereich=Zulassen`, FlaUI, A Admin, B User): A öffnet im Dashboard „Geräte / Updates“, bei B steht „! noch nicht zugelassen“ mit Knopf „<Name> zulassen …“. Der Dialog zeigt die Prüfwörter von B; die Prüfwörter aus „Gerät verifizieren“ im Tray-Menü von B stimmen mit ihnen überein (Umschalter Wörter, Emojis, Zeichen). Ohne „Ja, sie stimmt überein.“ ist „zulassen“ ausgegraut; danach steht B als „✔ zugelassen“, das Protokoll im Reiter „Änderungen“ enthält den Eintrag. Erstbestätigung auf A bei vorhandener unsignierter Konfiguration: „Diese Einstellungen übernehmen“ erst nach dem Aufklappen aller fünf Listen. Negativprobe: Ausweis von B wird ausgetauscht, das Dashboard zeigt „Gerät hat sich verändert“, der Standardknopf ist „Gerät sperren“ | A, B | – |
| T46 | GEPLANT, noch nicht coded (#321, Sammel-E2E, AP 8): Sperren und Wieder-Zulassen (Trait `Bereich=Zulassen`, A und B): A sperrt B über „Gerät sperren“ (mit Rückfrage). B bekommt keine Alarme von A und keine Einstellungen mehr, A zeigt „✖ gesperrt“. „<Name> wieder zulassen …“ führt nur über „Ja, sie stimmt überein.“ zum Ziel, danach gelten Alarm und Einstellungen wieder | A, B | –
| T90 | Bildschirmfotos für Website und Kurzanleitung (Trait `Bereich=Screenshots`, Priorität 55, nach T47; kein Prüffall, läuft nur mit Filter `Bereich=Basis\|Bereich=Vertrauen\|Bereich=Screenshots`, sonst per `Bereich!=Screenshots` ausgenommen): Der Workflow setzt dafür die Räume „Empfang“ (A), „Bürgerbüro 1“ (B) und „Besprechung“ (C); Profil „Hilfe am Empfang“, Alarmtext „Bitte Hilfe am Empfang“, Schwelle 2. A fotografiert Tray-Menü, Dashboard und die Absender-Anzeige (läuft, erste Rückmeldung, „Alarm beendet“), B Tray-Menü, „HälpMi konfigurieren“ und das Alarmfenster (Anfang, nach „Bin unterwegs“), C meldet als zweiter Empfänger. Bilder in `out\bildschirmfotos` des Artefakts `e2e-<gerät>`; ein misslungenes Foto bricht den Lauf nicht ab | A, B, C | – |

T4 bis T10, T13 bis T17, T20, T23, T26, T35, T36, T42, T49, T52 und T54 (Trait `Teil=ZweiGeraete`) laufen nur, wenn A und B beteiligt sind, T11, T12, T18, T19, T37, T50 und T51
(`Teil=DreiGeraete`) nur mit A, B und C. Die Geräte stimmen sich über Markendateien ab, die
`ci/e2e/rendezvous-relay.sh` zwischen allen beteiligten VMs spiegelt. T11/T12/T18/T19 laufen zwischen T5 und T6
(Priorität 53/56/57/58). Ein Lauf mit `a,b` ist dadurch unverändert. C beendet nach T12, T18 und T19 seinen
Agent, damit es ab T6 nicht mehr mitspielt (T18 und T19 starten ihn über die Profilvorbereitung neu): sonst verteilte es in T9 seine gültige Lizenz per Gossip an A und B
(`TryAdoptFromPeer`). Trait `Bereich`:
`Haupt` (T6 bis T9) setzt Installation, Discovery und Alarm voraus (`Basis`: T1, T4, T5, T11, T12), ein
Teillauf filtert deshalb z. B. auf `Bereich=Basis|Bereich=Haupt`. `R136` (T10, T18, T19), `R182` (T13), `R177` (T20), `R183` (T14), `R133` (T15), `R180` (T16), `R181` (T17), `R41` (T22), `R73` (T23), `R222` (T24) und `R229` (T25), `R238` (T26) und `R254` (T27) brauchen nur `Basis`. `Installer` (T28, T29, T32, T38, T40) und `Bedienung` (T33 bis T37, T39) brauchen ebenfalls nur `Basis` (B wartet in T34 bis zu 30 min, bis A mit T35 und T36 fertig ist; ein Teillauf, der T34 auf B ohne T36 auf A auswählt, wird deshalb rot); T30 und T31 gehören zu `Basis`. `Migration` (T41, T42) braucht ebenfalls nur `Basis`. Die Gruppen `Update` und `Verteilung` (T49 ff.) brauchen zusätzlich `Migration`: T38 (`Installer`) lässt A als User zurück, erst T42 macht A wieder zum Admin mit neuer ID; ein Teillauf ohne `Bereich=Migration` scheitert deshalb in T49 am fehlenden Admin-Dashboard. Filter für Update-/Verteilungstests: `Bereich=Basis|Bereich=Vertrauen|Bereich=Installer|Bereich=Migration|Bereich=Verteilung|Bereich=Update`. Welche Kundenaktion welcher Fall abdeckt: `docs/wissen/kundenaktionen-e2e.md`.

Auslöser: Label `e2e` an einem PR aus diesem Repo (nicht aus Forks) oder `workflow_dispatch`
(Input `vms`: Geräte aus `ci/e2e/geraete.json`, z. B. `a,b` oder `a,b,c`; Default `a,b,c`). Beim
Label-Lauf gilt `VMS=` aus `ci/e2e/lauf.env`, leer = alle Geräte. Kein Zeitplan (Entscheidung E6 in
#163: der Test-Host läuft nicht dauerhaft).

Laufparameter (Inputs von `workflow_dispatch`, beim Label-Lauf aus `ci/e2e/lauf.env` im PR-Branch,
weil `workflow_dispatch` nur Workflows vom Default-Branch startet):

- `produkt_ref` / `PRODUKT_REF`: Tag oder voller Commit-SHA, aus dem Agent, Konfiguration und
  Installer gebaut werden (zweiter Checkout nach `produkt/`). Die Tests und die Testlizenz-Erzeugung
  kommen immer vom PR-Stand. Leer = PR-Stand.
- `filter` / `FILTER`: wird als `&(…)` an den `dotnet test`-Filter gehängt.
- `zyklen` / `ZYKLEN`: Durchläufe für T10, T18 und T19, 1 bis 100, Default 25 (T10 etwa 50 s je Zyklus,
  T18 ohne Nachwelle weniger, T19 etwa 20 s, mit Agent-Neustart nach einem Treffer etwa 40 s). T10 und T18 mit je 100 Zyklen passen nicht zusammen in das Zeitlimit eines
  Test-Jobs (250 min); dafür zwei Läufe: T10 mit `VMS=a,b` (T18 entfällt ohne C), T18 mit `VMS=a,b,c` und
  `FILTER=Bereich=Basis|(Bereich=R136&Teil=DreiGeraete&Teil!=MehrfachNachwelle)` (ohne den letzten Teil läuft
  T19 mit). T19 allein: `VMS=a,b,c`, `FILTER=Bereich=Basis|(Bereich=R136&Teil=MehrfachNachwelle)`; 100 Zyklen
  passen in das Zeitlimit.
- `vms` / `VMS`: Geräteauswahl, geprüft im Job `plan` (`ci/e2e/geraete.sh`); aus ihr entstehen die
  Matrix der Test-Jobs, die VMIDs für Reset und Stopp und die Argumente des Relays.
- `erwartung` / `ERWARTUNG`: `positiv` (Standard, leer) oder `negativ`. Grundregel (AGENTS.md Teil B):
  **Grün heißt immer, das Ergebnis ist gewollt; rot heißt immer, es ist ungewollt.** Ein positiver Lauf ist
  grün, wenn alle Tests bestehen. Ein **Negativtest** ist die absichtliche Gegenprobe auf dem Stand vor dem
  Fix (Regressionsnachweis, Muster T10): er ist **grün genau dann, wenn genau die erwarteten Tests
  fehlschlagen** und alle anderen bestehen. `negativ` ist nur zusammen mit `produkt_ref` und `erwartet_rot`
  erlaubt, sonst bricht der Build-Job ab. Kennzeichnung: Run-Name „Negativtest (erwartet: Fehler …) –
  PRODUKT_REF=…“ (nur bei `workflow_dispatch`; beim Label-Lauf ist `lauf.env` beim Start noch nicht lesbar),
  Zusatz „(Negativtest)“ an den Test-Jobs und eine Überschrift in der Step Summary. Die Test-Jobs enden bei
  Testfehlern nicht rot; sie legen den Exit-Code von `dotnet test` als `dotnet-test-exitcode.txt` neben die
  trx-Datei. Der Job „Negativtest auswerten“ liest beides aus den Artefakten `e2e-<gerät>`
  (`ci/e2e/erwartung-auswerten.py`). Rot sind: ein Kürzel ohne passenden Fehlschlag (der Regressionstest
  erkennt den Fehler nicht), ein Fehlschlag, der zu keinem Kürzel passt, ein anderes Ergebnis als
  bestanden/fehlgeschlagen/nicht ausgeführt, ein abgebrochener Testlauf, ein Gerät ohne Artefakt oder
  Exit-Code, ein Exit-Code ungleich 0 ohne fehlgeschlagenen Test, ein Fehler des Testlaufs selbst
  (Testhost-Absturz, xunit „Catastrophic failure“: `RunInfo` mit `Error` in der trx) und ein nicht
  erfolgreicher Test-Job. Die Summary nennt erwartete Fehlschläge mit Meldung, unerwartete Ergebnisse und das
  Urteil „Negativtest bestanden ✔“ bzw. „NICHT bestanden ✘“.
- `erwartet_rot` / `ERWARTET_ROT`: Pflicht bei `negativ`, sonst leer. T-Kürzel, kommagetrennt, z. B. `T22`
  oder `T6,T10W` (geprüft: `T`, 1–3 Ziffern ohne führende Null, optional ein Großbuchstabe; Leerzeichen werden entfernt). `T22`
  steht für jeden Fehlschlag eines Tests `T22_…` auf jedem Gerät (auch Gegenseiten mit gleicher Nummer, z. B.
  T23 auf A und B). Ein Buchstabe benennt ein bestimmtes **Fehlerbild**: `T10W` zählt nur, wenn die
  Fehlermeldung von `T10_…` die Marke `[T10W]` trägt. So wird ein T10, der an einem Rendezvous-Timeout statt an
  der Nachwelle scheitert, als unerwartet gewertet statt als Nachweis. Marken setzen die Tests selbst in ihre
  Assert-Meldung; vorhanden sind `[T10W]` (Nachwelle öffnet ein zweites Fenster), `[T18F]` und `[T19F]`
  (Fenster-Fehlerbild von #136), `[T27A]` (Laufzeitfehler des Installers bei der Erstinstallation), `[T1A]`, `[T29A]`, `[T30A]`, `[T32A]` und `[T38A]` (dasselbe bei Installation, Reparatur, Kundenstand, Neuinstallation und Rollenwechsel), `[T39A]` (Kürzel im Tastenkürzel-Feld löst den Alarm aus), `[T28S]` (Meldung trotz `/SUPPRESSMSGBOXES`), `[T8D]` (deaktiviertes Gerät steht noch in der Auswahl), `[T31W]` (Wiederherstellung nach T31 gescheitert), `[T40D]` (Downgrade nicht abgelehnt), `[T65V]` (Liste „Updates“ zeigt einen alten Stand) sowie `[T1P]`, `[T1R]`, `[T1L]` und `[T1D]` (Teilprüfungen von T1, siehe „Altstände“). Kürzel statt regulärer Ausdrücke, weil eine Liste genau sagt, welche Tests rot
  sein müssen („genau die erwarteten“), `T2` nicht versehentlich T20 bis T29 trifft und die Eingabe sich
  einfach gegen Einschleusen prüfen lässt. Selbsttest der Auswertung:
  `python3 -m unittest discover -s ci/e2e/tests` (läuft in der CI).
- Keine „nur messen“-Sonderfälle mehr: T10, T18 und T19 asserten auch mit `produkt_ref`. Ein positiver Lauf
  gegen einen Altstand mit dem Fehler ist deshalb rot (ungewollt); wer den Fehler dort nachweisen will, startet
  einen Negativtest. Die Messdaten (CSV, `r136-*-zusammenfassung.json`) liegen weiter im Artefakt.
- Ein Negativtest prüft nie den Stand des Branches und zählt nicht als E2E-Gate; dafür braucht der PR
  zusätzlich einen positiven Lauf. `ci/e2e/lauf.env` vor dem Merge wieder leeren.
- Folgefehler („Test tN ist auf der Gegenseite gescheitert“, aus `Rendezvous.WaitForAsync`) zählen nie als
  Nachweis, nur als erlaubter Begleiter eines eigentlichen Fehlschlags mit demselben Kürzel. Damit ein Fehler
  im Abschluss-Assert keine Folgefehler auslöst, melden die Empfänger von T10, T18 und T19 nach ihrer letzten
  Marke `Rendezvous.Abschliessen` (danach kein Abbruch mehr an die Gegenseite), und eine schon gespiegelte
  Marke gilt beim Warten vor einer Abbruch-Marke.
- Ob ein erwarteter Test aus dem richtigen Grund fehlschlug, sichern nur Fehlerbild-Marken ab; ohne Marke
  zählt jeder eigene Fehlschlag des Tests. Die Meldungen unter „Erwartete Fehlschläge“ in der Summary deshalb lesen.
- **Altstände** (gilt nur mit `produkt_ref`, positiv wie negativ). Ohne `produkt_ref` wird immer alles geprüft.
  - Teilprüfungen in T1 für Features, die erst später kamen, laufen nur, wenn die installierte Agent-Version
    (Dateiversion von `HaelpMi.Agent.exe`) mindestens die Einführungsversion ist (`tests/HaelpMi.E2E.Tests/Altstand.cs`):
    Firewall-Programmregeln ab v0.47.26 (#150), Regeln vor dem ersten Start und keine Block-Regel ab v0.47.28
    (#222), `agent.log` ab v0.47.35 (#227). Sonst steht die Prüfung als „übersprungen: … Feature erst ab vX“ in
    `out\uebersprungen.txt`, in der Step Summary des Test-Jobs und im Bericht „Negativtest auswerten“
    (ändert das Urteil nicht). Ist die Version nicht lesbar, wird geprüft.
    Grundlage ist die Versionsnummer: ein `produkt_ref` auf einen nicht gemergten Branch trägt noch die alte
    Nummer, dort entfallen die Prüfungen auch, wenn das Feature schon drin ist (steht im Protokoll).
  - Jede dieser Teilprüfungen trägt eine Fehlerbild-Marke: `[T1P]` Programmregeln, `[T1R]` Regeln vor dem
    ersten Start/Block-Regel, `[T1L]` `agent.log`, `[T1D]` Update-Dienst und Ordner `HaelpMi-Update` (ab v0.48.32, #346). Negativtest zu #222 also mit `ERWARTET_ROT=T1R` gegen
    v0.47.27: Die Prüfung mit dieser Marke läuft immer, die übrigen nach Version (dort läuft T1P mit, T1L
    entfällt), und nur ein Fehlschlag mit `[T1R]` zählt als Nachweis. `T1R` setzt die Programmregeln voraus;
    gegen einen Stand davor (unter v0.47.26) scheitert T1 ohne Marke, der Negativtest ist dann rot statt aus dem
    falschen Grund grün. Fehler, die keine Assert-Fehler sind (z. B. eine nicht lesbare JSON-Zeile), tragen keine
    Marke und zählen nie als Nachweis. Steht `T1` ohne Buchstaben in `erwartet_rot`, wird nichts übersprungen und
    jeder Fehlschlag von T1 zählt.
  - Alle übrigen Tests, vor allem die Regressionstests (T10, T13 bis T27), werden nie übersprungen: Sie sind der Nachweis und sollen auf
    dem Altstand rot werden.
  - Ausnahme sind die Installer-Kundenwege (#259): Auf Ständen vor #254 stürzt jede Erstinstallation über den
    Assistenten ab. Mit `produkt_ref` installiert T1 deshalb weiter still mit vorab geschriebener `settings.json`, und
    T28 bis T32, T38 und T40 entfallen („übersprungen“ in `out\uebersprungen.txt`), außer sie stehen in `erwartet_rot`
    (`Altstand.Kundenweg`).
  - Legt der Installer des Produktstands keine Firewall-Programmregeln an (Stand vor #150, erkannt am
    Installer-Quelltext und an `<Version>` unter 0.47.26), legt der Test-Job vor den Tests die frühere Testvorbereitung „Firewall-Freigabe
    (Umgehung für Altstände)“ an: Inbound-Allow-Regeln „HaelpMi E2E Agent/Config (Testvorbereitung)“ für
    `HaelpMi.Agent.exe` und `HaelpMi.Config.exe`. Sonst verdeckt die Windows-Firewall-Abfrage das Alarmfenster und
    Discovery/Alarm kommen nicht an (T4, T5, T10 …). Die Summary vermerkt die Umgehung.

Alle Werte werden per Regex geprüft, sonst bricht der Build-Job ab. Negativtest #136 gegen den
Stand vor dem Fix: in `ci/e2e/lauf.env` `PRODUKT_REF=v0.46.1`, `FILTER=Bereich=Basis|Bereich=R136`,
`VMS=a,b`, `ERWARTUNG=negativ` und `ERWARTET_ROT=T10W` committen, Label `e2e` setzen, danach die Datei wieder
leeren (mit `VMS=a,b,c` laufen T18/T19 mit; schlagen sie auf dem Altstand fehl, gehören `T18F`/`T19F` in die
Liste). Negativtest für einen Bugfix, z. B. #41: `PRODUKT_REF=v0.47.32` (Stand vor dem Fix),
`FILTER=Bereich=Basis|Bereich=R41`, `ERWARTUNG=negativ`, `ERWARTET_ROT=T22`. Grün heißt dann „Fehler auf dem
Altstand nachgewiesen“; der Lauf auf dem Ticket-Branch selbst läuft positiv (`ERWARTUNG` leer).

Gate-Einordnung: verbindlich ist `AGENTS.md` Teil B, Abschnitt "E2E-Tests" (Patch: betroffene
Bereiche, sofern E2E-relevant; Minor: volle Suite `a,b`; Major/1.0+: volle Suite inkl.
Regressionsfälle wie T10, `Bereich=R136`). Mit C bedeutet „volle Suite“ `a,b,c` (Default).

Bekannte Umgehungen in der Testvorbereitung (keine Produktkorrektur):

- **Eigene Kundengruppe und Testlizenz pro Lauf** (`ci/e2e/testlizenz-erzeugen.ps1`): Die
  Lizenz ist an die Kundengruppe gebunden (ohne `/DCustomerGroupId` bekäme der Installer eine
  eigene Zufallsgruppe, siehe `installer/HaelpMiKundengruppe.iss.inc`); ohne gültige Lizenz hat ein User-Gerät Kontingent 0.
  Der Workflow erzeugt deshalb pro Lauf Gruppe, Schlüsselpaar und signierte Lizenz wie der
  Install-Creator für einen Test-Installer. Der private Schlüssel existiert nur im Speicher des
  Build-Jobs. Mit demselben Schlüssel entstehen für T9 `lizenz-bald.json` (läuft in 10 Tagen ab),
  `lizenz-abgelaufen.json`, für T14 `lizenz-abgelaufen-neuer.json` und für T17 unter `lizenz-kurz/` Lizenzen, die gestaffelt jede Minute bis 8 h nach dem Build ablaufen, damit T17 unter 5 min ohne Eingabe wartet; danach waren die Test-VMs in langen Läufen oft stark verlangsamt (der private Schlüssel ist zur Testzeit nicht mehr da); `lizenz.json` hat Kontingent 25 (nicht 5: Neuinstallationen in T5/T14/T28/T32/T42 hinterlassen Altidentitäten in devices.json, Admin-Geräte belegen zusätzlich feste Plätze; bei 5 sperrte sich B in T56 selbst) und gilt 365 Tage, weil ab 30 Tagen Restlaufzeit schon der
  Erinnerungs-Toast erscheint.

## G. Datenschutz/Sicherheit (Randnotiz, kein eigener Testlauf nötig)

- RDP-Sitzungskennzeichnung wird nirgends langfristig protokolliert außer im ohnehin
  vorgesehenen Alarm-Log — architektonisch sichergestellt (kein separater Store dafür
  existiert), kein Laufzeit-Test nötig, nur bei jedem neuen Feature im Review prüfen.
- Keine Secrets/Schlüssel im Code/Log/Fehlermeldung — bereits Teil des in CLAUDE.md
  festgelegten Gewohnheits-Checks vor jedem Feature-Abschluss, kein separater Testlauf.

---

## Was beim ursprünglichen Wunsch noch fehlte (Antwort auf "did I forget something")

- **Edit-Lock-Kollision/Backoff** (B5/B6) — echte Konkurrenz-Situation, bisher ungetestet.
- **Firewall-Regeln** — jetzt in `[Installer.Tests]` (A9) abgedeckt.
- **Kreis-Isolation** — bereits als A11 vorhanden, aber es lohnt sich, das explizit als
  "nicht verhandelbar" (CLAUDE.md) zu markieren, nicht nur als Detail.
- **Interop während laufender automatischer Weiterverteilung** (alte + neue Version
  gleichzeitig im Netz, solange noch nicht jedes Gerät gebootet/gezogen hat) — fehlt
  komplett, auch als manueller Testfall. Ergänzt in `docs/handbuch/entwickler-alpha-testplan.md` sinnvoll.
- **Update-Signatur-Ablehnung End-to-End** (nicht nur die reine Kryptoprüfung) — D5 deckt
  das konzeptionell ab, ist aber bewusst nicht automatisiert (siehe oben).
- **CrashLogger-Zuverlässigkeit** — ob ein echter Crash wirklich geloggt wird, wurde diese
  Sitzung nur indirekt (Windows Event Log) verifiziert, nie der eigene Log-Pfad selbst.
- Lizenz-/Soft-Expiry-Prüfung ist noch nicht gebaut (nur der öffentliche Schlüssel liegt
  vor) - keine Testlücke, sondern schlicht noch kein Feature.

## Nächste Schritte

1. `tests/HaelpMi.Installer.Tests/` ist ab jetzt vorhanden — vor dem nächsten Release
   einmal auf einer Wegwerf-VM laufen lassen (siehe README dort, **nicht auf einer
   Maschine mit echten Daten** - das Setup installiert/deinstalliert wirklich).
   Ich habe es NICHT gegen diese geteilte Session-Maschine laufen lassen, weil das die
   echte Installation/Config hier (Raum "Mission Control" etc.) mit-löschen würde.
2. B5/B6/C5/C6/D4 als nächste Core.Tests-Lücken schließen (klein, kein Systemzugriff nötig).
3. E6 (Popup-Textgrößen) ist der günstigste erste UI-Test - kein Live-Fenster nötig, nur
   die Style-Ressourcen selbst prüfen.
4. FlaUI-Suite erst aufsetzen, wenn Dashboard/Popup-Layout sich beruhigt haben.
