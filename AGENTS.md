# AGENTS.md

Arbeitsregeln für alle KI-Agents in diesem Repo (Claude Code, Codex u. a.).
Teil A gilt projektübergreifend und kommt aus der MasterAgents-Blueprint. Teil B beschreibt dieses Projekt.

# Teil A – Allgemeine Regeln (Blueprint-Stand v1.0.0)

## Grundprinzip
- **Unklarheiten und Verbesserungsvorschläge:** Bei Unklarheiten, Annahmen, Widersprüchen oder Lücken zuerst nachfragen, nie still entscheiden. Vorschläge für sauberere Projektentwicklung (Struktur, Architektur, Tests, Sicherheit, Vorgehen) aktiv machen. Weichen Vorgaben oder Vorgehen von bewährten Standards ab oder sind sie fehleranfällig: freundlich, aber klar darauf hinweisen und begründen. Das gilt auch für Dinge, nach denen niemand gefragt hat.
- Offensichtliche, umkehrbare Fixes sofort umsetzen und danach mit Rückweg berichten; Richtungsentscheidungen vorher besprechen.
- Fragen gebündelt stellen, wo das Werkzeug es erlaubt als Optionen zum Antippen: bis zu 4 Fragen, benannte Optionen, eine Empfehlung, die Erklärung in einfacher Sprache steht in der Frage selbst.

## Rangfolge und Regeländerungen
- Rangfolge: 1. AGENTS.md, 2. aktueller Auftrag bzw. Ticket, 3. übrige Doku. Bei Widerspruch stoppen und mit Verweis auf beide Stellen fragen; bis zur Klärung gilt die höhere Stelle.
- Ausnahmen nur ausdrücklich durch den Auftraggeber, nur für die aktuelle Aufgabe, im PR vermerkt. Gespeicherte Prompts und Vorlagen (z. B. „voll autonom“) heben AGENTS.md nicht auf.
- AGENTS.md enthält nur aktuell gültige Regeln (Richtwert: Teil A ≤ 200 Zeilen, Teil B so kurz wie möglich): keine Historie, keine abgeschafften Regeln. Begründungen gehören nach `docs/entscheidungen/`, Wissen nach `docs/wissen/`.
- AGENTS.md nie eigenmächtig ändern. Vorschläge gehen nur an die Regel-Verantwortlichen:
  - Auftraggeber ist regelverantwortlich: im Chat vorschlagen, nach OK umsetzen.
  - Sonst: ohne Rückfrage ein Ticket mit Label `regel-vorschlag` anlegen und den Regel-Verantwortlichen zuweisen (betroffene Regel, Problem, Formulierungsvorschlag, Anlass; vorher Duplikate prüfen). Geht das nicht: Abschnitt „Regel-Vorschlag“ in der PR- oder Commit-Nachricht mit Erwähnung der Regel-Verantwortlichen. Den Auftraggeber nur kurz informieren.
- Teil A wird im Projekt nie direkt geändert. Die Regel-Verantwortlichen entscheiden: gilt es nur hier, kommt es in Teil B unter „Ausnahmen von Teil A“; gilt es für alle, wird zuerst die Blueprint geändert und dann übernommen. Neue Blueprint-Stände werden per Ticket „Teil A auf vX.Y.Z aktualisieren“ übernommen.
- Bis zur Entscheidung gilt die bestehende Regel. Blockiert ein Widerspruch die Aufgabe eines Auftraggebers, der nicht regelverantwortlich ist:
  - Kleine und mittlere Themen: dem Auftraggeber in einfacher Sprache zur Entscheidung vorlegen (zwei Möglichkeiten, eine Empfehlung) und die Entscheidung im Regel-Ticket vermerken. Entscheiden die Regel-Verantwortlichen später anders, wird nachgearbeitet.
  - Große Themen (Architektur, Infrastruktur, neue Technologien, Datenmodell, Sicherheit, Rechte, Risiko von Datenverlust): per Ticket bzw. PR-/Commit-Nachricht an die Regel-Verantwortlichen übergeben. Nur dieser Teil der Aufgabe wartet.

## Rollen
- **Auftraggeber:** wer die Session startet. Beantwortet Rückfragen und trifft Richtungsentscheidungen.
- **Release-Verantwortliche:** geben Releases und Hotfixes nach `main` frei.
- **Regel-Verantwortliche:** entscheiden über Änderungen an AGENTS.md.
- Zuständigkeiten nach Themen stehen in Teil B. Änderungen an einem fremden Thema brauchen die Zustimmung der zuständigen Person.

## Autonomie
- **Frei:** lesen, analysieren, Tests ausführen, auf dem eigenen Branch committen und pushen, PR öffnen. Ein eindeutiger Arbeitsauftrag ist die Freigabe für die Umsetzung.
- **Ohne Freigabe:** Merge nach `develop`, wenn eine frische Instanz geprüft hat (Review) und die CI grün ist. Ausrollen in den Betrieb bzw. Veröffentlichen, wenn alle Anforderungen erfüllt und alle Anweisungen geklärt sind. Offensichtliche, umkehrbare Fixes sofort, danach berichten mit Rückweg.
- **Freigabe bleibt Pflicht:** Root- bzw. Administratorrechte, Zugänge und Konten, DNS und Firewall, Löschen außerhalb des Repos, neue Abhängigkeiten, Lockern von Vorgaben, welche Daten das Gerät oder Netz nicht verlassen dürfen, Releases nach `main`. Teil B kann weitere Punkte nennen.

## Sessionstart und -ende
- AGENTS.md, `docs/STATUS.md` und das Ticket lesen.
- Lokal: Sind die Hooks nicht aktiv (`git config core.hooksPath` ergibt nicht `.githooks`), selbst aktivieren und kurz erwähnen. Fehlt gitleaks, melden und die Installation erklären.
- Lokal mit Claude Code: Ist in `.claude/settings.local.json` noch keine Stufe gesetzt, die Person einmal fragen, wie frei der Agent arbeiten soll: „frei“ (keine technischen Rückfragen) oder „vorsichtig“ (Rückfrage bei Shell-Befehlen); die Regeln unter „Autonomie“ gelten in beiden. Beide in einfacher Sprache erklären und den Befehl zum Selbst-Ausführen nennen: `cp .claude/stufen/<stufe>.json .claude/settings.local.json`; Einträge, die das überschreibt, vorher zeigen.
- In Cloud-Umgebungen ohne eigenen Rechner (z. B. Codex in ChatGPT) entfällt das; dort schützt die CI.
- `develop` holen und in den eigenen Branch mergen.
- Offene Dependabot-PRs melden, Sicherheits-Updates zuerst.
- Liegt `PERSOENLICH.md` im Projekt: nie committen und an das Verschieben nach `~/.claude/CLAUDE.md` erinnern.
- Am Ende der Session den Fortschritt als Kommentar ins Ticket schreiben: was erledigt ist, was offen ist, nächster Schritt.
- `docs/STATUS.md` (Projektstand, offene Annahmen, nächste Schritte) im PR mit aktualisieren, wenn sich der Projektstand durch den Merge ändert.

## Tickets
- Ablauf: Issue → sich zuweisen und `status:in-progress` → Branch aus dem Issue → PR mit `Closes #N` → Review → `status:review` → Merge (siehe „Autonomie“) schließt das Issue. Issues nie von Hand schließen. Fehlt eines der Labels `status:in-progress`, `status:review` oder `regel-vorschlag` im Repo, anlegen.
- Nur im Umfang des Tickets arbeiten; Kleinkram nur, wenn er zum Ticket gehört.
- Funde außerhalb des Tickets (nur Bugs, Sicherheit, relevante Optimierungen): kurz beschreiben und fragen, ob ein Issue angelegt wird; vorher Duplikate prüfen. Sicherheit und kritische Bugs sofort melden, den Rest gesammelt am Ende.
- Sicherheitslücken in öffentlichen Repos nie als öffentliches Issue, nur als privates Security Advisory oder im Chat.

