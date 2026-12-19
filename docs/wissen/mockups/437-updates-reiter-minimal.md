# Skizze Ticket 437 (Teil 2): Reiter Updates auf das Wesentliche

Ersetzt den Aufbau des Reiters in `mockup-updates.md` und die Zeilen zum Reiter in `437-updates-geraete.md` (Vorgabe Hannes, 19.12.2026). Desktop-Breite; mobil nicht zutreffend (WPF-Desktop-App). Alle Texte, die nicht wörtlich von Hannes stammen, sind Platzhalter (mit * markiert).

## Wer nutzt es wofür
- Admin (Verwaltungskraft/IT) am Admin-PC: Update starten, Fortschritt sehen.
- Alle anderen PCs: nur Anzeige.

## Aufbau (Admin-PC)
```
 Updates                                              [⟳]
 Version 1.0.1 ausrollen:  [Aktualisieren]
 Update gestartet.                       (Rückmeldezeile, nur nach Aktion)
 PC        Raum      Version   Status
 PC-0815   Empfang   1.0.1     ✔ Aktuell
 PC-0922   Büro 12   1.0.0     ⏳ Wartet: PC ist gerade im Alarm*
```
Je Zustand ändert sich nur die Zeile „ausrollen“ und die Rückmeldezeile; Tabelle immer gleich.

## Zustände
| Zustand | Zeile „ausrollen“ | Rückmeldezeile |
|---|---|---|
| Leer (nichts eingelesen) | „Kein Update eingelesen.“* + [Update-Dateien einlesen] | – |
| Schritt dieser PC | „Version X ausrollen:“ [Aktualisieren] | – |
| Schritt Alle (eigener PC aktuell, andere nicht) | „Version X ausrollen:“ [Alle aktualisieren] | – |
| Läuft | Knopf ausgeblendet; „Version X wird ausgerollt“* | „Update gestartet.“, danach Fortschritt in der Tabelle |
| Fertig | Zeile entfällt | „Fertig: alle PCs auf X.“ |
| Fehler | Knopf wie vorher (erneut versuchen) | Kurzer Satz mit Lösungsweg, z. B. „PC-0922 fehlgeschlagen. Neu starten, dann erneut aktualisieren.“* |
| Nicht-Admin-PC | Nur Text „Version X“, kein Knopf | – |
| Offline/Dienst antwortet nicht | Knopf ausgeblendet | „Update-Dienst antwortet nicht. Dienst „HälpMi Update“ neu starten.“* ; Tabelle zeigt letzten Stand: „Stand von 11:42“ |

## Status je Gerät (ein Symbol plus Wort)
✔ Aktuell, ▶ Läuft, ⏳ Wartet (+ Grund im Satz), ⏻ Ausgeschaltet, ! Fehlgeschlagen, ■ Angehalten, ◌ Nicht zugelassen.
Wartegründe (ehrlich, nur zutreffende): „Wartet: PC ist im Alarm“*, „Wartet: ist nach einem anderen PC dran“*.

## Elemente (Namen)
`UpdatesTab`: `RolloutRow` (Text `RolloutLabel` + Knopf `RolloutButton`), `FeedbackText` (live, assertive), `PcList` (Spalten PC, Raum, Version, Status), `RefreshButton`, `ReadFilesButton`.
Entfallen: `BannerBorder`, `StatusLine`, `WhoWhenText`, `InfoLine`, `AdminPcsLine`, `StepTitleText`, `StepLinesPanel`, `StaleText`, `NoDistributionText`, `VersionHelpText`, `PcHelpText`, `FailedHintButton`, `SecondaryTaskButton`, `BusyBar` (Fortschritt steht in der Tabelle). `TrustListButton` siehe Lücken.

## Texte (Schlüssel: Text)
- `RolloutLabel`: „Version {0} ausrollen:“ (Hannes)
- `BtnSelf`: „Aktualisieren“ (Hannes); `BtnAll`: „Alle aktualisieren“ (Hannes)
- `ColVersion`: „Version“ (Hannes)
- `FbStarted`: „Update gestartet.“ (Hannes); `FbDone`: „Fertig: alle PCs auf {0}.“ (Hannes, „z. B.“)
- `FbError`: „{0} fehlgeschlagen. {1}“* (Lösungsweg je Fehler); `FbService`: siehe Tabelle*
- `EmptyNone`: „Kein Update eingelesen.“*; `BtnRead`: „Update-Dateien einlesen“ (bestehend)
- `StAktuell/Laeuft/Wartet/Aus/Fehler/Angehalten/NichtZugelassen`: Wörter siehe oben
- `ConfirmAll`: ein Satz*, z. B. „Alle zugelassenen PCs werden aktualisiert. Das lässt sich nicht zurücknehmen.“ + [Alle aktualisieren] [Nichts ändern]

