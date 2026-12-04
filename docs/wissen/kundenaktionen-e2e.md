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
| I1 | Erstinstallation per Doppelklick: Assistent, Raum-Seite ausfüllen, Installieren, Fertigstellen | Admin | T27 (nach stiller Deinstallation am Suite-Ende); ab #259 T1 | Kundenweg |
| I2 | Erstinstallation per Doppelklick wie I1 | User | ab #259 T1 auf B und C | Kundenweg |
| I3 | Raum-Seite mit leerem Pflichtfeld weiterklicken: Meldung „Bitte eine Raumbezeichnung/Raumnummer eingeben“, Seite bleibt | beide | ab #259 T1 (A) | Kundenweg |
| I4 | Haken auf der Fertig-Seite: „Dashboard öffnen“ (Admin) bzw. „HälpMi Konfiguration öffnen“ (User) öffnet das Fenster | beide | ab #259 T1 | Kundenweg |
| I5 | Stille Erstinstallation ohne `settings.json` (`/VERYSILENT`): wird abgelehnt, nichts installiert | beide | ab #259 T28 | Kundenweg |
| I6 | Stille Installation mit vorab verteilter `settings.json` (Softwareverteilung) | beide | bis #259 T1, ab #259 T29 (Reparatur/Verteilung still) | Kundenweg |
| I7 | Update vom Kundenstand 0.46.1 per Doppelklick: keine Raum-Seite, Geräte-ID, Raum, Profile und Lizenz bleiben, genau ein Agent mit neuer Version | beide | ab #259 T30 (C, Upgrade 0.46.1 → aktuell) | Kundenweg |
| I8 | Gleiche Version erneut per Doppelklick: Rückfrage „Erneut installieren (Reparatur)?“ → Ja, Raum-Seite übersprungen | beide | ab #259 T29 (A); T24 still | Kundenweg |
| I9 | Reparatur-Rückfrage mit Nein: Installer endet, nichts geändert | beide | ab #259 T29 (A) | Kundenweg |
| I10 | Älteren Installer starten (Downgrade): Meldung, Abbruch | beide | ab #259 T30 (C, 0.46.1 nach dem Update) | Kundenweg |
| I11 | Deinstallation über Startmenü „HälpMi deinstallieren“, Rückfrage „Einstellungen entfernen?“ → Nein: Programm weg, `%ProgramData%\HaelpMi` bleibt | beide | ab #259 T31 (B) | Kundenweg |
| I12 | Neuinstallation nach I11 per Doppelklick: Raum-Seite übersprungen, Geräte-ID gleich | beide | ab #259 T31 (B) | Kundenweg |
| I13 | Deinstallation wie I11, Rückfrage → Ja: alles entfernt (Programm, Daten, Aufgabe, Firewall-Regeln) | beide | ab #259 T31 (B, danach Neuinstallation per Assistent); T27 still | Kundenweg |
| I14 | Installer mit Kundenpasswort (optional) | beide | – | Lücke: braucht eine eigene Installer-Variante im Build-Job, Vorschlag im PR |
| I15 | Autostart bei Windows-Anmeldung | beide | T1 prüft die Aufgabe, die Tests starten sie per `schtasks /Run` | Ausnahme: eine echte Ab-/Anmeldung trennt die Runner-Sitzung; Handtest 9e |

## Startmenü, Tray-Symbol, Tastenkürzel

| # | Aktion | Rolle | Testfall | Stand |
|---|---|---|---|---|
| S1 | Startmenü „HälpMi Dashboard“ | Admin | T2 | Kundenweg |
| S2 | Startmenü „HälpMi Konfiguration“ | User | ab #259 T32 (B) | Kundenweg |
| S3 | Tray-Symbol Doppelklick: öffnet die Konfiguration | beide | ab #259 T32 | Kundenweg |
| S4 | Tray-Menü „HälpMi konfigurieren“ | beide | ab #259 T32 | Kundenweg |
| S5 | Tray-Menü „Dashboard öffnen“ (nur Admin; beim User fehlt der Eintrag) | beide | ab #259 T32 | Kundenweg |
| S6 | Tray-Menü „Über HälpMi“: Info-Fenster mit Version, „Schließen“ | beide | ab #259 T32 | Kundenweg |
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
| E4 | Raum/Raumnummer anklicken: Hinweis „nur Admin“ → „Verstanden“; Änderung speichern beim Verlassen | beide | ab #259 T33 | Kundenweg |
| E5 | Raum leeren und Feld verlassen: wird nicht gespeichert | beide | ab #259 T33 | Kundenweg |
| E6 | Eingangston wählen | beide | ab #259 T33 | Kundenweg |
| E7 | „Erneut suchen“ | beide | ab #259 T33 | Kundenweg |
| E8 | Knopf „Admin-Dashboard öffnen“ (nur Admin sichtbar) | Admin | ab #259 T33 | Kundenweg |

## Admin-Dashboard