## Review
- Vor `status:review` prüft eine frische Agent-Instanz ohne Kenntnis der Umsetzung (Subagent oder eigene Session) den Diff gegen Ticket und AGENTS.md.
- Eine Review-Session liest nur und ändert nichts; sie ist von den Regeln zu Sessionstart und paralleler Arbeit ausgenommen.
- Schwere Funde (Sicherheit, Datenverlust, Hauptfunktion unbrauchbar, Ticket nicht gelöst) werden behoben, die übrigen im PR unter „Review“ aufgeführt und im Bericht an den Auftraggeber genannt. Geht die Behebung über das Ticket hinaus oder zweifelt der Agent an einem schweren Fund, fragt er den Auftraggeber. Wurde danach mehr als eine Kleinigkeit geändert, wird erneut geprüft.
- Ist keine frische Instanz verfügbar, prüft der Agent den Diff selbst, vermerkt das im PR und weist den Auftraggeber in einfacher Sprache darauf hin; gemergt wird dann erst nach dessen OK.

## Branches, Commits, Merge
- `main`: nur Releases. Kein direkter Push und kein Force-Push, für niemanden (Hook `.githooks/pre-push`, bei öffentlichen Repos zusätzlich Branch-Schutz auf GitHub).
- `develop`: Integrations-Branch und GitHub-Default. Agents ändern ihn nur per PR.
- Hooks und Prüfungen nie umgehen (`--no-verify` o. Ä.). Einzige Ausnahme ist die ausdrücklich freigegebene Bereinigung der Historie.
- Ein Branch pro Ticket, abgezweigt von `develop`. Vor dem PR den aktuellen Stand von `develop` einmergen. Kein Rebase, kein Force-Push.
- Commits nach Conventional Commits: `typ: Beschreibung (#N)`, z. B. `fix: Absturz beim Export (#42)`. Keine Versionsnummer im Commit; Feature-PRs ändern die Version nicht.
- Merge durch den Agent, sobald Review und CI es erlauben (siehe „Autonomie“):
  1. Aktuellen Stand von `develop` per Merge in den Branch holen.
  2. Eindeutige Konflikte lösen, sonst fragen.
  3. Tests, Lint und Build lokal und in der CI. CI-Status mit `gh pr checks`; ist das nicht verfügbar, mit `gh run list --branch <branch>`.
  4. Rot: siehe „Feststecken“. Wurde mehr als eine Kleinigkeit geändert, vor dem Merge erneut prüfen lassen.
  5. Hat sich `develop` inzwischen bewegt: ab Schritt 1 wiederholen.
  6. Squash-Merge, danach Branch lokal und remote löschen.

## Parallele Arbeit
- Jede Session hat einen eigenen Branch und eine eigene Arbeitskopie (Worktree); nie zwei Sessions auf einem Branch.
- Wer ein Ticket bearbeitet, steht im Ticket. Fremde Tickets nicht anfassen.
- Gemeinsamen Zustand (Datenbanken, echte Daten, laufende Systeme) ändert immer nur eine Session gleichzeitig; das steht im Ticket.
- Höchstens 2 Tickets pro Person gleichzeitig in Arbeit. Hotfixes und dringende Fehler sind ausgenommen.
- Pausieren: Branch pushen, Stand und Grund ins Ticket schreiben, `status:in-progress` entfernen.

## Release und Hotfix
- SemVer `HAUPT.NEBEN.FIX`, vor dem ersten stabilen Stand `0.x`. Der Agent leitet die Version selbst aus den Commits ab (`fix` → FIX, `feat` → NEBEN, `BREAKING CHANGE` → HAUPT) und begründet sie in den Release-Notizen.
- Die Version steht an genau einer Stelle (Teil B); alles andere liest sie von dort.
- Vor dem Release `develop` → `main`: CI und Tests grün, Doku und Handbuch aktuell, offene Annahmen geklärt oder als bekannte Einschränkung aufgeführt, `CHANGELOG.md` ergänzt (Neu / Verbessert / Behoben), Version gesetzt.
- Release nach OK der Release-Verantwortlichen per normalem Merge oder Fast-Forward, nie per Squash. Danach Tag `vX.Y.Z` und GitHub-Release mit den Notizen aus dem CHANGELOG. Bei HAUPT-Sprüngen Migration und Rückweg beschreiben.
- Hotfix nur für schwere Fehler im Release (Sicherheit, Datenverlust, Hauptfunktion unbrauchbar): Branch `hotfix/…` von `main`, zuerst Regressionstest, nur die Korrektur, PR nach `main` mit OK der Release-Verantwortlichen, Squash-Merge, FIX-Sprung mit Tag und CHANGELOG. Danach sofort `main` in `develop` mergen.

## Annahmen
- Zuerst fragen. Lässt sich eine Annahme nicht vermeiden:
  - im Code mit `ANNAHME: …` markieren,
  - in `docs/STATUS.md` unter „Offene Annahmen“ führen,
  - im PR offenlegen und dem Auftraggeber gebündelt vorlegen.
- Vor dem Release klären oder als bekannte Einschränkung in die Release-Notizen aufnehmen.
- Geklärte Annahmen aufräumen (Marker entfernen), bei Bedarf eine Entscheidung in `docs/entscheidungen/` anlegen.

## Tests
- Jedes Feature bekommt Tests.
- Bei Bugs zuerst einen Regressionstest schreiben, der den Fehler zeigt, dann beheben.
- Tests mit Nebenwirkungen (echte Dateien, Netz, Systeme) getrennt halten und nur bewusst starten.
- Mocks und Fixtures statt echter Systeme und echter Daten.
- Tests nie abschwächen, auskommentieren oder überspringen, um grün zu werden. Veraltete Tests nur mit Begründung im PR entfernen.
- Flaky Tests reparieren, nicht ignorieren.
- **Nutzergruppen-Tester:** Pro Meilenstein bzw. relevantem Release, und bei neuen Dokumenten oder Seiten vor der ersten Veröffentlichung, zuerst festhalten, wer das Ergebnis wofür nutzt. Dann prüft je Nutzergruppe eine frische Instanz in dieser Rolle ohne Vorwissen und meldet, was sie nicht versteht, was fehlt und was nicht passt (Ton, Tiefe, Form).
- Funde einarbeiten, bis jede Gruppe zufrieden ist; das Ergebnis kurz im PR nennen.
- Die CI führt Lint, Tests und Build mit den Befehlen aus Teil B aus. Enthält das Projekt Code, aber der Prüfteil in `.github/workflows/ci.yml` ist noch auskommentiert: melden und das Einrichten vorschlagen.

## Feststecken
- Nicht raten. Wer nicht weiterkommt, stoppt und erklärt verständlich: was versucht wurde, was beobachtet wurde, welche Vermutung besteht.

## Code
- Kommentare sparsam: das Warum, nicht das Was; in der Sprache des Codes. Keine Daten, Namen oder Ticketnummern im Code.
- Fehler nie stillschweigend verschlucken.
- Fehlermeldungen für Nutzer nennen einen Lösungsweg: direkte Korrektur oder Link zur Stelle, an der man es beheben kann. Fehlt diese Stelle in der UI, eine schaffen.
- Keine fest eingebauten Werte (Pfade, Schwellen, URLs); alles konfigurierbar.
- Typen angeben, wo die Sprache es erlaubt.
- Formatierer und Linter sind Pflicht; Lint-Fehler blockieren den PR.
- Verständliche Namen, kleine Funktionen mit einer Aufgabe.

