# Kundenaktionen und E2E-Abdeckung

Inventar aller Aktionen, die ein Kunde (Admin oder User) mit HälpMi ausführen kann, abgeglichen mit der
E2E-Suite `tests/HaelpMi.E2E.Tests` (Testfälle T1 ff., siehe `test-strategie.md` Abschnitt H).

Maßstab: Eine Aktion gilt nur dann als abgedeckt, wenn der Test sie **so ausführt wie der Kunde**
(Doppelklick auf den Installer, Assistent, Klicks in der Oberfläche über FlaUI, Tastenkürzel). Dateien von
Hand schreiben, stille Installer-Aufrufe mit vorab geschriebener `settings.json` oder Prozessstarts per
`schtasks` sind **Testvorbereitung**, kein Kundenweg.

Spalte „Stand“:

- **Kundenweg**: ein E2E-Fall führt die Aktion über die Oberfläche aus und prüft das Ergebnis.
- **Abkürzung**: ein E2E-Fall prüft das Ergebnis, erreicht es aber nicht über den Kundenweg.
- **Lücke**: kein E2E-Fall.
- **Ausnahme**: bewusst nicht im E2E, mit Begründung; Abdeckung steht dabei.

Neue Kundenaktionen kommen in diese Tabelle, zusammen mit ihrem E2E-Fall.

## Installer

| # | Aktion | Rolle | Testfall | Stand |
|---|---|---|---|---|
| I1 | Erstinstallation per Doppelklick: Assistent, Raum-Seite ausfüllen, Installieren, Fertigstellen | Admin | T1 (A), T27 | Kundenweg |
| I2 | Erstinstallation per Doppelklick wie I1 | User | T1 (B), T32 (B, nach vollständiger Deinstallation) | Kundenweg |
| I3 | Raum-Seite mit leerem Pflichtfeld weiterklicken: Meldung „Bitte eine Raumbezeichnung/Raumnummer eingeben“, Seite bleibt | beide | T1 (A) | Kundenweg |
| I4 | Haken auf der Fertig-Seite: „Dashboard öffnen“ (Admin) bzw. „HälpMi Konfiguration öffnen“ (User) ist vorausgewählt und öffnet das Fenster | beide | T1, T29, T30, T32, T38 | Kundenweg |
| I5 | Stille Erstinstallation ohne `settings.json` (`/VERYSILENT` mit Meldung; mit `/SUPPRESSMSGBOXES` ohne Meldung): wird abgelehnt, nichts installiert | beide | T28 (B; Skript gemeinsam für Admin und User) | Kundenweg |
| I6 | Stille Installation bzw. Reparatur bei vorhandener `settings.json` (Softwareverteilung) | beide | T24 (A, stille Reparatur); mit `produkt_ref` T1 | Kundenweg |
| I7 | Update vom Kundenstand 0.46.1 per Doppelklick bei laufendem Agent: keine Raum-Seite, Geräte-ID, Raum und Lizenz bleiben, genau ein Agent mit neuer Version, keine Firewall-Sperre | User | T42 (A und B, Admin zuerst), T30 (Kundenstand per Assistent), T1 (Update), T31 (Ergebnis), alle auf C | Kundenweg |
| I8 | Gleiche Version erneut per Doppelklick: Rückfrage „Erneut installieren (Reparatur)?“ → Ja, Raum-Seite übersprungen, Geräte-ID bleibt | beide | T29 (A; Skript gemeinsam) | Kundenweg |
| I9 | Reparatur-Rückfrage mit Nein: Installer endet, nichts geändert, Agent läuft weiter | beide | T29 (A; Skript gemeinsam) | Kundenweg |
| I10 | Älteren Installer starten (Downgrade): Meldung „neuere Version“, Abbruch, nichts geändert | beide | T40 (A, aktueller Installer; neuere Version nur in der Registry vorgegeben), T31 (C, 0.46.1 nach dem Update) | Kundenweg |
| I11 | Deinstallation über Startmenü „HälpMi entfernen“, Rückfrage „Einstellungen entfernen?“ → Nein: Programm, Aufgabe und Startmenü weg, `settings.json` bleibt | beide | T32 (B; Skript gemeinsam) | Kundenweg |
| I12 | Neuinstallation nach I11 per Doppelklick: Raum-Seite übersprungen, Geräte-ID gleich | beide | T32 (B; Skript gemeinsam) | Kundenweg |
| I13 | Deinstallation wie I11, Rückfrage → Ja: alles entfernt (Programm, Daten, Aufgabe, Firewall-Regeln); ebenso über den Hinweis „Jetzt deinstallieren“ | beide | T32 (B, danach Neuinstallation mit Raum-Seite), T37 (C) | Kundenweg |
| I14 | Admin-Installer mit Passwort (Pflicht; der User-Installer hat keines) und Bestätigung des Kontos für das Dashboard | Admin | T1 (A), T27, T29, T38, T42 | Kundenweg; fremdes Administratorkonto siehe I16 |
| I15 | Autostart bei Windows-Anmeldung | beide | T1 prüft die Aufgabe, die Tests starten sie per `schtasks /Run` | Ausnahme: eine echte Ab-/Anmeldung trennt die Runner-Sitzung; Handtest 9e |
| I16 | UAC-Abfrage beim Start des Installers | beide | – | Ausnahme: auf den Test-VMs erhöht Windows ohne Abfrage (`ConsentPromptBehaviorAdmin=0`), die Abfrage läuft auf dem sicheren Desktop und ist nicht automatisierbar |
| I17 | Admin-Setup über eine User-Installation per Doppelklick (Rollenwechsel): Geräte-ID und Raum bleiben, Haken, Tray, Startmenü und Einstellungsfenster öffnen das Dashboard | Admin | T38 (A) | Kundenweg |
| I18 | User-Setup über eine Admin-Installation per Doppelklick: kein Dashboard mehr, Geräte-ID und Raum bleiben | User | T38 (A) | Kundenweg |