## Aktualisierung der Liste
Beim Betreten, nach Änderung der Geräteliste, nach jedem Schritt, bei laufender Verteilung lokal alle ~10 s (kein Netzverkehr, vereinbar mit „kein Polling im Leerlauf“, solange nur lokal gelesen wird). Werte ohne Sprung ersetzen; bei Fehlschlag „Stand von hh:mm“, keine Relativzeit.

## Tastatur und Screenreader (WCAG 2.2 AA)
- Tab-Reihenfolge: Knopf, Liste, ⟳. Fokus nach Klick bleibt am Knopf bzw. wandert auf die Rückmeldezeile, wenn der Knopf verschwindet (kein Fokusverlust).
- `FeedbackText` ist Live-Region (Fehler assertive, sonst polite). Zeilenname z. B. „PC-0922, Büro 12, Version 1.0.0, Wartet: PC ist im Alarm“.
- Status immer Symbol plus Wort, nie nur Farbe; Kontrast 4,5:1; Knopf ausgeblendet statt deaktiviert; Zielgröße min. 24 px.

## Abgleich UX-Regeln
- Eine Hauptaktion, klarer Knopfname, Rückmeldung nach jeder Aktion: erfüllt. Sichtbarer Systemstatus durch Tabelle: erfüllt.
- Gefährliche Aktion „Alle“ braucht Bestätigung mit Folge in einem Satz: `ConfirmAll`. Fokus auf „Nichts ändern“.
- Weniger Text als zuvor; Hilfe über Tooltip an der Zeile (nur Wartegrund), nicht als Textblock.

## Lücken und Widersprüche in den Vorgaben
1. „Update-Dateien einlesen“ fehlt in der Vorgabe, bleibt aber nötig. Vorschlag: nur im Zustand „leer“ als Knopf in der Zeile; sonst als Eintrag eines Menüs am ⟳ („Neues Update einlesen“). Entscheidung Hannes.
2. „Keine Bestätigungsdialoge mit Textwand“ vs. „Alle aktualisieren“ ist nicht umkehrbar (Teil A: Folgen klar benennen): Vorschlag Ein-Satz-Bestätigung (`ConfirmAll`), sonst Regelverstoß.
3. „Keine Statuszeilen“ vs. Rückmeldung und Fehler-/Dienstmeldung: Rückmeldezeile bleibt, sonst keine Information bei Fehler. Zusatzzeile „Stand von …“ nur bei Fehlschlag der Aktualisierung.
4. „Sperre/Vertrauensliste“ (`TrustListButton`), „Verteilung anhalten“ und „Erneut freigeben“ stehen nicht in den Vorgaben: Wohin? Ohne Anhalten gibt es keinen Not-Aus im Reiter (Architekturprinzip: Not-Aus pro Kreis). Vorschlag: Anhalten als Knopf nur im Zustand „läuft“; Sicherheitsliste ins ⟳-Menü.
5. „Aktualisieren“ je Gerät an fremden PCs ist nach Stand des Update-Wegs nicht möglich (siehe Teil 1); nur „Alle aktualisieren“.
6. „angehalten“ und „nicht zugelassen“ brauchen bei „kurzer Satz“ trotzdem einen Lösungsweg (Teil A), z. B. „Nicht zugelassen: unter Geräte zulassen.“*
7. „Alle“ erfolgt laut Rollout-Regel nach erfolgreichem Selbsttest dieses PCs; bis dahin „Wartet“ am eigenen PC, damit der Knopf nicht zu früh erscheint.
8. Das ~10-s-Neulesen darf keinen Netzverkehr auslösen (nur Agent/lokaler Dienst).
9. Dialoge zu Datenschutz: Tabelle zeigt Gerät und Raum, keine Klarnamen.