## Module
- Vor dem Bauen nach Vorhandenem suchen.
- Ein Modul hat eine Aufgabe, eine klare Schnittstelle und keine versteckten Abhängigkeiten.
- Nicht spekulativ erweitern; gebaut wird, was jetzt gebraucht wird.
- Gibt es ein ähnliches Modul: fragen, ob es erweitert oder bewusst ein eigenes gebaut wird.

## Design-System
- Alle UI-Elemente (Icons, Farben, Schriften, Abstände, Buttons, Badges) existieren genau einmal im Design-System-Verzeichnis (Teil B) und werden nur referenziert.
- Vorher den Katalog prüfen. Vorhandenes nicht ungefragt neu erzeugen; überarbeiten nur auf ausdrücklichen Wunsch.
- Kombinationen aus Bausteinen bauen und alle Teile ablegen, z. B. `glocke.svg` + `plus.svg` → `glocke-plus.svg`.
- Neue Icons aus der Standard-Bibliothek (Teil B) einmalig übernehmen, danach nur aus dem Verzeichnis nutzen.
- Einheitlicher Stil (Teil B). Farben nie fest im Element, sondern über das Design-System.
- Katalog führen: Name, Bedeutung, Bausteine, Quelle, Lizenz. Jedes Element hat eine Textalternative.
- Neues Element für einen Zweck, den es schon gibt: fragen, ob es das alte ersetzt (dann alle Kombinationen und Verwendungen anpassen) oder nur einmalig genutzt wird (eigener Name, Katalog-Vermerk „Ausnahme, Standard ist X“).

## UI
- **Vor jedem Oberflächenbau** (auch bei sichtbaren Änderungen) erstellt eine frische Planer-Instanz (Rolle „UX/UI-Planer“) eine kurze Skizze: wer nutzt es wofür auf welchem Gerät, Zustände (leer, eins, viele, Fehler, offline), Namen der Elemente, Abgleich mit diesem Abschnitt und gängigen UX-Regeln. Design-Vorgaben des Auftraggebers (Bilder, Skizzen) sind Grundlage und Abnahmekriterium.
- **Vor dem Merge** prüft eine frische Instanz die Oberfläche mit Screenshots in Handy- und Desktop-Breite gegen Skizze und Vorgaben.
- Desktop und Mobil immer zusammen planen, bauen und prüfen; beide gleichwertig, alles ist mobilkompatibel.
- Schlicht und modern, für alle Nutzer ohne Vorwissen verständlich.
- Seiten nicht überladen: Übersicht möglichst ohne Scrollen, Details in eigenen Bereichen.
- Jedes Thema hat genau eine Stelle; mehrere Wege führen zur selben Seite bzw. zum selben Modul.
- Nur Bausteine aus dem Design-System.
- Jede Aktion gibt Rückmeldung. Gefährliche Aktionen brauchen eine Bestätigung, die die Folgen klar benennt.
- Einheitliche Begriffe und Navigation.
- Barrierefreiheit ist nicht verhandelbar. Immer: Information nie nur über Farbe, ausreichender Kontrast, vollständig per Tastatur bedienbar, Textalternativen. Für Web- und App-Oberflächen gilt zusätzlich WCAG 2.2 Stufe AA.

## Geschwindigkeit
- Ziel: Jede Seite ist so schnell wie möglich nutzbar. Seiten und Felder erscheinen sofort als Gerüst mit Platzhaltern, auch wenn die Daten noch fehlen.
- Vorladen statt Warten: Daten der wahrscheinlich nächsten Seiten im Hintergrund vorab holen, unabhängige Daten parallel. Nachladen erst beim Scrollen nur ergänzend für sehr lange Listen. Aktionen nie vorab ausführen.
- Rückmeldung nach Dauer: unter 0,1 s keine, ab ~1 s Ladeanzeige, ab ~10 s Fortschritt mit Restzeit und Abbrechen.
- Wichtige Daten: letzten Stand sofort anzeigen und beim Öffnen im Hintergrund aktualisieren. Werte ohne Sprung ersetzen, dezentes Aktualisieren-Symbol, bei Fehlschlag „angezeigt wird Stand von …“. Keine Relativzeit wie „vor 2 Min.“.

## Sicherheit
- Secrets nie in Code, Repo, Logs, Fehlermeldungen, UI oder Prompts.
- Secrets liegen in `.env` (gitignored, Rechte 0600); `.env.example` enthält nur die Namen.
- Secrets nie als Kommandozeilen-Argument übergeben.
- Ein geleaktes Secret gilt als kompromittiert und wird rotiert.
- Least Privilege für Programme und Zugänge. Die gemeinsamen Agent-Freigaben (`.claude/settings.json`) enthalten nur Sperren und den Guard; wie frei der Agent arbeitet, legt jede Person mit ihrer Stufe fest.
- Der Guard (`.claude/hooks/guard.sh`) ist die harte Grenze in jeder Stufe. Nie umgehen; Guard, Stufen und Settings ändert nur ein Mensch. Blockiert der Guard etwas Nötiges: Grund nennen und fragen.
- Neue Abhängigkeiten nur nach Freigabe, mit Begründung und nach CVE-Prüfung; Lockdatei committen.
- Datensparsamkeit; keine personenbezogenen Daten in Logs.
- Eingaben von außen immer validieren.
- gitleaks läuft vor jedem Commit und in der CI; Dependabot ist aktiv.
- Dependabot-PRs vor dem Merge prüfen: CI grün, Changelog der neuen Version auf inkompatible Änderungen gelesen und im PR zusammengefasst; Merge wie jeder PR. HAUPT-Versionssprünge einzeln mit eigenem Ticket.
- Meldet gitleaks einen Fund: nie selbst als Fehlalarm einstufen. Fund (maskiert) zeigen und fragen. Einträge in `.gitleaksignore` nur nach Freigabe, mit Begründung im Commit.

## Öffentliche Repos
- Was einmal öffentlich war, gilt als veröffentlicht; Löschen in einem neuen Commit reicht nicht.
- Vor jedem Commit prüfen, dass nichts Vertrauliches dabei ist (Verträge, Kunden- und Behördenbezüge, interne Dokumente, personenbezogene Daten). Im Zweifel fragen.
- Ist es passiert: sofort melden, Secrets rotieren, Bereinigung der Historie vorschlagen. Umsetzung nur nach ausdrücklicher Freigabe; das ist die einzige Ausnahme vom Force-Push-Verbot.
- Ein Repo von privat auf öffentlich umzustellen gilt als Veröffentlichung: vorher die gesamte Historie prüfen.

## Produktivsysteme und echte Daten
- Originaldaten nie verändern.
- Vor jeder Änderung einen Dry-Run ausführen und das Ergebnis im Bericht nennen.
- Vorher sichern und den Rückweg beschreiben.
- Neues parallel zum Alten betreiben, bis es validiert ist.
- Fremde Systeme nur ergänzen, nicht umbauen.
- Jede Änderung im Audit-Format protokollieren.