## Startmenü, Tray-Symbol, Tastenkürzel

| # | Aktion | Rolle | Testfall | Stand |
|---|---|---|---|---|
| S1 | Startmenü „HälpMi Dashboard“ | Admin | T2 | Kundenweg |
| S2 | Startmenü „HälpMi Konfiguration“ | User | T33 (B) | Kundenweg |
| S3 | Tray-Symbol Doppelklick: öffnet die Konfiguration | beide | T33 (A, B) | Kundenweg |
| S4 | Tray-Menü „HälpMi konfigurieren“ | beide | T33 (A, B) | Kundenweg |
| S5 | Tray-Menü „Dashboard öffnen“ (nur Admin; beim User fehlt der Eintrag) | beide | T33 (A, B) | Kundenweg |
| S6 | Tray-Menü „Über HälpMi“: Fenster mit Version, Gerätename, Kundennummer, „Schließen“ | beide | T33 (A, B) | Kundenweg |
| S7 | Alarm per Tastenkürzel | beide | T5, T6, T7, T12 u. a. | Kundenweg |

## Alarmfenster und Sender-Banner

| # | Aktion | Rolle | Testfall | Stand |
|---|---|---|---|---|
| W1 | Alarmfenster „Bin unterwegs“ | beide | T3, T5, T12 | Kundenweg |
| W2 | Alarmfenster „Schließen“ erst nach Schwelle | beide | T6, T12 | Kundenweg |
| W3 | Sender-Banner „Abbrechen“ | beide | T6, T23 | Kundenweg |
| W4 | Sender-Banner schließen (X) | beide | T5, T6 | Kundenweg |
| W5 | Hotkey ohne Empfänger: „Kein Empfänger eingestellt!“ | beide | T22, T8 | Kundenweg |
| W6 | Hotkey auf gesperrtem Gerät: Hinweisdialog | beide | T8, T9 | Kundenweg |
| W7 | Alarmfenster über Vollbild-Anwendungen | beide | – | Ausnahme: Vollbild-DirectX-Anwendung auf der VM nicht nachstellbar; Handtestplan Test 6 |
| W8 | Alarmton hörbar, auch bei stummem Standardgerät | beide | – | Ausnahme: braucht Audio-Loopback (test-strategie.md F1/F2); Handtestplan Test 6 |

## Einstellungsfenster (HaelpMi.Config ohne Dashboard)

