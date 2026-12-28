# Drittsoftware und -inhalte: Lizenzübersicht

Stand: 2026-12-14, Version 0.48.54. Regel: `AGENTS.md`, Teil B, „Drittsoftware und -inhalte“.

**Zweck:** Alles Fremde, das HälpMi nutzt oder mitliefert, muss für die kommerzielle Nutzung geeignet sein (Auslieferung an
Kunden gegen Entgelt). Dieses Dokument zeigt für jede Komponente, ob das gilt und welche Pflichten daraus folgen.

**Wichtig:** Das ist eine technische Vorprüfung, keine Rechtsberatung. Sie liest die Lizenzangaben der Pakete und der Hersteller.
Alles unter „Auffälliges“ soll der Repo-Owner bzw. eine juristisch kundige Person prüfen, bevor ein Release an Kunden geht.

**Für wen:** Entscheider lesen nur „Entscheidung in Kürze“ und „Auffälliges“. Entwickler lesen „Neue Abhängigkeit aufnehmen“ (weiter unten) und die Tabellen.
Das Dokument pflegt, wer eine Abhängigkeit hinzufügt, ändert oder entfernt; der Stand oben wird dabei mit angepasst.

## Entscheidung in Kürze

**Darf HälpMi gegen Entgelt an Kunden ausgeliefert werden?** Aus technischer Sicht ja: Kein ausgeliefertes Teil ist auf private oder
nicht-kommerzielle Nutzung beschränkt. Vor dem ersten Verkauf sollten aber die Punkte Rot und Gelb unten erledigt oder bewusst
akzeptiert sein. Eine juristische Prüfung (Fachanwalt für IT-Recht) ersetzt das hier nicht; sie sollte die Punkte 1 bis 3 und die
eigene HälpMi-Lizenz (`LICENSE`, noch ungeprüft) umfassen.