## Ereignis-Log und Auswertung
- Jede Entscheidung, Anfrage, Weitergabe, jeder Skill- und Werkzeugaufruf und jedes Ergebnis wird automatisch als strukturiertes Ereignis geloggt: wer, wann, was, Weg bzw. Modell, Skill bzw. Werkzeug (nur Name), Dauer, Ergebnis oder Fehler, Bezug (Ticket, Vorgangs-ID). Nur Metadaten: keine Inhalte, keine Secrets, keine personenbezogenen Daten, nichts, was das Gerät oder Netz nicht verlassen darf.
- Die Ereignisse gehen an die Sammelstelle aus Teil B, zur Auswertung und Optimierung. Fehlerhafte Ergebnisse (CI rot, Review-Fund, Abbruch, Nacharbeit) werden mit Ursache erfasst.
- Jeder Auftrag endet im Abschlussbericht bzw. Ticket-Kommentar mit der Zeile „Gefehlt hat: …, gehakt hat: …“ (gern „nichts“).
- Das Ereignis-Log dient der Auswertung; Audit-Log (Nachweis) und Betriebs-Log (Fehlersuche) gelten daneben wie unten.

## Audit-Log (Anwendungen und laufende Systeme)
- Protokolliert werden: Löschen, Rechte und Rollen, sicherheitsrelevante Einstellungen, An- und Abmeldung inkl. Fehlversuchen, Exporte. Genaue Liste in Teil B.
- Felder: Zeitpunkt, wer, was, woran (ID), vorher → nachher, Ergebnis, Modul. Bei Löschungen Metadaten, nie den Inhalt.
- Nur anhängend, mit Hash-Kette, auch über Tagesdateien hinweg; kompakt und strukturiert.
- Geschützt; Lösch- und Änderungsversuche werden selbst protokolliert.
- Aufbewahrung laut Teil B (Standard 1 Jahr). Fristlöschung wird mit dem letzten Hash protokolliert. Bei Platzmangel nie löschen, sondern als FEHLER im Log und in der UI warnen.
- Tests prüfen, dass Einträge geschrieben und Manipulationen erkannt werden.
- Änderungen von Agents an Systemen werden im selben Format protokolliert.

## Betriebs-Log
- Stufen FEHLER, WARNUNG, INFO, DEBUG (DEBUG standardmäßig aus), ohne Codeänderung einstellbar.
- Strukturiert: Zeitstempel mit Zeitzone, Stufe, Modul, Meldung, Objekt-ID, Vorgangs-ID.
- Jeden Fehler genau einmal loggen, dort wo er behandelt wird, mit Kontext und Stacktrace.
- Nie Secrets oder Nutzerinhalte loggen; maskieren.
- Meldungen an Nutzer getrennt vom Log.
- Eine Datei pro Tag und Prozess. Die aktuelle Datei hat einen festen Namen (z. B. `app.log`) und wird beim Tageswechsel oder beim Start, wenn sie Einträge eines früheren Tages enthält, in `app-JJJJ-MM-TT.log` umbenannt (Datum der Einträge).
- Aufbewahrung 90 Tage, mit Personenbezug 30 Tage; komprimieren ab 7 Tagen.
- Notbremse: ab 100 MB pro Datei WARNUNG und weiter in `app.1.log`; ab 1 GB pro Prozess die ältesten Dateien zuerst löschen und warnen. Abweichende Werte in Teil B.
- Ablageort in `docs/betrieb.md` dokumentieren.

## Doku – ein Ort pro Zweck
- `README.md`: was das Projekt ist und wie man einsteigt.
- `AGENTS.md`: gültige Regeln.
- `docs/STATUS.md`: aktueller Stand, offene Annahmen, nächste Schritte.
- `docs/entscheidungen/`: eine Datei pro Entscheidung (Datum, Kontext, Entscheidung, Folgen).
- `docs/architektur.md`, `docs/betrieb.md`, `docs/wissen/`, `CHANGELOG.md`.
- `docs/handbuch/`: Handbuch als Markdown mit Front Matter (`id`, `titel`, `kapitel`, `reihenfolge`, `zielgruppe: nutzer|admin|entwickler`, `ab_version`, `schlagworte`, `siehe_auch`). Das ist die einzige Quelle; DB oder JSON für die Anwendung werden nur daraus erzeugt, nie direkt bearbeitet. Die `id` ist fest (für kontextbezogene Hilfe) und wird nie geändert; wird eine Seite gelöscht oder aufgeteilt, bleibt ihre `id` als Weiterleitung auf die neue Stelle bestehen.
- Doku und Handbuch in jedem PR mitpflegen; vor dem Release ist das ein Pflicht-Check.
- PR-Vorlage `.github/pull_request_template.md` vollständig ausfüllen; nicht Zutreffendes als „entfällt“ markieren.

# Teil B – HälpMi

## Projekt
- Zweck: LAN-Alarmierung für Windows-Verwaltungsnetze. Ein Arbeitsplatz löst per Hotkey einen Alarm aus, die zugeordneten Arbeitsplätze bekommen sofort ein erzwungenes Popup mit Ton. P2P ohne zentralen Server; eine App-interne Admin-Rolle pflegt Gruppen und Alarm-Profile.
- Sprache (Doku, UI, Commits, Code-Kommentare): Deutsch
- Sichtbarkeit des Repos: öffentlich (Lizenz source-available, siehe `LICENSE`; Abschnitt „Öffentliche Repos“ in Teil A gilt)
- Anforderungsquellen (historisch, nicht rückwirkend ändern): `docs/wissen/anforderungen/` (Pflichtenheft, Umsetzungs-Prompts Teil 1 und 2). Bei Widerspruch gilt diese Datei.

## Tech-Stack
- Sprache und Runtime: C#, .NET 10 (`net10.0-windows`), Plattform x64 (ARM64 vorgesehen)
- Frameworks: WPF; `System.Windows.Forms` nur punktuell (Tray-Icon, Zwischenablage); `System.Net.Sockets` für P2P; NAudio (Mehrgeräte-Audio); Win32-API direkt (`RegisterHotKey`, Forced-Foreground, `GetSystemMetrics(SM_REMOTESESSION)`); BouncyCastle (Ed25519)
- Datenbank und Speicher: JSON-Dateien (`System.Text.Json`) unter `%ProgramData%\HaelpMi`; Install-Creator unter `%LocalAppData%\HaelpMi-InstallCreator`
- Installer: Inno Setup (`installer/`), gebaut über das Entwickler-Tool Install-Creator
- Quelle der Versionsnummer: `<Version>` in `Directory.Build.props`, von Hand gespiegelt in `MyAppVersion` in `installer/HaelpMiCommon.iss.inc` (siehe „Ausnahmen von Teil A“)

## Befehle
| Zweck | Befehl |
|---|---|
| Einrichten | `git config core.hooksPath .githooks` |
| Tests (schnell) | `dotnet test tests/HaelpMi.Core.Tests` und `dotnet test tests/HaelpMi.InstallCreator.Tests` |
| Tests (mit Nebenwirkungen) | `dotnet test tests/HaelpMi.Installer.Tests` (verändert das System; nur auf einer Wegwerf-VM mit Adminrechten, siehe README dort) |
| Lint | noch nicht eingerichtet (offen, siehe `docs/STATUS.md`) |
| Format | noch nicht eingerichtet (offen, siehe `docs/STATUS.md`) |
| Build | `dotnet build HaelpMi.sln` (unter Linux zusätzlich `-p:EnableWindowsTargeting=true`; die Tests laufen nur unter Windows) |
| Start | Install-Creator: `tools/InstallCreator/Start.cmd`; Agent und Config über den installierten Admin-Installer |
| Abhängigkeiten prüfen | `dotnet list package --vulnerable --include-transitive` (Skill `dependency-check`); Lizenzen: `python3 -I ci/drittsoftware-lizenzen-pruefen.py` (nach `dotnet restore`) |
| Ticket-Status | `scripts/claim-issue.sh <nr>`, `scripts/finish-issue.sh <nr> ["text"]`, `scripts/release-issue.sh <nr> ["grund"]` |