| # | Aktion | Rolle | Testfall | Stand |
|---|---|---|---|---|
| E1 | Selbsttest | beide | T3 | Kundenweg |
| E2 | Selbsttest ohne Alarm-Profil: Meldung, „Ja“ öffnet das Dashboard | Admin | T21 | Kundenweg |
| E3 | „Meine Alarme“ auswählen: Kürzel und Empfänger | beide | T7 | Kundenweg |
| E4 | Raum/Raumnummer anklicken: Hinweis „nur Admin“ → „Verstanden“; Änderung speichern beim Verlassen | beide | T34 (A, B) | Kundenweg |
| E5 | Raum leeren und Feld verlassen: wird nicht gespeichert | beide | T34 (A, B) | Kundenweg |
| E6 | Eingangston wählen | beide | T34 (A, B) | Kundenweg |
| E7 | „Erneut suchen“ | beide | T34 (A, B) | Kundenweg |
| E8 | Knopf „Admin-Dashboard öffnen“ (nur Admin sichtbar) | Admin | T34 (A) | Kundenweg |

## Admin-Dashboard

| # | Aktion | Testfall | Stand |
|---|---|---|---|
| D1 | Neues Alarm-Profil | T6 | Kundenweg |
| D2 | Profilname, Schwelle, Tastenkürzel (auch mit Sondertaste `^`) ändern (Speichern beim Verlassen) | T6, T7 | Kundenweg |
| D3 | Alarmtext ändern | T35 | Kundenweg |
| D4 | Sender und Empfänger: Nutzer | T6 | Kundenweg |
| D5 | Empfänger: Gruppe | T6 | Kundenweg |
| D6 | Sender: Räume, Gruppen; Empfänger: Räume | T35 | Kundenweg |
| D7 | Anzeige „Nutzer / Gerät / Beides“ | T35 | Kundenweg |
| D8 | „Empfängerliste übertragen“ → „Auswahl übernehmen“ bzw. „Abbrechen“ | T35 | Kundenweg |
| D9 | „Rückgängig“ nach einer Änderung; Alarm-Profil löschen | T35, T66 | Kundenweg; „Rückgängig“ nach dem Löschen: Produktbefund, siehe unten |
| D10 | Neue Gruppe, Name, Geräte | T6 | Kundenweg |
| D11 | Gruppe löschen | T35 | Kundenweg; „Rückgängig“ nach dem Löschen: Produktbefund, siehe unten |
| D12 | Gerät aktivieren/deaktivieren (Geräte / Updates); deaktiviert fehlt es in der Sender-, Empfänger- und Gruppenauswahl | T8, T15, T16 | Kundenweg |
| D13 | Notiz zu einem Gerät | T36 | Kundenweg |
| D14 | Gerät „Als deinstalliert markieren“ und Markierung aufheben; das Gerät zeigt bzw. schließt „Jetzt deinstallieren“ | T37 (A markiert C) | Kundenweg |
| D15 | Gerät löschen | T37 (A löscht C) | Kundenweg |
| D16 | „User-Installer exportieren“, Hinweis „Ordner öffnen“ | T36 | Kundenweg |
| D19 | Erstbestätigung der vorhandenen Einstellungen und „Alle zulassen“ (Sammelzulassung) im Geräte-Reiter | T47 | Kundenweg |
| D17 | Reiter „Geräte / Updates“ öffnen, „Sicherheitsliste einlesen“ öffnen und mit Esc schließen | T48 | Kundenweg |
| D18 | „Update-Dateien einlesen“ (beide Dateien über den Dateidialog), „Aktualisieren“ in der Zeile des eigenen PCs, „Alle aktualisieren“; Zustandssymbol hinter der Version | T49 | Kundenweg. Weitere Verteilungen (T50 bis T54) laufen über die Schnittstelle des Dashboards: Nach der Freigabe für alle zeigt der Reiter „Updates“ kein Einlesen mehr (Produktbefund, `docs/plan/ap8-e2e-luckenanalyse.md`); Ausnahme bis zur Klärung |
| D18 | Zwei Admins bearbeiten denselben Datensatz (Exklusiv-Edit-Lock) | – | Lücke: die Suite hat ein Admin-Gerät; Vorschlag: B als zweites Admin-Gerät in einem eigenen Lauf |
| D19 | Schon vergebenes Kürzel im Tastenkürzel-Feld erneut drücken: kein Alarm, Kürzel bleibt eingetragen | T39 | Kundenweg |

## Lizenz

