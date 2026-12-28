# Abgleich HälpMi mit den Anforderungen an Programme (für 1.0)

Stand: 2026-12-15, Repo-Stand `develop` v0.48.57 (`8ea76f1`). Ticket #406. Nur Analyse; im Code wurde nichts geändert.

Kürzel: L9, L15, L24, L21, W13 sind Lücken und Widersprüche der Vorgabe; E15 sind die Entscheidungen vom 15.12.2026; AP 10/11 und AP 8 sind Arbeitspakete aus #331; „Handtest 1.0“ ist `docs/handbuch/handtest-1.0-hannes.md`.

Vorgabe: MasterAgents `docs/standards/anforderungen-programme.md` (Branch `develop`, Stand 15.12.2026), Nummern wie dort (z. B. „1.5“ = Abschnitt 1, Punkt 5). HälpMi ist eine WPF-Desktop-App für Windows-Verwaltungsnetze, ohne Web- und Mobil-Oberfläche. Geprüft wurde im Quelltext; nichts wurde unter Windows gestartet, Kontrastwerte sind gerechnet (WCAG-Formel), nicht gemessen.

Bewertung: **erfüllt**, **Abweichung** (gebaut, aber anders als verlangt), **Lücke** (fehlt), **n/z** (nicht zutreffend, mit Grund). „1.0“ heißt: für den Milestone `v1.0` nötig; „1.1+“ heißt: später. Das ist ein Vorschlag der Analyse. Die Einstufung entscheidet die Projektleitung.

## Kurzfassung