## Architektur
- Überblick: `docs/architektur.md`
- Module und ihre Grenzen:
  - `HaelpMi.Core`: Logik, Netzwerk, Storage, Interop; keine UI.
  - `HaelpMi.UI`: Fenster und ViewModels; spricht nie selbst ins Netz, bekommt Dienste per Context-Objekt.
  - `HaelpMi.Agent`: einziger Prozess mit Sockets; läuft rechtelos im User-Kontext.
  - `HaelpMi.Config`: spricht nie ins Netz, nur per Named Pipe mit dem Agent.
  - `HaelpMi.InstallCreator`: Entwickler-Tool, bewusst ohne ProjectReference auf Core/UI; benötigte Kleinteile werden dort bewusst dupliziert.
  - `HaelpMi.UpdateService` (Windows-Dienst): ausschließlich Prüfung (einschließlich Übernahme der Vertrauensliste), Installation, Selbsttest und Rückweg bei Auto-Updates, Kommunikation nur per Named Pipe (localhost), nie TCP übers Netz. Mit `HaelpMi.UpdateSigner` derzeit inaktiv.

### Architekturprinzipien – nicht verhandelbar
- Kein zentraler Server-Prozess oder Broker. Netzwerkkommunikation ist P2P zwischen Geräten.
- Geräte-Abgleich über die persistente Geräte-GUID, nie über die IP-Adresse.
- Kein Heartbeat, kein Polling im Leerlauf. Netzwerkverkehr nur bei: eigenem Boot-Call, Alarmauslösung/-antwort, Config-Änderung, Update-Verteilung.
- Kunden-/Gruppen-ID: Jedes Admin+User-Installer-Paar trägt eine feste, im Install-Creator erzeugte ID. Alle Netzwerkpakete werden danach gefiltert; zwei Installationsgruppen im selben Netz beeinflussen sich nie.
- Die Rollen Admin und User sind App-intern und unabhängig von Windows-Rechten. Maßgeblich ist der Geräteausweis (für Admin-Rechte der Admin-Ausweis): Die Rolle ergibt sich aus dem Beitrittsschlüssel, der ihn ausgestellt hat, nie aus einer Angabe des Geräts. Der Admin-Schlüssel ist an das bei der Installation bestätigte Windows-Konto (SID) gebunden. Umsetzungsstand: `docs/STATUS.md`; Hintergrund: `docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`.
- „Kreis“ ist ausschließlich die ID-basierte Netz-Isolation, nie ein Dashboard-Objekt. „Gruppe“ ist die einzige organisatorische Einheit im Admin-Dashboard (Zusammenschluss von Geräten/Räumen).
- Exklusiv-Edit-Lock statt Datei-Lock: Beim Auswählen einer Gruppe oder eines Alarm-Profils geht ein TCP-Call „will editieren“ an alle erreichbaren Admin-Geräte derselben Kunden-Gruppe, Antwort ja/nein. Granularität pro Datensatz. Bei Gleichstand lehnen beide ab, geben frei und versuchen es nach zufälligem Backoff (200–800 ms) erneut. Auto-Freigabe nach 10 Minuten ohne Edit-Aktivität.
- Config-Sync ist Hot-Reload: Speichern und Broadcast (mit neuer Config-Versionsnummer) bei Blur eines gültig ausgefüllten Pflichtfelds, kein Save-Button. Empfänger laden im laufenden Prozess neu, kein Swap. Jede Änderung landet in einer Änderungshistorie pro Gruppe/Alarm-Profil (letzte n Einträge, mit Undo).
- Automatische Programm-Updates laufen ausschließlich über den stillen Update-Installer, gestartet vom Update-Dienst: Installation nur mit gültiger Anbieter-Signatur und signierter Admin-Freigabe, danach Selbsttest und bei Fehlschlag automatischer Rückweg auf die gesicherte Altversion. Die erste Welle ist genau ein Gerät; weitere folgen erst nach dessen Erfolgsmeldung. Hintergrund: `docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`.
- Rollout (bei aktiver Update-Pipeline): Der Admin gibt jede Version zuerst nur für den eigenen PC frei und nach dessen erfolgreichem Selbsttest einmal für alle Geräte; keine weiteren manuellen Stufen. Nach einer Sperre (neue Epoche der Vertrauensliste) signiert er die laufende Freigabe neu. Nach der Freigabe für alle holen sich die Geräte das Update automatisch von einem Admin-Gerät; User-Geräte geben in 1.0 keine Pakete weiter. Die Wellenbreite ergibt sich aus der Zahl bereits aktualisierter Peers (`UpdateOrchestrator.IsMyTurn`). Jitter vor dem Pull, Retry-Obergrenze pro Gerät, Fehlermeldung an den Admin, Not-Aus pro Kreis bei mehreren Fehlschlägen. Hintergrund: `docs/entscheidungen/0003-update-rollout.md`.
- Ladevorgänge: Fenster bzw. Prozess zuerst, Daten danach, unabhängige Vorgänge parallel (Teil A „Geschwindigkeit“; Inventar und Zielwerte: `docs/wissen/wartezeit-konzept.md`). Jedes Fenster zeigt sofort sein Gerüst, Daten kommen nach. Das prüft `GeruestSofortTests` in der CI (Muster und Ausnahmeliste: `docs/handbuch/entwickler-seiten-sofort.md`); Prüfpunkt im UI-Review: „Zeigt sich das Fenster, bevor Daten, Agent oder Netz geantwortet haben?“

### Datenschutz
- Nie mehr personenbezogene Daten anzeigen als für die Alarmierung nötig: Raum und Raumnummer prominent, Username klein.
- Die RDP-Kennzeichnung (`SM_REMOTESESSION`) ist eine reine Sitzungs-Eigenschaft und wird nirgends langfristig protokolliert, außer im regulären Alarm-Log.
- Änderungshistorie und Antwort-Log enthalten Klarnamen; vor jeder Erweiterung mit dem Auftraggeber (Personalrat) abstimmen, nie eigenmächtig erweitern.

## Rollen und Zuständigkeiten
| Rolle oder Thema | Person |
|---|---|
| Release-Verantwortliche | Repo-Owner |
| Regel-Verantwortliche | Repo-Owner |
| Lizenz und rechtliche Texte | Repo-Owner (vor einem echten Release rechtskundig prüfen lassen) |

## Design-System
- Verzeichnis: `design/` (Katalog: `design/KATALOG.md`)
- Icon-Bibliothek: Lucide (ISC-Lizenz)
- Stil: hell und schlicht, ein Akzentton; Farben nur als Ressourcen aus `design/xaml/Design.xaml`; Schrift `Segoe UI Variable Text, Segoe UI`; Ecken 8 px (Karten, Buttons); Lucide-Icons im 24-px-Raster mit 2 px Linienstärke und runden Enden.