| # | Aktion | Rolle | Testfall | Stand |
|---|---|---|---|---|
| L1 | Lizenz einspielen (Kopfzeile des Dashboards) | Admin | T9 L2 | Kundenweg |
| L2 | Lizenz einspielen im Reiter „Geräte / Updates“ | Admin | T36 | Kundenweg |
| L3 | Ungültigen Schlüssel einspielen: Meldung „nicht als Lizenzschlüssel erkannt“; „Abbrechen“ | Admin | T36 | Kundenweg |
| L4 | Ohne Lizenz: Erinnerung, Sperre, Banner; Selbsttest geht | beide | T9 L1 | Kundenweg (Lizenzdatei-Wechsel ist Testvorbereitung) |
| L5 | Bald ablaufend: Warnung, „Später erinnern“ | Admin | T9 L3 | Kundenweg |
| L6 | Abgelaufen: Soft-Expiry, Hinweise | beide | T9 L4, T17 | Kundenweg |
| L7 | Erinnerungs- bzw. Kontingent-Hinweis „Dashboard öffnen“ | Admin | T9 L4 (Erinnerungs-Toast) | Kundenweg (Kontingent-Hinweis: siehe L8) |
| L8 | Kontingent überschritten: Hinweis je Gerät „Gelesen“ | Admin | – | Lücke: braucht eine Lizenz mit Kontingent 1 im Build-Job (Entscheidung offen) |
| L9 | Lizenz-Übernahme vom Peer (automatisch) | beide | T9, T14 | Kundenweg (keine Bedienung) |

## Fehlerwege ohne eigene Bedienung

| # | Situation | Testfall | Stand |
|---|---|---|---|
| F1 | Laufzeitfehler im Installer (#252/#254) | T1 (`[T1A]`), T27 (`[T27A]`), T29, T30, T32, T38 | Kundenweg |
| F2 | Agent startet ohne `deployment.json`: „Installation unvollständig“ | T25 | Kundenweg |
| F3 | Beschädigte `settings.json`: Meldung mit Lösungsweg „neu installieren/reparieren“ | – | Ausnahme: Fehlerinjektion, keine Kundenaktion; Unit-Tests `SettingsStore` |
| F4 | `HaelpMi.Config.exe` fehlt: „Start fehlgeschlagen“ | – | Ausnahme wie F3 |
| F5 | Tastenkürzel von einem anderen Programm belegt | – | Lücke, Produktbefund: der Fehler landet nur im `audit.log`, der Nutzer erfährt nichts |

## Produktbefunde aus dem Inventar

- „Gerät löschen“ im Reiter „Geräte / Updates“ löscht sofort und endgültig, ohne Bestätigung (AGENTS.md Teil A, UI:
  gefährliche Aktionen brauchen eine Bestätigung).
- Alarm-Profil und Gruppe werden ohne Bestätigung gelöscht; laut Code deckt „Rückgängig“ ein Versehen ab. Nach dem
  Löschen ist aber ein anderes Profil bzw. keine Gruppe gewählt, „Rückgängig“ wirkt dann auf das andere Profil bzw.
  gar nicht. Das Löschen lässt sich so nicht zurücknehmen.
- Ein vom System oder einem anderen Programm belegtes Tastenkürzel meldet der Agent nur im `audit.log` (F5).
- Der Admin- und User-Installer zeigt bei `/VERYSILENT /SUPPRESSMSGBOXES` auf einem neuen Gerät die Meldung „nicht unbeaufsichtigt“ trotzdem (`MsgBox` statt `SuppressibleMsgBox`) und wartet auf „OK“; eine Softwareverteilung hängt dort (T28, Marke `[T28S]`). Behoben in #263 (#259 baut auf dessen Branch auf, T28 prüft den Fix).
- „Erneut suchen“ im Einstellungsfenster gibt außer dem kurz gesperrten Knopf keine Rückmeldung.

## Zählung

| Stand | Aktionen | Kundenweg | nur Abkürzung | Lücke | Ausnahme |
|---|---|---|---|---|---|
| vor #259 (develop plus T27 aus #255) | 70 | 26 | 3 | 35 | 6 |
| mit #259 | 71 | 60 | 0 | 4 | 7 |
| mit #283 | 73 | 62 | 0 | 4 | 7 |

Mit #259 kam I16 (UAC-Abfrage) als Ausnahme dazu. Offene Lücken: D18 (Edit-Lock zweier Admins),
L8 (Kontingent-Hinweis „Gelesen“), F5 (belegtes Tastenkürzel, wartet auf Produktentscheidung).
Ob ein Fall auf den VMs wirklich grün läuft, steht im PR (E2E-Lauf).