- Gut erfüllt: automatisches Speichern, Rückmeldung nach Aktionen, Rückgängig statt Bestätigung bei Gruppe und Profil, Design-System mit Katalog und Lucide-Icons, Bedienelemente der Barrierefreiheit (Namen, Tastatur; Farbe und Kontrast dagegen nicht), Betriebs- und Audit-Log vorhanden.
- Für 1.0 nötig (nach Einschätzung der Analyse): Zustände nie nur über Farbe (#157, #271), Kontrast von weißer Schrift auf den Statusfarben, Statusfarben mit Rot-Grün-Schwäche-Prüfung (1.6, L24), Fehlermeldungen mit Lösungsweg (1.7), Bestätigung vor „Gerät löschen“ (1.4), Linter und Formatierer (2.5, #162), Audit-Log nach Teil A (Hash-Kette, Aufbewahrung; 10.5), Barrierefreiheit der Install-Creator-Listen (#273).
- Später (1.1+): Schnellfilter und Spaltensortierung (1.8, #251), Mehrsprachigkeit (nur für neue Apps, hier freiwillig), Ereignis-Log ans Register (10.1 bis 10.3), ICO-Stufen (#161), ausgelagerte Texte.
- Widersprüche und Lücken der Vorgabe selbst stehen im letzten Abschnitt.

## 1. UI, Design und Icons

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 1.1 | Desktop und Mobil zusammen | n/z: WPF-Desktop-App, keine Mobil-Oberfläche | `AGENTS.md` Teil B „Projekt“ | – |
| 1.2 | Schlicht, ohne Vorwissen verständlich, Übersicht ohne Scrollen | teils erfüllt: Fenster pro Aufgabe, Reiter im Dashboard (Alarm-Profile, Gruppen, Updates, Geräte/Lizenz, Änderungen). Ob jeder Reiter ohne Scrollen passt, ist im Quelltext nicht prüfbar; der Handtest 1.0 sollte das ansehen | `AdminDashboardWindow.xaml:143,339,389,408,568` | 1.0 (Handtest) |
| 1.3 | Ein Thema, eine Stelle; einheitliche Begriffe | erfüllt im Rahmen des Quelltexts; Begriffe „Kreis“ und „Gruppe“ sind in `AGENTS.md` Teil B festgelegt | `AGENTS.md` Teil B „Architekturprinzipien“ | – |
| 1.4 | Rückmeldung bei jeder Aktion; Bestätigung mit Folgen nur bei Gefährlichem | Rückmeldung erfüllt (Statuszeilen nach dem Speichern, Fehler öffnen ein Fenster). **Abweichung bei der Bestätigung:** „Gerät löschen“ im Geräte-Reiter fragt nicht nach und hat kein Rückgängig; der Agent entfernt das Gerät und setzt eine Sperrmarke (`RemovedDeviceStore`), die im ganzen Kreis dauerhaft gilt, auch eine Neuinstallation hebt sie nicht automatisch auf. Die Oberfläche nennt es selbst „endgültig“. Das ist ein nicht umkehrbarer Eingriff ohne Bestätigung mit Folgen (1.4, 1.18) | `AdminDashboardWindow.xaml.cs:918,1289`, `ConfigWindow.xaml.cs:187-203`, `AdminDashboardWindow.xaml.cs:588-595`, `HaelpMi.Config/App.xaml.cs:668-690`, `AdminDashboardWindow.xaml:552,564` | 1.0: Bestätigung mit Folgen vor „Gerät löschen“ |
| 1.5 | Barrierefreiheit: nie nur Farbe, Kontrast, Tastatur, Textalternativen (WCAG 2.2 AA) | siehe 1.5a bis 1.5d | – | – |
| 1.5a | Information nie nur über Farbe | **Abweichung**: „zugeordnet“ in den Empfängerlisten und „Mitglied“ in Gruppen nur als grüne Zeilenfüllung; Auswahl Sender/Empfänger nur über Farbe. Die Spalte „Zulassung“ ist dagegen vorbildlich (Symbol ✔ ! ✖ plus Text plus Name für den Screenreader). Offene Tickets #157 und #271 | `AdminDashboardWindow.xaml:18-26` (ToggleListItemStyle), `:63`, `:352-354`; Vorbild `AdminDashboardWindow.Freigabe.cs:48-53`; `design/KATALOG.md` „Hinweis Barrierefreiheit“ | 1.0 |
| 1.5b | Ausreichender Kontrast (AA: Text 4,5:1, große Schrift und Bedienelemente 3:1) | **Abweichung**, gerechnet: weiße Schrift auf `Success` 2,2:1, auf `Warning` 2,2:1, auf `OnMyWayButton` („Bin unterwegs“) 2,9:1, auf `Danger` 3,6:1, auf `AlarmCloseButton` („Schließen“) 4,0:1; `AlarmHeaderSubtext` auf `Alarm` 3,2:1; Toast-Nebentext 4,0:1; Rahmen `Hairline` auf weiß 1,5:1 (Bedienelement-Kontrast 3:1 verfehlt). In Ordnung: Haupttext 17:1, `TextSecondary` 4,7:1 bis 5,1:1, `Accent` 4,7:1, `Alarm` mit weißer Schrift 5,4:1. Betroffen sind u. a. der Alarm-Dialog, der Übernehmen-Knopf der Übertragung und die Zeilenfarben | `design/xaml/Design.xaml:23-45`; `AlarmPopupWindow.xaml:60-66`; `AdminDashboardWindow.xaml:240` | 1.0 (Alarmfenster zuerst, weil dort unter Stress gelesen wird) |
| 1.5c | Vollständig per Tastatur bedienbar | teils erfüllt: Standardsteuerelemente, Fokusrahmen im Textfeld (2 px Akzent) und das Windows-Standardrechteck bei Knöpfen; Hotkey zum Alarm. Offen: Alarmfenster per Screenreader erst nach 2,5 bis 6 s erreichbar, „Kein Empfänger eingestellt!“ ohne Ansage (#244, als bekannte Einschränkung geführt). Fokusanzeige in den eigenen Knopf-, Reiter- und Schalter-Vorlagen nicht unter Windows geprüft | `ModernStyles.xaml:37-70,94,124,390-430`; `docs/STATUS.md` „Offene Annahmen“ (#244) | 1.0 (Handtest nur mit Tastatur, 4.5) |
| 1.5d | Textalternativen | weitgehend erfüllt: Knöpfe mit nur einem Icon haben `AutomationProperties.Name` und ToolTip, Listen haben Namen, Test `BarrierefreiheitXamlTests` prüft die Listen der Haupt-App. Lücke: Install-Creator-Listen (#273); Test erfasst den Install-Creator nicht | `design/KATALOG.md` „Icons“; `tests/HaelpMi.Core.Tests/BarrierefreiheitXamlTests.cs:46-67`; Ticket #273 | 1.0 (Entwickler-Tool, geringe Kundenwirkung) |
| 1.6 | Rot-Grün-Schwäche: kein Dunkelgrün, Grün nur hell mit dunkler Schrift, Status immer mit Symbol oder Text | **Abweichung**: Erfolgs-Toast mit Dunkelgrün `#1E8449`, Knopf „Bin unterwegs“ in `#27AE60` mit weißer Schrift, `Success` `#34C759` mit weißer Schrift. Positiv: `SuccessLight` mit dunkler Schrift (14:1) und die Zulassungs-Spalte mit Symbol | `Design.xaml:24,31,40-42`; `AlarmPopupWindow.xaml:60`; `AdminDashboardWindow.xaml:240` | 1.0, zusammen mit L24 (feste Statusfarben festlegen) |
| 1.7 | Fehlermeldungen nennen einen Lösungsweg | **Abweichung**: der allgemeine Fehlerdialog zeigt nur „<Aktion> ist fehlgeschlagen: <Ausnahmetext>“ ohne Weg. Einzelne Meldungen sind gut (Wieder-Zulassen mit Auswirkung und Lösungsweg, Schwellwert „muss eine ganze Zahl ≥ 1 sein“ ohne Weg) | `ActionErrorHandler.cs:18-21`; `docs/STATUS.md` (#321 d); `AdminDashboardWindow.xaml.cs:1239` | 1.0 für die häufigen Fälle (Dienst nicht erreichbar, Datei gesperrt); allgemeiner Fallback 1.1+ |
| 1.8 | Schnellfilter und Spaltensortierung; wachsende Auswahllisten alphabetisch, ab 10 Einträgen mit Suchfeld | **Lücke**: kein Filter, keine Sortierung per Klick, keine Suchfelder. Teils erfüllt: Listen sind im Code alphabetisch sortiert. Offen als #251 | `AdminDashboardWindow.xaml.cs:153,230,282,431,822`; Ticket #251 | 1.1+ (Vorgabe L9: Aufgabe der Vorlage; bei kleinen Praxisnetzen mit wenigen Geräten geringe Wirkung. Wenn „alle Projekte mit Oberfläche“ strikt gilt: 1.0) |
| 1.9 | Vorladen statt Warten: Gerüst sofort, letzter Stand aus dem Cache, Prefetch | teils erfüllt: Konzept mit Inventar und Zielwerten (`wartezeit-konzept.md`); „Fenster bzw. Prozess zuerst, Daten danach“ steht in `AGENTS.md` Teil B; Dashboard zeigt den zuletzt gespeicherten Stand und aktualisiert dahinter. Umsetzungsgrad einzelner Fenster nicht gemessen | `docs/wissen/wartezeit-konzept.md`; `AdminDashboardWindow.xaml.cs:128` | Messung im Handtest 1.0; Rest 1.1+ |
| 1.10 | Ladeanzeigen (Spinner mit Beschreibung, Balken mit x/y) | teils: unbestimmte Fortschrittsbalken (`IsIndeterminate`) in `UpdatesTab.xaml:34`, `UpdateImportWindow.xaml:39`, `UpdateDialogWindow.xaml:68`; Statuszeilen mit Text. Es fehlen Beschreibung und Zähler x/y | `ConfigWindow.xaml.cs:191`; `UpdatesTab.xaml` | 1.1+ |
| 1.11 | Uhrzeiten statt Relativzeiten | erfüllt: Zeiten als `dd.MM.yyyy HH:mm` und `HH:mm:ss`; keine „vor 2 Min.“ gefunden | `AdminDashboardWindow.xaml.cs:503`; `AlarmPopupWindow.xaml.cs:69`; `ZulassenWindow.xaml.cs:112-113` | – |
| 1.12 | Design-System: jedes Element einmal, Katalog mit Name, Bedeutung, Bausteinen, Quelle, Lizenz, Textalternative; Farben nur über Tokens | erfüllt mit Resten: Katalog und `Design.xaml` vorhanden, Farben als Ressourcen. Reste: `Foreground="White"` an 36 Stellen (zwei davon im Install-Creator) und `Brushes.White` in `AdminDashboardWindow.xaml.cs:1480` (Schriftfarbe auf Farbflächen ohne Token „Text auf Akzent“); Schriftgrößen und Abstände als Einzelwerte in den Fenstern; Katalog nennt die Hinweise zur Farbe selbst | `design/KATALOG.md`; `design/xaml/Design.xaml`; `ConfigWindow.xaml:77` | 1.1+ (Token `TextOnAccent`; bei der Kontrastarbeit aus 1.5b gleich mitmachen) |
| 1.13 | Icons aus Lucide, einmalig ins Verzeichnis übernommen | erfüllt: Lucide v0.460.0, ISC, SVGs in `design/icons/lucide/`, Pfade als `Icon.*` | `design/KATALOG.md` „Icons (Lucide)“; `Design.xaml:91-102` | – |
| 1.14 | Icon-Stil Lucide 24 px, Strich 2, kein Emoji-Mischmasch | gilt nur für neue Apps (E15 Nachtrag A), für HälpMi nicht verlangt. Abweichung im Bestand: Text-Symbole ✔ ✖ ! in der Zulassungs-Spalte und in den Fenstern; die Prüfwörter nutzen Emoji bewusst (Merkhilfe, `Pruefdarstellung.cs`) | `AdminDashboardWindow.Freigabe.cs:50-52`; `NeuesGeraetWindow.xaml:20`; `Pruefdarstellung.cs:45-52` | 1.1+ (freiwillig) |
| 1.15 | Eigenes Design, Apple-nah für Externes | n/z als Pflicht (internes Werkzeug); Stil „hell und schlicht, ein Akzent“ in `AGENTS.md` Teil B | `AGENTS.md` Teil B „Design-System“ | – |
| 1.16, 1.17 | UI-Entwürfe als Webseite, Mockup-Vorlage | Abweichung bei der Form: HälpMi legt Mockups als Markdown ab (`mockup-signierte-konfiguration.md`, `mockup-updates.md`), nicht als animierte Webseite auf services:8093. Die Vorgabe sagt „bisher“ und „zukünftig“, ohne Rückwirkung | `docs/wissen/mockup-*.md` | 1.1+ (neue UI-Entwürfe) |
| 1.18 | Einstellungen automatisch speichern, Bestätigung nur bei Irreversiblem | erfüllt: Speichern beim Verlassen eines gültig ausgefüllten Felds, Hot-Reload, kein Speichern-Knopf; Rückgängig statt Nachfrage beim Löschen von Gruppe und Profil (nicht beim Gerät, siehe 1.4) | `AdminDashboardWindow.xaml.cs:845,1192,1211,1230`; `AdminDashboardWindow.xaml:330,381-382`; `AGENTS.md` Teil B „Config-Sync“ | – |
| 1.19 bis 1.22 | Web-Regeln (responsiv, Bewegung, fremde Server, PWA) | n/z: keine Web-Oberfläche. Sinngemäß: Es werden keine fremden Server kontaktiert, die Schrift ist eine Windows-Systemschrift | – | – |
| 1.23 | Design-Vorgaben von Hannes sind Abnahmekriterium | erfüllt: Mockups für signierte Konfiguration und Updates sind „von Hannes freigegeben“ und danach umgesetzt; ob die fertige Oberfläche dem Mockup entspricht, ist nur im Quelltext geprüft (STATUS: „nicht unter Windows“) | `docs/STATUS.md` (#321, #324) | 1.0 (Handtest vergleicht mit Mockup) |
| 1.24 | Hell oder dunkel, nie komplett dunkel | erfüllt: hell | `Design.xaml:9-12` | – |
| 1.25 | UX/UI-Planer vor Oberflächenbau, UI-Review mit Screenshots | **Lücke** (Prozess): neu seit 15.12.2026, in den bisherigen Tickets nicht nachweisbar (Mockups und Nutzer-Tests ja, Planer-Skizze und Screenshot-Review nein). Screenshots in Handy- und Desktop-Breite entfallen, Desktop-Screenshots bleiben möglich | `AGENTS.md` Teil B (kein Eintrag) | ab nächster UI-Änderung; für die Restarbeit an 1.0 mitführen |
| 1.26 | Mehrsprachigkeit (de/en, Sprachdatei je Sprache) | gilt für neue Apps; für HälpMi nicht verlangt. Stand: Texte stehen im Code (u. a. `FreigabeTexte.cs`, `SenderStatusTexts.cs`, `UpdateTexts.cs`), keine `.resx`-Dateien | `src/HaelpMi.Core/UpdateArea/UpdateTexts.cs` | 1.1+ (freiwillig; Zentralisierung der Texte hilft auch der Prüfung des Tons) |
| 1.27 | Leer-, Fehler- und Offline-Zustände freundlich mit Lösungsweg | teils: „Hintergrunddienst gerade nicht erreichbar - wird beim nächsten Start gemeldet“, „Keine Änderung zum Rückgängigmachen vorhanden.“ Systematisch nicht geprüft (Leere Listen im Dashboard) | `ConfigWindow.xaml.cs:197`; `AdminDashboardWindow.xaml.cs:969` | 1.0: leere Listen und Dienst-nicht-erreichbar im Handtest ansehen |
| 1.28 | Schrift `system-ui` | gilt nur für neue Apps. Stand: `Segoe UI Variable Text, Segoe UI` (Windows-Systemschrift), Consolas für Logs | `Design.xaml:85` | – |
| 1.29 | Farben: IT-Scholle-Blau als Basis, feste Statusfarben | Abweichung bewusst: HälpMi nutzt den Apple-nahen Akzent `#0071E3` (Teil B), nicht `#3A89BD`. Bis L24 (Statusfarben festlegen) offen | `Design.xaml:17`; Vorgabe L24 | Entscheidung der Projektleitung (siehe „Widersprüche“) |
| 1.30 | App-Icon aus einer SVG per Skript | teils: SVG ist die Quelle, die ICO fehlt in vier Größen (#161); kein Skript | `design/KATALOG.md` „Offen“; Ticket #161 | 1.1+ |
| 1.31 | Druck und PDF | n/z: HälpMi druckt nichts | – | – |

## 2. Modularität und Architektur

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 2.1, 2.15 | Vorhandenes zuerst suchen, Module übernehmen | erfüllt als Prozess (Teil A); Modulübernahme aus anderen Apps nicht einschlägig | `AGENTS.md` Teil A „Module“ | – |
| 2.2 | Ein Modul, eine Aufgabe, Grenzen in Teil B | erfüllt: Module und Grenzen stehen in Teil B (Core, UI, Agent, Config, InstallCreator, UpdateService) | `AGENTS.md` Teil B „Architektur“ | – |
| 2.3 | Kein Over-Engineering | erfüllt als Regel in Teil B. Altlast: ungenutzter Swap-Code (`UpdateOrchestrator`, `SwapDirectoryMover` u. a.) liegt im Repo | `AGENTS.md` Teil B „Code“; `docs/STATUS.md` „Nächste Schritte“ | 1.1+ (Entfernen, Folgeticket) |
| 2.4 | Keine festen Werte, alles konfigurierbar | **Abweichung, freigegeben**: Ports und Pipe-Namen fest, dauerhafte Ausnahme des Repo-Owners | `AppConstants.cs:10-30`; `AGENTS.md` Teil B „Ausnahmen“ | – (aber: Zeitwerte und Schwellen in `AppConstants.cs` prüfen, ob die Ausnahme sie abdeckt) |
| 2.5 | Fehler nie verschlucken, Typen, Formatierer und Linter Pflicht | **Lücke**: Linter und Formatierer fehlen (#162), in Teil B und STATUS als offen geführt. Fehler werden gezeigt und ins Log geschrieben (`ActionErrorHandler` mit `CrashLogger`) | `AGENTS.md` Teil B „Befehle“; `ActionErrorHandler.cs:16-21`; Ticket #162 | 1.0 (Teil A verlangt es; Bestandscode vorher in eigenem Format-Commit angleichen) |
| 2.6 | Kommentare sparsam, nur das Warum | **Abweichung** im Bestand: Kommentare mit Datum und „Nutzerwunsch 04.08.2026“, „Bugfix 09.08.2026“, lange Begründungsblöcke. Die Altlast räumt #22 auf (Teil B); die Vorgabe verlangt „keine Daten, Namen oder Ticketnummern im Code“ | `ConfigWindow.xaml.cs:206`; `AdminDashboardWindow.xaml:365,397`; `ActionErrorHandler.cs:6-13` | 1.1+ (#22) |
| 2.7 | Version an genau einer Stelle | **Abweichung, freigegeben bis #168**: `Directory.Build.props` und `installer/HaelpMiCommon.iss.inc` von Hand synchron | `AGENTS.md` Teil B „Ausnahmen von Teil A“ | 1.1+ (#168) |
| 2.8 | Neue Abhängigkeiten: Satz Begründung, CVE-Prüfung, Lockdatei, Freigabe | erfüllt als Regel (Teil B, Skill `dependency-check`); Lockdatei nicht gesondert geprüft | `AGENTS.md` Teil B „Befehle“ | Prüfung vor dem Release (Skill) |
| 2.10 | Produktivsysteme: Dry-Run, Sicherung, Rückweg | erfüllt für das Update: Sicherung, Selbsttest, Rückweg | `docs/entscheidungen/0012-…`; `docs/wissen/update-dienst.md` | – |
| 2.11 bis 2.14 | Muster (Ports/Adapter, reine Logik, Kalibrierung, Original recherchieren) | 2.12 erfüllt (`HaelpMi.Core` ohne UI); übrige n/z oder nur Muster | `AGENTS.md` Teil B | – |
| 2.16 | Kein fester Tech-Stack, Vorgaben kommen mit | erfüllt: Stack in Teil B festgehalten. Teil B verweist noch nicht auf die Vorgabe mit gelesenem Stand | `AGENTS.md` Teil B „Tech-Stack“ | 1.0: Verweis in Teil B (Geltung der Vorgabe, Punkt „Bestehende Projekte gleichen sich beim nächsten Meilenstein ab“) |

## 3. Sprache und Ton

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 3.1 | Doku, Oberfläche, Commits deutsch; neue Apps zusätzlich englisch | erfüllt (deutsch); Englisch nur für neue Apps | `AGENTS.md` Teil B „Projekt“ | – |
| 3.2 | Code englisch in neuen Projekten | n/z: HälpMi bleibt ausdrücklich deutsch (Vorgabe nennt es) | Vorgabe 3.2 | – |
| 3.3, 3.4 | Zweck und Zielgruppe festhalten; Ton nach Zweck | teils erfüllt: Handbuch mit `zielgruppe` im Front Matter (`nutzer`, `admin`, `entwickler`) und Kurzanleitung für Mitarbeiter; Nutzergruppen-Tester sind in der Org-Vorgabe geregelt. Für die Oberflächentexte gibt es keine dokumentierte Zielgruppen-Prüfung | `docs/handbuch/nutzer-kurzanleitung.md`, `admin-*.md` | 1.0: Nutzergruppen-Test (Mitarbeiter, Praxis-ITler, Admin) vor dem Release, Ergebnis im Release-PR |
| 3.5 | Einfache Sprache, Fachbegriffe erklärt | teils: Texte der Zulassung sind einfach („Prüfwörter“, „Admin-PC“); Begriff „Kreis“ und technische Meldungen der Ausnahmen sind nicht geprüft | `docs/wissen/pruefwoerter-liste.md` | 1.0 (im Nutzergruppen-Test) |
| 3.6 | Nichts erfinden, Platzhalter sichtbar | erfüllt: Platzhalter `[Kontakt Installationspartner]` ist sichtbar markiert und als Annahme geführt; offen bis zum Release | `docs/STATUS.md` (#324, #321 c) | 1.0 (Platzhalter vor dem Release füllen oder bewusst stehen lassen) |
| 3.7 | Entwürfe nie extern veröffentlichen, mechanisch prüfen | **Lücke**: Das Repo ist öffentlich; ob eine mechanische Platzhalter-Prüfung vor dem Release läuft, ist nicht belegt (das Release-Gate prüft Platzhalterschlüssel, nicht Texte) | `docs/wissen/anbieter-schluessel.md` (Gate); `docs/STATUS.md` | 1.0 (Release-Gate um „Platzhalter im Text“ ergänzen) |
| 3.8 bis 3.12 | Arbeitsweise mit Hannes | n/z für den Produktabgleich (gilt für die Sessions) | – | – |

## 4. Tests und Abnahme

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 4.1, 4.2 | Tests je Feature, Regressionstest, Nebenwirkungen getrennt | erfüllt: Core- und InstallCreator-Tests, Installer-Tests getrennt, E2E auf VMs | `AGENTS.md` Teil B „Befehle“, „E2E-Tests“ | – |
| 4.3 | Frische Instanz prüft vor Merge | erfüllt als Regel; in den Commit-Meldungen dokumentiert | `AGENTS.md` Teil A „Review“ | – |
| 4.4 | Nutzergruppen-Tester pro Meilenstein | **Lücke** für 1.0 bis jetzt: keine Spur eines Tests je Nutzergruppe für die Oberflächen (Handtest-Checkliste für den Repo-Owner ist da, #403). Zielgruppen: Mitarbeiter (Alarm empfangen, Hotkey), Praxis-ITler (Installation, Technik), Admin (Dashboard, Zulassung, Updates) | `docs/handbuch/handtest-1.0-hannes.md` | 1.0 |
| 4.5 | Oberflächen vor Release ansehen und nur mit der Tastatur bedienen; Screenshots | **Lücke**: Ein Tastatur-Durchgang und Screenshots kommen weder im Alpha-Testplan noch in der Handtest-Checkliste 1.0 vor (Suche nach „Tastatur“ ohne Treffer). Breiten 375/768/1440 n/z | `docs/handbuch/entwickler-alpha-testplan.md` | 1.0 |
| 4.6 | Feststecken: höchstens 3 Versuche | erfüllt (Teil B „Test-Stufen“) | `AGENTS.md` Teil B | – |
| 4.7, 4.8 | Kundenwege testen, „grün heißt gewollt“ | erfüllt: Inventar der Kundenaktionen, T-Fälle über Doppelklick und Klick, Negativtests | `docs/wissen/kundenaktionen-e2e.md`; `AGENTS.md` Teil B | – |

## 5. Pipelines und CI

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 5.1, 5.2 | Pipelines laufen automatisch | teils: CI und Installer-Lebenszyklus automatisch; E2E-Lauf per Label oder `gh workflow run` (ein Handgriff, aber vom Agent ausgelöst); Handtest bleibt Handarbeit des Repo-Owners (benannt) | `AGENTS.md` Teil B „E2E-Tests“ | – |
| 5.3 | CI mit Lint, Tests, Build | **Lücke**: Lint fehlt (#162); Build, Unit-Tests, gitleaks laufen. `ci.yml` läuft nicht bei Push auf `develop` (`.github/workflows/ci.yml:5-6`) | `docs/STATUS.md` „Bekannte Abweichungen“ | 1.0 (zusammen mit 2.5) |
| 5.4 | `scripts/ci.sh`, services-ci | erfüllt in Teilen: `scripts/ci.sh` existiert (angelegt in v0.48.56, zuletzt geändert in v0.48.57); Aufnahme in services-ci laut Vorgabe offen (L15, W13) | `scripts/ci.sh`; Vorgabe L15 | prüfen |
| 5.5, 5.6 | gitleaks, Dependabot, keine Umgehung der Hooks | erfüllt (aktiv seit v0.47.1) | `docs/STATUS.md` | – |
| 5.7 | Neue Projekte über `project-add` | n/z | – | – |

## 6. Freigaben, Secrets und Datenschutz

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 6.1 bis 6.7 | Freigaben, Root-Schritte, geteilte Dateien | n/z für das Produkt (Arbeitsweise). Hinweis: `AGENTS.md` Teil A „Autonomie“ von HälpMi sagt „Immer vorher fragen: Merge …“; die Vorgabe erlaubt Merge nach `develop` ohne Freigabe bei frischer Prüfung und grüner CI. Teil A ist laut Vorgabe angeglichen; ob die Kopie im Repo schon den neuen Stand hat, ist zu prüfen | `AGENTS.md` Teil A „Autonomie“, „Rollen“ | Teil-A-Update-Ticket („Teil A auf vX.Y.Z aktualisieren“) |
| 6.8 | Secrets nie im Repo, `.env` | **Abweichung, freigegeben**: kein `.env`; Schlüssel im Windows-Schlüsselspeicher, Update-Schlüssel in Vaultwarden | `AGENTS.md` Teil B „Ausnahmen“ | – |
| 6.10 | `local_only` nie in Logs | n/z (Kundendaten bleiben auf den PCs); Datenschutz-Regeln stehen in Teil B | `AGENTS.md` Teil B „Datenschutz“ | – |
| 6.11 | Demo- und Testdaten erfunden | erfüllt als Regel; Stichprobe der Tests und Screenshots nicht gemacht | `AGENTS.md` Teil B | prüfen vor Veröffentlichung von Screenshots |
| 6.12 | Datensparsamkeit, Eingaben validieren | erfüllt als Regel und im Umfang (Raum prominent, Nutzer klein); Prüfung von Eingaben im Netzpfad: signierte Konfiguration, Kundengruppen-Filter. Offen: Alarme, Quittungen, Boot-Calls ohne Ausweisprüfung (AP 10/11) | `AGENTS.md` Teil B „Datenschutz“; `docs/STATUS.md` | AP 10/11 sind laut STATUS 1.1 |
| 6.13 | Öffentliche Repos: Historie prüfen | erfüllt als Regel; Sonderfall: Repo ist öffentlich, die Vorgabe sagt „neue Projekte privat“ (8.10) | `AGENTS.md` Teil B „Projekt“ | – |
| 6.14, 6.15 | Keine Zusatzkosten, lokal vorbauen | n/z (Arbeitsweise) | – | – |

## 7 und 8. Doku, Repo, Branches

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 7.1, 7.2 | Ein Ort pro Zweck, Doku in jedem PR | erfüllt: `docs/STATUS.md`, `docs/entscheidungen/`, `docs/architektur.md`, `docs/betrieb.md`, `docs/handbuch/` mit Front Matter, CHANGELOG | Repo-Struktur | – |
| 7.3 | Entscheidungen mit Datum, Quelle, Grund | erfüllt (`docs/entscheidungen/0001` bis `0013`) | `docs/entscheidungen/` | – |
| 7.4 | Annahmen markieren und führen | erfüllt: „Offene Annahmen“ im STATUS; vor dem Release klären | `docs/STATUS.md` | 1.0 (Annahmen klären oder als bekannte Einschränkung eintragen) |
| 7.5 bis 7.10 | Übergabe, Register, `.md` | n/z bzw. erfüllt (Dokumente sind `.md`) | – | – |
| 8.1, 8.2 | Vorlage, privates Repo | **Abweichung, bewusst**: Repo öffentlich (source-available, Lizenz im Repo) | `AGENTS.md` Teil B „Projekt“ | – |
| 8.5, 8.7 | Ablauf mit Issue, Branch, PR, Squash, SemVer | erfüllt, mit freigegebener Abweichung (PATCH und Tag pro Merge nach `develop`) | `AGENTS.md` Teil B „Ausnahmen“ | – |
| 8.10 | Lizenz: privat, alle Rechte vorbehalten | gilt für neue Projekte; HälpMi hat eine eigene, noch nicht rechtlich geprüfte Lizenz | `AGENTS.md` Teil B „Rollen“ | 1.0: rechtliche Prüfung vor echtem Release (steht schon in Teil B) |

## 9. Betrieb neuer Dienste

n/z: HälpMi ist kein Homelab-Dienst, sondern wird auf Kunden-PCs installiert. Hosting, Authentik, Uptime Kuma und Backup entfallen. Zu 9.5 (freundliche Zustände) siehe 1.27.

## 10. Logging und Auswertung

| Nr. | Anforderung | Bewertung | Beleg | Zeitpunkt |
|---|---|---|---|---|
| 10.1, 10.2 | Ereignis-Log automatisch, Anbindung ans Calypso-Register | n/z im Produkt, mit Vorbehalt: Die App läuft auf Kunden-PCs ohne Zugang zum Homelab; ein Ereignis-Log ans Register würde Daten vom Kunden abfließen lassen und widerspricht „kein zentraler Server“. Für die Entwicklungs-Sessions gilt es (Abschlusszeile, Register) | `AGENTS.md` Teil B „Architekturprinzipien“ | Entscheidung der Projektleitung (siehe „Widersprüche“) |
| 10.3 | Fehlerhafte Ergebnisse erfassen | erfüllt für die Entwicklung (Negativtests, Befunde, E2E-Auswertung) | `AGENTS.md` Teil B „Test-Stufen“ | – |
| 10.4 | Abschlusszeile je Auftrag | erfüllt für Sessions (Auftragsdatei) | – | – |
| 10.5 | Audit-Log nach Teil A: Hash-Kette, Schutz, Aufbewahrung 1 Jahr | **Abweichung** (als bekannte Abweichung geführt): Das Audit-Log des Agents hat keine Hash-Kette, keine Aufbewahrung und keinen Schutz. Teilweise erfüllt: Zulassen und Sperren mit Hash-Kette (#343), `audit.log` mit Hash-Kette im Update-Dienst. Ereignisse „Freigabe, Stopp, Installation, Rückweg, Sperre, abgelehnte Signatur“ sind für 1.0 offen | `AuditLog.cs:10`; `docs/STATUS.md` „Bekannte Abweichungen“, Absatz zu 1.0 offen | 1.0 (wie in STATUS bereits genannt) |
| 10.6 | Betriebs-Log nach Teil A | teils: `BetriebsLog` gebaut (#227) mit Stufen, Tagesdateien; nur ein Teil der Module schreibt hinein; Grenzen 20 MB und 200 MB als Ausnahme festgelegt | `src/HaelpMi.Core/Diagnostics/BetriebsLog.cs:18`; `AGENTS.md` Teil B „Logging“ | 1.1+ (übrige Module anbinden), Update-Pfad vor 1.0 |
| 10.7 | Keine Secrets und Inhalte in Logs | erfüllt als Regel (Alarmtext nie im Audit); Stichprobe der Log-Zeilen nicht gemacht | `AGENTS.md` Teil B „Logging“ | prüfen im Handtest |

## Was für 1.0 nötig wäre (nur benannt, nichts geändert)

1. **Farbe und Kontrast (1.5a, 1.5b, 1.6, L24):** Zustände „zugeordnet“, „Mitglied“, „Sender/Empfänger“ zusätzlich mit Symbol oder Text (#157, #271); weiße Schrift auf `Success`, `Warning`, `OnMyWay`, `Danger`, `AlarmClose` und Toast-Nebentexte auf AA (4,5:1) bringen oder dunkle Schrift verwenden; Statusfarben mit Symbol, kein Dunkelgrün. Zuerst das Alarmfenster.
2. **Fehlermeldungen (1.7):** die häufigen Fälle mit Lösungsweg (Dienst nicht erreichbar, Datei gesperrt, Signatur abgelehnt).
3. **Linter und Formatierer (2.5, 5.3, #162).**
4. **Audit-Log und Update-Ereignisse (10.5)**, wie in STATUS bereits als offen geführt.
5. **Nutzergruppen-Test und Tastatur-Durchgang (4.4, 4.5, 3.3):** je ein frischer Tester für Mitarbeiter, Praxis-ITler, Admin; Handtest nur mit Tastatur; Ergebnis im Release-PR. Dazu: leere Listen und „Dienst nicht erreichbar“ ansehen (1.27) und die Platzhalter im Text klären (3.6, 3.7).
6. **Verweis in Teil B auf die Vorgabe** mit gelesenem Stand (Geltung, 2.16). Dieser Eintrag ändert `AGENTS.md`; das darf nur der Regel-Verantwortliche (Teil A „Rangfolge“), nicht diese Analyse.
7. **Löschen eines Geräts (1.4):** nicht umkehrbar und ohne Nachfrage; Bestätigung mit Folgen davor (oder Rückgängig).
8. **Barrierefreiheit der Install-Creator-Listen (#273)** (Entwickler-Tool; kann hinter die Kundenpunkte).

## Was später reicht (1.1+)

Schnellfilter, Sortierung per Klick und Suchfeld ab 10 Einträgen (1.8, #251; falls „alle Projekte mit Oberfläche“ strikt gilt, in die 1.0-Liste ziehen); Spinner und Zähler als Ladeanzeigen (1.10); Token „Text auf Akzent“ statt `Foreground="White"` (1.12); Texte zentral und mehrsprachig (1.26, freiwillig); App-Icon-Skript und ICO-Stufen (1.30, #161); Planer-Skizze und Screenshot-Review ab der nächsten UI-Änderung (1.25); Kommentar-Altlasten (2.6, #22); Version an einer Stelle (2.7, #168); Swap-Code entfernen (2.3); Betriebs-Log in allen Modulen (10.6); Mockups als Webseite (1.16, 1.17).

## Widersprüche und Lücken der Vorgabe selbst (für die Koordination, die sie gebündelt vorlegt)

1. **Ereignis-Log ans Register (10.1, 10.2) gegen Kundenprodukt:** „Gilt für jede App“. Für ein Produkt, das auf fremden PCs ohne Homelab-Zugang läuft, ist das nicht umsetzbar und widerspricht dem Architekturprinzip „kein zentraler Server“ und der Datensparsamkeit. Die Vorgabe sollte Produkte für Kunden ausnehmen oder auf die Entwicklung begrenzen.
2. **Akzentfarbe (1.29):** IT-Scholle-Blau als Basis für Geschäftsapps; HälpMi verwendet `#0071E3` (Teil B „Design-System“ mit Apple-naher Anmutung) und ist ein Kundenprodukt. Unklar, ob HälpMi als „Geschäftsapp“ gilt oder bewusst abweicht. Dazu fehlen die Statusfarben (L24).
3. **Bestehende Projekte (Geltung, 1.14, 1.28, 3.2):** Die Vorgabe sagt „gleichen sich beim nächsten Meilenstein ab“ und zugleich, dass Schrift, Icons und Code-Sprache bestehender Projekte nicht umgestellt werden. Welche Punkte für HälpMi verbindlich werden (z. B. 1.8 Schnellfilter, 1.25 Planer), ist nicht je Punkt gekennzeichnet.
4. **Schnellfilter (1.8):** „für alle Projekte mit Oberfläche“, aber L9 führt die Übernahme als offene Aufgabe der Vorlage. HälpMi hat dazu #251 ohne Entscheidung, ob es in 1.0 gehört.
5. **Merge ohne Freigabe (6.1) gegen Teil A in HälpMi:** `AGENTS.md` Teil A (Blueprint-Stand v1.0.0) sagt „Immer vorher fragen: Merge“; die Vorgabe sagt, Teil A sei angeglichen. Der Stand im Repo ist nicht nachgezogen, bis das Ticket „Teil A auf vX.Y.Z aktualisieren“ läuft.
6. **Mobil-Zwang (1.1, 1.19, 1.25):** Die Regeln „Desktop und Mobil immer zusammen“ und Prüfbreiten gelten ausdrücklich für Web. Für native Desktop-Apps fehlt eine Aussage; hier als n/z gewertet.
7. **Kontrast ohne Maßzahl:** 1.5 verlangt „ausreichend“ und WCAG 2.2 AA „für Web und Apps“; für Statusfarben fehlt die Vorgabe der Mindestwerte (L24). Hier mit AA (Text 4,5:1, Bedienelemente 3:1) gerechnet.
8. **Tastatur und Screenreader bei Fenstern, die den Fokus erzwingen:** Das Alarmfenster nimmt den Vordergrund (Forced-Foreground, Teil B). Die Vorgabe sagt nichts, wie das mit „vollständig per Tastatur bedienbar“ und dem Screenreader zusammengeht (siehe #244).
9. **Quellen mit `M:` (Geltung):** Mehrere Punkte (1.16, 1.17, 6.3, 6.7) stützen sich auf Mac-Memory, von services nicht lesbar (L21); hier nur nach dem Wortlaut der Vorgabe bewertet.

## Methode und Grenzen

Quelltext, `design/`, `docs/` und die genannten Tickets gelesen; keine Programmläufe, keine VMs, keine E2E. Kontrastwerte aus den Hexwerten in `design/xaml/Design.xaml` nach der WCAG-Formel gerechnet. Nicht untersucht: einzelne `MessageBox`-Texte im Agent, in `HaelpMi.Config` und im Install-Creator auf Folgen und Lösungsweg; Install-Creator-Fenster (Entwickler-Tool); Handbuch-Seiten auf Ton. Ticket #244 konnte nicht aus GitHub gelesen werden (Netzfehler); der Stand stammt aus `docs/STATUS.md`.