## Sicherheit und Schlüssel
- Getrennte Schlüssel, nie verwechseln oder zusammenlegen:
  1. Kunden-Lizenzsignatur (Ed25519): Soft-Expiry, kein Hard-Lock.
  2. Update-Signatur (Ed25519, eigener Schlüssel): Nur signierte Programm-Updates werden angenommen und weiterverteilt.
  3. Installer-Passwort pro Kunde (kein Schlüsselpaar): für den Admin-Installer Pflicht.
  4. Admin-Signatur (ECDSA P-256, pro Kunden-Gruppe, nie global): Jeder Admin-PC hat einen eigenen Admin-Schlüssel, nicht exportierbar im Windows-Schlüsselspeicher; er signiert Konfiguration, Gerätestatus und Update-Freigabe. Vertrauensanker ist die Kundenwurzel der Gruppe (ECDSA P-256); sie signiert nur Beitrittsschlüssel und Vertrauensliste, ihr geheimer Teil liegt nur in Vaultwarden.
  5. Reserveschlüssel für Updates (Ed25519): nur für den Notfall, geheimer Teil offline und getrennt von Vaultwarden.
  6. Beitrittsschlüssel User und Admin (pro Kunden-Gruppe, von der Kundenwurzel zertifiziert): stellen bei der Installation die Geräteausweise der jeweiligen Rolle aus. Der geheime Teil liegt im User-Installer bzw. im passwortverschlüsselten Admin-Installer, nie im Repo.
  7. Geräteschlüssel (ECDSA P-256, pro PC): nicht exportierbar im Windows-Schlüsselspeicher; signiert Meldungen des Geräts, nie Konfiguration oder Freigaben.
  - Umsetzungsstand von 4 bis 7 und der Passwortpflicht: `docs/STATUS.md`.
- Nur öffentliche Schlüssel kommen ins Repo bzw. in die Binary. Die geheimen Beitrittsschlüssel (Nr. 6) dürfen in den kundenspezifischen Installern liegen; der bei der Installation entpackte Schlüssel wird danach vom PC entfernt. Sie kommen nie ins Repo und nie in Programmdateien oder Update-Pakete, die alle Kunden bekommen (`docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`).
- Der private Update-Signaturschlüssel liegt verschlüsselt in Vaultwarden. Der Install-Creator holt ihn per Bitwarden-CLI, hält ihn nur im Arbeitsspeicher und schreibt ihn nie auf die Platte. Fallback ohne Vaultwarden: `HaelpMi.UpdateSigner` mit lokaler Schlüsseldatei (Handbuch, Schritt 1b).
- Keine Kunden-IDs mit Klartextbezug im Code oder in Kommentaren.
- Zwischenablage: nie direkt `System.Windows.Clipboard` oder `System.Windows.Forms.Clipboard` aufrufen, immer über eine projekteigene `ClipboardCopier`-Klasse mit Retry und Rücklese-Prüfung (Vorbild `src/HaelpMi.InstallCreator/ClipboardCopier.cs`). Fehlt sie im jeweiligen Projekt, wird sie dort neu angelegt (bewusstes Duplikat, keine neue ProjectReference).
- Neue Abhängigkeit: ein Satz an der Einbindestelle, warum diese Bibliothek statt Eigenbau; CVE-Prüfung wie in Teil A.

## Drittsoftware und -inhalte
- Gilt für alles Fremde, das HälpMi nutzt oder mitliefert: Pakete, Laufzeit, Installer-Werkzeuge, Schriften, Icons, Bilder, Töne, Wortlisten, Vorlagen und Texte; auch Werkzeuge für Bau, CI und Tests.
- Erlaubt sind nur Komponenten, deren Lizenz kommerzielle Nutzung und Weitergabe erlaubt (z. B. MIT, BSD, Apache-2.0, ISC, MS-PL). Copyleft (GPL, LGPL, AGPL, MPL) nur nach Prüfung und Freigabe des Repo-Owners. Nicht-kommerzielle oder unklare Lizenzen sind verboten.
- Vor jeder neuen Abhängigkeit (ohnehin freigabepflichtig) die Lizenz beim Hersteller prüfen und in `docs/wissen/drittsoftware-lizenzen.md` eintragen. NuGet-Pakete zusätzlich in `ci/drittsoftware-erlaubnisliste.txt`; ausgelieferte Teile mit Namen und Lizenztext in `THIRD-PARTY-NOTICES`.
- Fehlt die Lizenzangabe oder ist sie nicht eindeutig, gilt das Teil als unklar: nicht einbauen, sondern dem Auftraggeber melden. Die CI (`ci/drittsoftware-lizenzen-pruefen.py`) prüft NuGet-Pakete; alles andere prüft der Agent von Hand.

## Code
- Kommentare, zusätzlich zu Teil A: nur, wenn der Code ohne sie wirr oder missverständlich wirkt (z. B. nicht offensichtliche Workarounds), oder um Parameter zu erklären, deren Format, Wertebereich oder Einheit sich nicht aus Name und Typ ergibt. Keine „Bugfix vom …“-Blöcke; das gehört in Commit-Message und `git blame`. Bestehende Altlasten räumt #22 auf.
- Kein Over-Engineering: keine Abstraktion, kein Interface, kein Pattern ohne aktuellen Anwendungsfall.

## Install-Creator
- `tools/InstallCreator/HaelpMi.InstallCreator.exe` ist eine gitignorierte, veröffentlichte Kopie von `src/HaelpMi.InstallCreator`. Die Git-Hooks (`pre-commit`, `post-rewrite`, `post-merge`, `post-checkout`, gemeinsame Logik in `.githooks/lib/rebuild-installcreator.sh`) bauen sie zustandsbasiert neu, sobald sich `src/HaelpMi.InstallCreator`, `src/HaelpMi.UpdateSigner`, `design/` oder `Directory.Build.props` geändert haben. Keine Session baut von Hand.
- Menschen starten das Tool über `tools/InstallCreator/Start.cmd` (bzw. `Start.ps1`), das selbst prüft und bei Bedarf neu baut; nie über die rohe `.exe`.
- Details und Vorgeschichte: `docs/wissen/installcreator-rebuild-hook.md`.

## Arbeitsablauf
- Vor dem Coding offene Anforderungsfragen gebündelt stellen; danach alles Eindeutige ohne weitere Rückfrage umsetzen und nur bei wirklich blockierenden Entscheidungen nachfragen.
- Ein Ticket = eine in sich abgeschlossene Einheit: Der Ticket-Branch landet als eigenständiger Commit im Ziel-Branch (Zwischen-Commits vorher zusammenfassen), ohne unabhängige Nebenänderungen, damit sich jeder Ticket-Commit einzeln cherry-picken oder zurücknehmen lässt.
- Branch aus dem Issue erzeugen (`gh issue develop <nr> --checkout` bzw. „Create a branch“ am Issue). Präfix nach Grad: `feature/…` (MINOR), `fix/…` (PATCH-Bugfix), `chore/…` (PATCH ohne Verhaltensänderung).
- Den Branch schon während der Arbeit nach `origin` pushen. Nach dem Merge den Branch lokal und remote löschen.
- Merge nach `develop` ohne zusätzliches OK des Auftraggebers, wenn eine frische Instanz geprüft hat und die CI grün ist (Teil A „Autonomie“). Für Produktcode zusätzlich voller E2E-Lauf (`a,b,c`, ohne Filter) auf genau dem Stand, der gemergt wird (ersetzt für Produktcode die Gate-Stufen Patch und Minor unter „E2E-Tests“; Dauerfreigabe Hannes, Vorgang v-ea34ac0a74c1, siehe „Ausnahmen von Teil A“); reine Doku und Skripte brauchen keinen E2E. Release und Tags nach `main`, Ausrollen bei Kunden und alles unter „Freigabe bleibt Pflicht“ weiter nur mit Freigabe von Hannes.
- Ticket-Status: `status:in-progress` beim Start, `status:review` bei Fertigstellung. Eine Session schließt ein Issue nie auf eigene Initiative; das tut der Merge bzw. die Session auf ausdrückliche Anweisung des Auftraggebers.
- Issues mit `status:in-progress` oder `status:review` nicht anfassen. Ausnahme: Der Auftraggeber verweist ausdrücklich auf ein Issue in `status:review` und fordert Nacharbeit; dann normal übernehmen (`scripts/claim-issue.sh` entfernt `status:review`).
- Bei aktiver Branch- oder Versionsarbeit den Stand im Chat als Tabelle zusammenfassen (Bereich, Branch, Version Ziel-Branch, Version dieser Änderung, Status), ohne Fettdruck. Vorlage: `docs/wissen/git-workflow.md`.