| # | Aktion | Testfall | Stand |
|---|---|---|---|
| D1 | Neues Alarm-Profil | T6 | Kundenweg |
| D2 | Profilname, Schwelle, Tastenkürzel ändern (Speichern beim Verlassen) | T6, T7 | Kundenweg |
| D3 | Alarmtext ändern | ab #259 T34 | Kundenweg |
| D4 | Sender und Empfänger: Nutzer | T6 | Kundenweg |
| D5 | Empfänger: Gruppe | T6 | Kundenweg |
| D6 | Sender: Räume, Gruppen; Empfänger: Räume | ab #259 T34 | Kundenweg |
| D7 | Anzeige „Nutzer / Gerät / Beides“ | ab #259 T34 | Kundenweg |
| D8 | „Empfängerliste übertragen“ → „Auswahl übernehmen“ bzw. „Abbrechen“ | ab #259 T34 | Kundenweg |
| D9 | Alarm-Profil löschen, „Rückgängig“ | ab #259 T34 | Kundenweg |
| D10 | Neue Gruppe, Name, Geräte | T6 | Kundenweg |
| D11 | Gruppe löschen, „Rückgängig“ | ab #259 T34 | Kundenweg |
| D12 | Gerät aktivieren/deaktivieren (Geräte / Lizenz) | T8, T15, T16 | Kundenweg |
| D13 | Notiz zu einem Gerät | ab #259 T35 | Kundenweg |
| D14 | Gerät „Als deinstalliert markieren“ und Markierung aufheben | ab #259 T35 | Kundenweg |
| D15 | Gerät löschen; das Gerät zeigt „Jetzt deinstallieren“ | ab #259 T35 (Löschen von C, Hinweis auf C) | Kundenweg |
| D16 | „User-Installer exportieren“, Hinweis „Ordner öffnen“ | ab #259 T35 | Kundenweg |
| D17 | Reiter „Updates“ (Freigeben, Nächste Stufe, Stoppen, Rückgängig) | – | Ausnahme: Reiter ist ausgeblendet, Update-Pipeline inaktiv (AGENTS.md Teil B) |
| D18 | Zwei Admins bearbeiten denselben Datensatz (Exklusiv-Edit-Lock) | – | Lücke: die Suite hat ein Admin-Gerät; Vorschlag: B als zweites Admin-Gerät in einem eigenen Lauf |

## Lizenz

| # | Aktion | Rolle | Testfall | Stand |
|---|---|---|---|---|
| L1 | Lizenz einspielen (Kopfzeile des Dashboards) | Admin | T9 L2 | Kundenweg |
| L2 | Lizenz einspielen im Reiter „Geräte / Lizenz“ | Admin | ab #259 T36 | Kundenweg |
| L3 | Ungültigen Schlüssel einspielen: Meldung „nicht als Lizenzschlüssel erkannt“; „Abbrechen“ | Admin | ab #259 T36 | Kundenweg |
| L4 | Ohne Lizenz: Erinnerung, Sperre, Banner; Selbsttest geht | beide | T9 L1 | Kundenweg (Lizenzdatei-Wechsel ist Testvorbereitung) |
| L5 | Bald ablaufend: Warnung, „Später erinnern“ | Admin | T9 L3 | Kundenweg |
| L6 | Abgelaufen: Soft-Expiry, Hinweise | beide | T9 L4, T17 | Kundenweg |
| L7 | Erinnerungs-Toast „Dashboard öffnen“ | Admin | ab #259 T36 | Kundenweg |
| L8 | Kontingent überschritten: Hinweis je Gerät „Gelesen“ | Admin | – | Lücke: braucht eine Lizenz mit Kontingent 1 im Build-Job, Vorschlag im PR |
| L9 | Lizenz-Übernahme vom Peer (automatisch) | beide | T9, T14 | Kundenweg (keine Bedienung) |

## Fehlerwege ohne eigene Bedienung

| # | Situation | Testfall | Stand |
|---|---|---|---|
| F1 | Laufzeitfehler im Installer (#252/#254) | T27 (Marke `[T27A]`), ab #259 jede Assistenten-Installation | Kundenweg |
| F2 | Agent startet ohne `deployment.json`: „Installation unvollständig“ | T25 | Kundenweg |
| F3 | Beschädigte `settings.json`: Meldung mit Lösungsweg „neu installieren/reparieren“ | – | Ausnahme: Fehlerinjektion, keine Kundenaktion; Unit-Tests `SettingsStore` |
| F4 | `HaelpMi.Config.exe` fehlt: „Start fehlgeschlagen“ | – | Ausnahme wie F3 |
| F5 | Tastenkürzel von einem anderen Programm belegt | – | Lücke, Produktbefund: der Fehler landet nur im `audit.log`, der Nutzer erfährt nichts (siehe PR) |

## Zählung

Stand vor #259 (develop plus T27 aus #255): 70 Aktionen, davon 26 über den Kundenweg, 3 nur als
Abkürzung (I2, I8, I13), 35 Lücken, 6 Ausnahmen. „ab #259“ markiert die Fälle, die #259 ergänzt; den
erreichten Stand nach #259 hält der PR fest.