| Ampel | Nr. | Was ist zu tun | Wer |
|---|---|---|---|
| Rot (vor dem ersten Verkauf) | 1 | Die Lizenztexte der Fremdsoftware liegen den Installern nicht bei, obwohl die Lizenzen das verlangen. Teil 1 ist erledigt (#396, ab 0.48.57): Die Texte liegen in `{app}\Lizenzen`. Offen: Link „Lizenzen“ im Info-Fenster (neuer Bildschirmtext, vorher Mockup an den Auftraggeber). | Entwicklung nach Auftrag |
| Gelb | 2 | Der Installer-Baukasten (Inno Setup) ist für kommerzielle Nutzung erlaubt; der Hersteller bittet kommerzielle Nutzer aber, eine Lizenz zu kaufen (Pflicht ist es laut Lizenztext nicht). Entscheidung: kaufen oder bewusst darauf verzichten. Der Preis steht auf der Bestellseite des Herstellers (`https://jrsoftware.org/isorder.php`). | Repo-Owner |
| Gelb | 3 | Die 2048 Prüfwörter haben keine dokumentierte Herkunft. Sie sind vermutlich selbst (mit KI-Hilfe) zusammengestellt; ob fremde Listen Vorlage waren, ist unbekannt. Lösung: Herkunft schriftlich festhalten oder Liste ersetzen. | Repo-Owner, Entwicklung |
| Grün | 4 bis 5 | Kleinigkeiten ohne Folgen für den Verkauf (Einzel-Lizenzen im Inno-Paket, eine Testbibliothek mit nur einer Lizenz-Webadresse). | Bei Gelegenheit |

Was bei Nichtstun passieren kann: Rechteinhaber könnten bei fehlenden Lizenztexten abmahnen oder Unterlassung verlangen; ein Preis
dafür lässt sich hier nicht beziffern (juristische Frage). Alles andere bleibt ohne Folgen.

Software mit „Copyleft“-Lizenz (GPL, AGPL) verlangt, selbst Quelltext herauszugeben, wenn man sie mitliefert. Sie wird hier **nur als
Werkzeug neben dem Programm** benutzt (Passwort-Tresor des Entwicklers, Testumgebung) und nie mitgeliefert. Das soll so bleiben.

**Begriffe:** *MIT, BSD, Apache-2.0, ISC, zlib* sind freizügige Lizenzen: Nutzung und Weitergabe, auch gegen Geld, sind erlaubt;
verlangt wird meist nur, den Lizenztext mitzuliefern. *NuGet-Paket* ist eine fertige Programmbibliothek. *Transitiv* heißt: ein Paket
bringt ein anderes mit. *Self-contained* heißt: die .NET-Laufzeit liegt dem Programm bei. *Installer-Rumpf* ist der Programmteil
der Setup-Datei, der von Inno Setup stammt. *SPDX* ist eine Kurzschreibweise für Lizenznamen. *CI* ist die automatische Prüfung bei
jeder Änderung. *Repo-Owner* ist der Inhaber des Projekts (entscheidet über Lizenzen und Release).

## Auffälliges (Details)

Nichts davon ist entschieden; es sind Vorschläge. „Unklar (gering)“ heißt: Die Lizenzangabe fehlt oder ist nicht eindeutig, das Risiko ist aber
klein, weil das Teil nicht ausgeliefert wird oder die Lizenz des Projekts bekannt ist.

| Nr. | Problem | Betroffenes Teil | Vorschlag |
|---|---|---|---|
| 1 | Hinweispflicht: MIT, BSD und ähnliche Lizenzen verlangen den Lizenztext „in allen Kopien“. `THIRD-PARTY-NOTICES` lag nur im Repo (seit 0.48.57 liegt sie im Installer), im Programm gibt es noch kein „Lizenzen“-Fenster; die BSD-Hinweise der .NET-Laufzeit werden nur per Link genannt. | Installer, Info-Fenster (`AboutWindow`), Self-contained-Auslieferung | `THIRD-PARTY-NOTICES` und die Hinweisdatei der Laufzeit (`THIRD-PARTY-NOTICES.TXT` aus dem Laufzeit-Paket) nach `{app}\Lizenzen\` installieren und im Info-Fenster verlinken. Aufwand klein bis mittel (Inno-Skript, ein Link, ein E2E-Testfall). Dateien installieren: gebaut (#396); die Laufzeit-Hinweisdatei liegt als Kopie in `installer/lizenzen/`, die CI vergleicht sie mit der Datei des Laufzeitpakets der Nutzlast. Link im Info-Fenster: nicht gebaut. |
| 2 | Inno Setup: kommerziell erlaubt, Kauf einer Lizenz vom Hersteller erbeten (laut Lizenztext Pflicht nur: Copyright und Web-Adressen in den Setup-Dateien nicht entfernen; die Bitte steht auf der Bestellseite, Abruf 2026-12-14). Kauf fehlt: kein Lizenzbruch, aber Risiko für den Ruf und falls der Hersteller die Bedingungen ändert. | Alle Installer | Lizenz kaufen oder bewusst verzichten und hier festhalten. |
| 3 | Herkunft der Wortliste (2048 Prüfwörter) nicht dokumentiert; Erstellungsskript nicht im Repo. Einzelne Wörter sind nicht schützbar, eine übernommene fremde Liste könnte es sein; zudem ist offen, wie mit KI-Hilfe erstellte Listen rechtlich einzuordnen sind (juristisch klären lassen). | `src/HaelpMi.Core/Vertrauen/Pruefwoerter.v1.txt` | Herkunft festhalten (wer, womit, wann) in `docs/wissen/pruefwoerter-liste.md`; bei fremder Vorlage Quelle und Lizenz nachtragen oder ersetzen. Die Liste ist ohnehin ein nicht freigegebener Entwurf. |
| 4 | Die Installer enthalten außer Inno Setup selbst weitere Teile des Inno-Pakets (u. a. Pascal Script, Sprachdatei `German.isl`); deren Einzel-Lizenzen sind hier nicht geprüft. | Installer | Mit der Prüfung nach Nr. 2 klären (prüfen lassen). Unklar (gering). |
| 5 | `xunit.abstractions` 2.0.3 nennt nur eine Lizenz-Webadresse, keine Lizenz; das Projekt xunit steht unter Apache-2.0. | Tests (nicht ausgeliefert) | Kein Handlungsbedarf für Kunden. Unklar (gering). |

## Ausgeliefert an Kunden

Pflicht „Text mitliefern“ heißt: Lizenztext und Copyright stehen in `THIRD-PARTY-NOTICES` (im Repo; seit 0.48.57 auch im Installationspaket unter `{app}\Lizenzen`, siehe Nr. 1). „Weitergabe binär“ ist in allen Fällen erlaubt.

| Komponente | Version | Lizenz (SPDX) | Quelle der Angabe | Kommerziell | Pflichten | Ausgeliefert |
|---|---|---|---|---|---|---|
| BouncyCastle.Cryptography (Ed25519, ECDSA) | 2.4.0 | MIT | NuGet-Paketdaten | ja | Name und Text | ja (Agent, Config, UI, Update-Dienst) |
| NAudio, NAudio.Core, .Asio, .Midi, .Wasapi, .WinForms, .WinMM (Audio) | 2.2.1 | MIT | NuGet-Paketdaten; bei `NAudio` Lizenzdatei im Paket mit MIT-Text | ja | Name und Text | ja |
| System.ServiceProcess.ServiceController | 10.0.15 | MIT | NuGet-Paketdaten | ja | Name und Text | ja (Update-Dienst) |
| System.Diagnostics.EventLog (transitiv über ServiceController) | 10.0.15 | MIT | NuGet-Paketdaten | ja | Name und Text | ja (Update-Dienst) |
| .NET-Laufzeit (Microsoft.NETCore.App.Runtime.win-x64) und Windows Desktop (WPF, Windows Forms) | 10.0.15 oder 10.0.16 (Hinweisdatei Stand 10.0.16, siehe `installer/lizenzen/THIRD-PARTY-NOTICES-dotnet.version`) | MIT; enthält Teile Dritter (MIT, BSD, zlib, Apache-2.0 u. a., alle freizügig; Liste in deren `THIRD-PARTY-NOTICES.TXT`) | NuGet-Paketdaten und `LICENSE` der Pakete; Hinweisdatei im Paket gelesen | ja | Name und Text; Hinweisdatei der Laufzeit mitliefern (Auffälliges Nr. 1) | ja (self-contained) |
| Inno Setup (Installer-Rumpf in den Setup-Dateien) | 7.x (je nach Bauzeitpunkt, siehe CI-Stand unten) | Inno-Setup-Lizenz (SPDX `InnoSetup`, zlib-ähnlich) | <https://jrsoftware.org/files/is/license.txt> | ja (Kauf erbeten, Auffälliges Nr. 2) | Copyright und Web-Adressen in Binärdateien erhalten (nicht entfernen, auch nicht im Info-Dialog); Hinweis im Produkt erwünscht | ja |
| Inno-Sprachdatei `German.isl` | gehört zum Inno-Paket | Teil des Inno-Pakets, keine eigene Angabe geprüft | Inno-Paket | unklar (gering) | siehe Auffälliges Nr. 4 | ja (Text im Setup) |
| Lucide-Icons (lucide-static) | 0.460.0 | ISC | `design/icons/lucide/LICENSE`, `design/KATALOG.md` | ja | Copyright und Text | ja (als Pfade im Programm) |
| HälpMi-Logo (`design/icons/haelpmi_icon.*`) | – | eigenes Design, HälpMi-Lizenz | `design/KATALOG.md` | ja (eigenes) | keine | ja |
| Alarmtöne | – | eigener Code, Sinustöne zur Laufzeit erzeugt (`AlarmToneGenerator`), keine Audiodateien | Quelltext | ja (eigenes) | keine | ja |
| Prüf-Emojis (64 Unicode-Zeichen) | Tabelle v1 | Unicode-Zeichen als Text, keine Bilddateien; Darstellung durch die Systemschrift „Segoe UI Emoji“ des Kunden-Windows | `Pruefdarstellung.cs` | ja | keine; Schrift wird nicht mitgeliefert | Zeichen ja, Schrift nein |
| Prüfwörter (2048 Wörter) | v1 (Entwurf) | eigene Zusammenstellung, Herkunft nicht dokumentiert | `docs/wissen/pruefwoerter-liste.md` | unklar | siehe Auffälliges Nr. 3 | ja |
| Schrift „Segoe UI Variable Text“ und „Segoe UI“ | – | Windows-Systemschriften des Kunden-PCs, nicht mitgeliefert | `design/xaml/Design.xaml` | ja (nur Verweis) | keine | nein |
| Texte, Handbuch, Vorlagen | – | eigene Texte (`LICENSE`) | – | ja (eigene) | keine | Texte im Programm ja |

Windows-eigene Programme, die der Installer aufruft (z. B. `netsh`), liegen auf dem Kunden-PC und werden nicht mitgeliefert.

## Nur Entwicklung, Build und Tests (nicht ausgeliefert)

Diese Teile gehen nicht an Kunden. Der **Install-Creator** ist ein Entwickler-Werkzeug; die von ihm gebauten Installer enthalten nur die
Teile aus der ersten Tabelle.

| Komponente | Version | Lizenz (SPDX) | Quelle der Angabe | Kommerziell | Pflichten | Rolle |
|---|---|---|---|---|---|---|
| xunit, xunit.assert, .core, .extensibility.core, .extensibility.execution, .analyzers | 2.9.2 / analyzers 1.16.0 | Apache-2.0 | NuGet-Paketdaten | ja | keine (nicht weitergegeben) | Testframework |
| xunit.runner.visualstudio | 2.8.2 | Apache-2.0 | NuGet-Paketdaten | ja | keine | Testlauf |
| xunit.abstractions | 2.0.3 | unklar (gering): nur Lizenz-Webadresse; xunit-Projekt steht unter Apache-2.0 | NuGet-Paketdaten | wahrscheinlich ja | keine | Testframework |
| Microsoft.NET.Test.Sdk, Microsoft.CodeCoverage, Microsoft.TestPlatform.* | 17.11.1 | MIT | NuGet-Paketdaten | ja | keine | Testlauf |
| Newtonsoft.Json (transitiv der Testplattform) | 13.0.1 | MIT | NuGet-Paketdaten | ja | keine | Testlauf |
| FlaUI.Core, FlaUI.UIA3 | 5.0.0 | MIT | Lizenzdatei im Paket | ja | keine | E2E-Tests |
| Interop.UIAutomationClient | 10.19041.0 | MIT | Lizenzdatei im Paket | ja | keine | E2E-Tests |
| System.Drawing.Common, System.Management, System.CodeDom, System.Configuration.ConfigurationManager, System.Diagnostics.PerformanceCounter, System.Security.*, System.Windows.Extensions, Microsoft.Win32.SystemEvents (transitiv von FlaUI) | 8.0.x | MIT | NuGet-Paketdaten | ja | keine | E2E-Tests |
| Bitwarden-CLI (`bw`) | 2026.11.1 in der CI | GPL-3.0 | Hersteller (<https://github.com/bitwarden/server/blob/main/LICENSE_FAQ.md>) | ja für den eigenen Gebrauch | Nur ein **externer Prozess**: wird vom Install-Creator aufgerufen, nicht mitgeliefert, nicht eingebunden (Entwickler installiert sie per `winget`). Würde man sie mitliefern, gälte GPL-3.0 (Quellcode-Angebot). | Entwickler-Werkzeug |
| Vaultwarden (Server) | 1.37.5 (Test-Container) | AGPL-3.0 | Hersteller-Repository | ja für den eigenen Gebrauch | Läuft nur als **eigener Dienst** (Tresor des Repo-Owners, Wegwerf-Container im Test). Im Repo nur der Verweis auf das Docker-Image; kein Code von Vaultwarden. Würde man es mitliefern oder ändern und anderen als Dienst anbieten, gälte AGPL-3.0. | Tresor, Testgegenstelle |
| MariaDB | 11.8 (Test-Container) | GPL-2.0 | Docker-Image | ja für den eigenen Gebrauch | Wie Vaultwarden: nur Wegwerf-Container im Test, nichts davon im Repo oder Programm | Test |
| Inno Setup (Compiler) in CI und Entwickler-PC | 7.0.2 / 7.1.1 (Stand `e2e.yml`/`ci.yml`; ausgeliefert wird, was zum Bauzeitpunkt der Installer galt) | Inno-Setup-Lizenz | siehe oben | ja (Kauf erbeten, Nr. 2) | siehe oben | Installer bauen |
| gitleaks | 8.30.1 | MIT | Hersteller-Repository | ja | keine | Secret-Prüfung in CI |
| GitHub Actions: `actions/checkout`, `setup-dotnet`, `upload-artifact`, `download-artifact` | v4 | MIT | Hersteller-Repositories | ja | keine | CI |
| GitHub Actions als Dienst und gehostete Runner | – | GitHub-Nutzungsbedingungen | <https://docs.github.com/de/site-policy> | ja (Nutzung von Actions im Produktivbetrieb eines Unternehmens ist erlaubt; Kontingent und Preise nach Tarif) | Konto-Bedingungen einhalten | CI |
| Python 3 (Selbsttest und Lizenzprüfung in CI) | Runner-Stand | PSF-Lizenz | Runner-Image | ja | keine | Skripte |
| E2E-Infrastruktur (Proxmox VE, Windows-Test-VMs) | – | Proxmox: AGPL-3.0; Windows-VMs: Microsoft-Lizenz des Betreibers | nicht im Repo | nicht Teil des Programms | Lizenzierung der Test-Windows-Systeme liegt beim Betreiber | Test |
| Eigene Skripte (`scripts/`, `ci/`, `tools/`) | – | eigene (`LICENSE`) | – | ja | keine | Werkzeuge |

## Automatische Prüfung (CI)

`ci/drittsoftware-lizenzen-pruefen.py` liest nach `dotnet restore` alle NuGet-Pakete (auch transitive) aus den `project.assets.json`
und vergleicht ihre Lizenzangabe mit `ci/drittsoftware-erlaubnisliste.txt`. Rot wird die CI bei:

- einem Paket, das nicht in der Erlaubnisliste steht,
- einer Lizenz im Paket, die von der Liste abweicht (Lizenzwechsel bei einem Update),
- einem verbotenen Merkmal in der Lizenz (GPL, AGPL, LGPL, SSPL, BUSL, NonCommercial, NC als eigenes Wort, Proprietary),
- einem ausgelieferten Paket (Projekt unter `src/`), das nicht in `THIRD-PARTY-NOTICES` steht.

Nicht geprüft werden kann so alles, was kein NuGet-Paket ist (Inno Setup, Icons, Schriften, Docker-Images, CI-Werkzeuge, Wortliste);
dafür gilt die Handarbeit nach „Neue Abhängigkeit aufnehmen“. Bei Paketen mit Lizenzdatei (`Datei:…`) vergleicht die Prüfung nur den Dateinamen, nicht den Inhalt; ein Lizenzwechsel dort fällt nur beim Lesen der Datei auf. Weder die Versionen in dieser Datei noch in `THIRD-PARTY-NOTICES` werden geprüft. Überzählige Einträge in `THIRD-PARTY-NOTICES` und in dieser Datei erkennt
die Prüfung nicht; sie werden beim nächsten Release-Gate von Hand verglichen. Quellen der Tabellen: `dotnet restore`, `obj/project.assets.json` und
die `.nuspec`-Dateien im NuGet-Verzeichnis (genau das liest das Skript).

## Neue Abhängigkeit aufnehmen

1. Einbindestelle: ein Satz, warum diese Bibliothek statt Eigenbau; CVE-Prüfung (Skill `dependency-check`), siehe `AGENTS.md` Teil B.
2. Lizenz beim Hersteller prüfen (Paketdaten, Lizenzdatei, Repository). Erlaubt: MIT, BSD, Apache-2.0, ISC, MS-PL, zlib, CC0,
   Unlicense; bei Schriften zusätzlich OFL (SIL Open Font License); bei Bildern, Icons und Texten CC-BY (mit Namensnennung).
   Copyleft (GPL, LGPL, AGPL, MPL) nur nach Prüfung und Freigabe des Repo-Owners. Nicht-kommerzielle
   Lizenzen (z. B. CC-BY-NC) und unklare Lizenzen nie.
3. Zeile in diese Datei (passende Tabelle) und Stand oben anpassen.
4. **NuGet-Paket:** Lizenz auslesen mit `python3 -I ci/drittsoftware-lizenzen-pruefen.py` (nach `dotnet restore`, Python 3.8 oder neuer);
   die Meldung zeigt die Lizenz des Pakets. Zeile in `ci/drittsoftware-erlaubnisliste.txt` im Format `Paketname Lizenz` (SPDX-Name oder
   `Datei:<Lizenzdatei>`). Transitive Pakete (die ein Paket mitbringt) muss man ebenfalls eintragen, die Prüfung nennt sie. Wird
   das Paket ausgeliefert: Abschnitt in `THIRD-PARTY-NOTICES` nach dem Muster der vorhandenen (`Paket: Name`, Version, Lizenz, Copyright, Text).
5. **Schrift, Icon, Bild, Ton, Wortliste:** Datei nur mitliefern, wenn die Lizenz Einbetten und Weitergabe erlaubt. Ablage unter
   `design/` und Eintrag in `design/KATALOG.md` (Name, Bedeutung, Quelle, Lizenz, Textalternative); Lizenztext und Namensnennung in
   `THIRD-PARTY-NOTICES`. Weitere Lucide-Icons sind durch deren ISC-Lizenz abgedeckt.

## Grenzen dieser Prüfung

- Technische Vorprüfung, keine Rechtsberatung. Lizenzangaben wurden aus Paketdaten, Lizenzdateien und Herstellerseiten gelesen,
  nicht juristisch bewertet.
- Geprüft ist der Stand vom 2026-12-14 (Pakete im NuGet-Verzeichnis nach `dotnet restore`). Spätere Versionen können andere Lizenzen
  haben; dafür gibt es die CI-Prüfung.
- Die HälpMi-Lizenz selbst (`LICENSE`, source-available) ist nicht Gegenstand; ihre rechtliche Prüfung ist offen
  (`docs/entscheidungen/0008-lizenz-source-available.md`).