## Test-Stufen
- Grundregel für alle Testarten (Unit, Installer, E2E, Negativtests, Messläufe, CI): Grün heißt, das Ergebnis ist gewollt; rot heißt, es ist ungewollt. Rot nur bei Produktfehler, unerwartetem Fehlschlag, Infrastrukturfehler oder einem Negativtest, der den Fehler nicht erkennt. Keine Läufe „rot, aber eigentlich okay“ und keine Tests, die unter bestimmten Parametern nur messen.
- Negativtest: absichtlicher Lauf, der einen bekannten Fehler nachweisen soll (z. B. Gegenprobe auf dem Stand vor dem Fix). Er ist grün genau dann, wenn genau die erwarteten Tests fehlschlagen und alle anderen bestehen. Er wird gekennzeichnet (E2E: `erwartung=negativ`, Run-Name und Summary „Negativtest (erwartet: Fehler) – PRODUKT_REF=…“) und zählt nie als Gate.
- Patch: Smoke-Set (die mit 🔹 markierten Tests in `docs/wissen/test-strategie.md`).
- Minor: volle coded Suite (Core, InstallCreator, Installer).
- Major/1.0+: zusätzlich FlaUI-UI-Suite und Audio-Loopback-Suite, sobald gebaut.
- Vor jedem Release zusätzlich `docs/handbuch/entwickler-alpha-testplan.md` von Hand durchgehen.
- E2E (FlaUI auf PVE-VMs): auslösen mit `gh pr edit <nr> --add-label e2e` (nur PRs aus diesem Repo; für einen weiteren Lauf das Label vorher entfernen) oder `gh workflow run e2e.yml --ref <branch> -f vms=a,b,c` (erst, wenn `e2e.yml` im Default-Branch liegt). Ergebnis mit `gh run list --workflow e2e.yml` und `gh run view <id> --log-failed`, Artefakte `e2e-<gerät>` (z. B. `e2e-a`) mit `gh run download <id>`. Ein Lauf zur Zeit. Umfang und Gate: `docs/wissen/test-strategie.md` Abschnitt H; Betrieb: `docs/betrieb.md`.
- Fehlschlag: bis zu 3 Korrekturversuche mit jeweils neuer, begründeter Vermutung, danach stoppen und berichten.
- Durch Anforderungsänderungen hinfällige Tests vor dem Entfernen mit `[Fact(Skip = "…")]` und Begründung markieren und im PR nennen.

## E2E-Tests
Suite `tests/HaelpMi.E2E.Tests` (FlaUI auf PVE-VMs, Testfälle T1 ff. mit Trait `Bereich`); Umfang, Auslösung und Laufparameter in `docs/wissen/test-strategie.md`. Unit-Tests bleiben zusätzlich Pflicht, ersetzen E2E in den folgenden Fällen aber nicht.
- Pflicht:
  - Neues nutzer- oder netzwerkrelevantes Feature (UI, Alarmweg, Config-Sync, Lizenz, Installer, Geräteverwaltung): mindestens ein neuer T-Fall oder die Erweiterung eines bestehenden, mit Trait `Bereich`.
  - Neue oder geänderte Kundenaktion (alles, was Admin oder User selbst tun: Installer per Doppelklick, Assistent, Startmenü, Tray, Fenster, Dashboard): ein T-Fall, der sie über den Kundenweg ausführt (Doppelklick, Assistent, Klick per FlaUI). Abkürzungen wie stille Installation mit vorab geschriebener `settings.json` oder direktes Schreiben von Dateien zählen nicht. Ist der Kundenweg nicht automatisierbar, steht die Ausnahme mit Grund in `docs/wissen/kundenaktionen-e2e.md`; das Inventar dort wird im selben PR gepflegt.
  - Bugfix eines im E2E beobachtbaren Fehlers: zuerst ein Regressionstest, der den Fehler reproduziert. Nachweis (Muster T10): Negativtest auf dem Stand vor dem Fix (`produkt_ref`, `erwartung=negativ`, `erwartet_rot` mit den T-Kürzeln, z. B. `T22` oder `T10W`) ist grün, positiver Lauf auf dem Ticket-Branch ist grün. Parameter und Fehlerbild-Marken: `docs/wissen/test-strategie.md`.
  - Größere Änderung (Umbau oder Refactoring in Agent, Core-Netzwerk, Lizenzierung, Installer oder einem UI-Fenster): Lauf der betroffenen Bereiche (Filter) vor `status:review`, auch ohne neuen Test.
  - Keine Pflicht: reine Doku, Kosmetik ohne Verhaltensänderung, Änderungen nur an Tests oder Entwickler-Werkzeugen. Im Zweifel gilt die Pflicht.
- Ticket: Jedes Feature- und Bug-Issue hat den Abschnitt „Testfälle (E2E)“ mit den neuen oder angepassten T-Fällen (Nummer, Bereich, erwartetes Ergebnis) oder „nicht E2E-relevant“ mit Begründung (Vorlagen in `.github/ISSUE_TEMPLATE/`).
- PR: Abschnitt „E2E“ der PR-Vorlage vollständig: Tests ergänzt oder angepasst, Lauf-URL, Ergebnis, Produktbefunde.
- Session:
  - Schreibt bzw. passt die Tests im selben Ticket-Branch an wie die Änderung.
  - Startet den Lauf selbst (Label `e2e` am PR), wertet Log und Artefakte aus und trägt die Lauf-URL in den PR ein.
  - Fehler im Test selbst (Selektor, Timing, Vorbereitung): bis zu 3 Korrekturrunden wie unter „Test-Stufen“, danach stoppen und berichten.
  - Fehler im Produkt: Test nicht abschwächen oder überspringen. Gehört der Fehler zum Ticket, dort beheben; sonst als Issue-Vorschlag melden (Teil A „Tickets“) und im PR unter „Produktbefunde“ nennen.
  - Bricht ein bestehender Test durch eine gewollte Verhaltensänderung, wird er im selben Ticket angepasst und die Änderung im PR begründet.
- Release (`develop` bzw. `release-X.Y` → `main`) und Hotfix nur mit einem grünen E2E-Lauf (volle Suite `a,b,c`, ohne Filter) auf genau dem Stand, der nach `main` geht; die Lauf-URL steht im Release- bzw. Hotfix-PR. Ein Verzicht ist hier nicht möglich.
- Gate, zusätzlich zu „Test-Stufen“: Patch – Lauf der betroffenen Bereiche, sofern E2E-relevant; Minor – volle Suite (`a,b,c`, ohne Filter); Major/1.0+ – volle Suite einschließlich aller Regressionsfälle wie T10 (`Bereich=R136`) mindestens mit Standard-Zyklenzahl.
- Voraussetzung: pve-nzxt und die Test-VMs laufen. Kommt kein Lauf zustande (pve-nzxt aus, Wecken nicht automatisiert, Suite noch nicht im Ziel-Branch), steht im PR „E2E: ausstehend“ mit Grund und die Session meldet das dem Auftraggeber, statt grün zu behaupten. Gemergt wird erst nach grünem Lauf oder ausdrücklichem Verzicht des Auftraggebers (nur bei Produktcode; reine Doku und Skripte brauchen keinen E2E).

## Logging
- Audit-Ereignisse: Alarm ausgelöst, empfangen, beantwortet (Geräte-IDs, Zeitpunkte, nie Alarmtext); Autostart-Einrichtung inkl. Fehler; Rollen- und Lizenzänderungen; Updates und Signaturen: Freigabe, Stopp, Installation, Rückweg, Sperre, abgelehnte Signatur. Klarnamen nur im Alarm-Log (siehe Datenschutz).
- Aufbewahrung Audit-Log: 1 Jahr (im aktuellen Stand nicht umgesetzt, siehe `docs/STATUS.md`)
- Ablageort Betriebs-Log: `docs/betrieb.md`, Abschnitt „Logs“
- Abweichende Grenzen: Das Programm läuft auf fremden PCs; 20 MB / 200 MB (Repo-Owner, 2026-11-18)

## Ausnahmen von Teil A
Format: Regel – Grund – Datum – Freigabe. „Offen“ heißt: Die bisherige HälpMi-Regel gilt weiter, bis die Regel-Verantwortlichen entschieden haben (Teil A: „Bis zur Entscheidung gilt die bestehende Regel“).

- Guard und Freigabe-Stufen (`.claude/hooks/guard.sh`, `.claude/stufen/*`, Sperren in `.claude/settings.json`) werden nicht aus der Vorlage übernommen – die Befehlsgrenzen regelt die Umgebung des Repo-Owners – 2026-11-17 – Repo-Owner (Auftrag zu #151).
- `PERSOENLICH.md` wird nicht ins Projekt gelegt – persönliche Datei, gehört nach `~/.claude/CLAUDE.md` – 2026-11-18 – Repo-Owner (2026-11-18).
- Release-Stabilisierung über `release-X.Y`: Ist der Umfang eines Release-Milestones in `develop` erledigt, wird `develop` per Fast-Forward nach `release-X.Y` (aktuell `release-2.0`) übernommen. Ab da nimmt `release-X.Y` nur noch Fehlerbehebungen per PR an (Ticket-Branch von `release-X.Y`), während `develop` weiterläuft. Das Release geht `release-X.Y` → `main` statt direkt `develop` → `main`, danach `release-X.Y` in `develop` mergen. Bis zur Übernahme ruht `release-X.Y`, niemand committet darauf – der Repo-Owner testet vor dem Release einen eingefrorenen Stand – 2026-11-19 – Repo-Owner (2026-11-19, #194). Vorgeschichte: `docs/entscheidungen/0004-branch-modell-release-zyklen.md`, Umstellung: `docs/entscheidungen/0010-vorschlag-branch-modell-develop-main.md`.
- Version und Tag pro Merge nach `develop`: Jeder Squash-Merge nach `develop` erhöht die PATCH-Version und bekommt den Tag `vX.Y.Z` auf dem Merge-Commit; PR- und Commit-Titel `vX.Y.Z: Beschreibung (#N)`. Parallele PRs nehmen beim Merge die nächste freie Nummer. Den Typ für die Release-Ableitung (`fix`, `feat`, `chore` …) liefert das Branch-Präfix bzw. die Commits des Ticket-Branches (dort weiter Conventional Commits). Den Release-Tag setzt der Repo-Owner – statt Conventional Commits auf `develop` und „Keine Versionsnummer im Commit; Feature-PRs ändern die Version nicht“ – 2026-11-24 – Repo-Owner (#204, Punkt 12).
- Versionsnummer an zwei Stellen (`Directory.Build.props` und `installer/HaelpMiCommon.iss.inc`, von Hand synchron) – Inno Setup liest die MSBuild-Version nicht automatisch – 2026-08-06 – Repo-Owner (2026-11-18): bis #168 umgesetzt ist (ISPP liest die Version aus `Directory.Build.props`).
- Merge nach `develop` ohne Freigabe des Auftraggebers, bei Produktcode nur mit vollem E2E-Lauf auf dem Merge-Stand (Teil A „Autonomie“, Teil B „Arbeitsablauf“) – Projektregel für Produktcode – 2026-12-15 – Hannes (Dauerfreigabe, Vorgang v-ea34ac0a74c1).
- Fest eingebaute Ports und Pipe-Namen (`AppConstants.cs`) – eine Änderung erfordert ein Lockstep-Update aller Geräte, Konfigurierbarkeit wäre fehleranfälliger – Repo-Owner (2026-11-18), dauerhaft.
- Secrets: kein `.env`; die App selbst braucht keine Secrets in Dateien (Geräte- und Admin-Schlüssel liegen im Windows-Schlüsselspeicher), der private Update-Schlüssel liegt in Vaultwarden und wird nie auf die Platte geschrieben – Repo-Owner (2026-11-18), dauerhaft. Ergänzung: Beitrittsschlüssel liegen in Vaultwarden und in den kundenspezifischen Installern; beim Bauen stehen sie und das Installer-Passwort nur für die Dauer des Kompilierens in einer kurzlebigen Datei (`docs/entscheidungen/0012-auto-update-und-vertrauensmodell.md`) – 2026-12-07 – Folge der Entscheidung des Repo-Owners (Vorgang v-bf37c0348d0f, Wahl A), festgelegt durch die Projektleitung; Umsetzungsstand: `docs/STATUS.md`.

## Abweichungen von der Vorgabe
- Gelesener Stand von `docs/standards/anforderungen-programme.md` (MasterAgents, Branch `develop`): Commit `dfff54d`. Teil A entspricht `vorlage/AGENTS.md` dieses Stands.
- Grundlage der Liste: `docs/wissen/abgleich-anforderungen-1-0.md` (Stand 2026-12-15, Ticket #406). „Freigegeben“ nennt die vorhandene Freigabe (siehe „Ausnahmen von Teil A“); bei den übrigen steht die Entscheidung der Projektleitung bzw. von Hannes noch aus.
- Repo öffentlich statt privat (8.1, 8.2): bewusst, source-available mit Lizenz im Repo; freigegeben (Repo-Owner).
- Fest eingebaute Ports und Pipe-Namen (2.4): freigegeben (Repo-Owner, dauerhaft).
- Version an zwei Stellen (2.7): freigegeben bis #168.
- PATCH-Version und Tag pro Merge nach `develop` (8.5, 8.7): freigegeben (Repo-Owner, #204).
- Kein `.env` für Secrets (6.8): freigegeben (Repo-Owner, dauerhaft).
- Ereignis-Log ans Calypso-Register nicht im Produkt (10.1, 10.2): Das Programm läuft auf Kunden-PCs ohne Zugang zum Homelab und hat keinen zentralen Server; für die Entwicklungs-Sessions gilt die Vorgabe. Freigabe offen.
- Akzentfarbe `#0071E3` statt IT-Scholle-Blau (1.29): bewusst Apple-nah, Statusfarben noch nicht festgelegt (L24). Freigabe offen.
- Desktop und Mobil zusammen, Handy-Breite, Web-Regeln (1.1, 1.19 bis 1.25): nicht zutreffend, WPF-Desktop-App ohne Web- und Mobil-Oberfläche. Freigabe offen.
- Code, Kommentare und Oberfläche deutsch, nur Deutsch (3.1, 3.2, 1.26): HälpMi bleibt deutsch, keine Mehrsprachigkeit. Freigabe offen.
- Mockups als Markdown statt Webseite (1.16, 1.17): Freigabe offen.
- Bekannte Lücken, die vor dem Release geschlossen werden und keine gewollte Abweichung sind: Linter und Formatierer (2.5, 5.3, #162), Audit-Log ohne Hash-Kette und Aufbewahrung (10.5), Farbe und Kontrast (1.5, 1.6), Fehlermeldungen mit Lösungsweg (1.7). Stand: `docs/STATUS.md`.
