# UI-Skizzen für 1.0.1 (Entwurf zur Freigabe durch Hannes)

Status: **Entwurf, nichts davon ist gebaut.** Bildschirmtexte erst nach Freigabe in den Code übernehmen. Ticket-Bezug: #411 (Punkte 1 bis 4), #393, #396. Rolle: UX/UI-Planer.

| Datei | Thema | Ticket | Entscheidung für Hannes |
|---|---|---|---|
| `393-nur-diesen-pc-waehrend-alarm.md` | „Nur diesen PC aktualisieren“ während eines Alarms | #393 | Option a, b oder beide (Empfehlung: beide) |
| `411-1-auswahl-nicht-nur-farbe.md` | Sender/Empfänger/Mitglied nicht nur über Farbe | #411 Pkt. 1, #157, #271 | Ein neues Icon (Pfeil) übernehmen? |
| `411-2-knopf-kontrast.md` | Knopffarben mit Kontrast ab 4,5 : 1 | #411 Pkt. 2 | Orange wird dunkler (Bernstein) oder bleibt mit dunkler Schrift |
| `411-3-fehlermeldungen.md` | Fehlermeldungen mit Lösungsweg | #411 Pkt. 3 | Wortlaut der Texte, Kontakt-Platzhalter füllen |
| `411-4-geraet-loeschen.md` | Gerät löschen mit Bestätigung | #411 Pkt. 4 | Wortlaut, Folgen laut Entwickler prüfen lassen |
| `396-lizenzen-link.md` | Link „Lizenzen“ im Info-Fenster | #396 | Welches Fenster (Über HälpMi oder Info zu diesem PC) |

## Gemeinsame Regeln für alle Skizzen

- Alltagssprache, Folgen zuerst, ein Satz pro Gedanke. Einheitliche Wörter wie in `docs/wissen/mockup-updates.md` (Admin-PC, Update-Dateien, Freigabe, Verteilung).
- Knopf links = ändert nichts (hat zuerst den Fokus), Knopf rechts = hat die Folge. Knöpfe nennen die Folge, nie „OK“.
- Barrierefreiheit: alles per Tastatur (Tab-Reihenfolge, Enter/Esc), Kontrast mindestens 4,5 : 1 für Text und 3 : 1 für Symbole und Rahmen, Farbe nie allein, jedes Element hat einen Screenreader-Namen (`AutomationProperties.Name`), Zustände zusätzlich über `ItemStatus`/`HelpText`.
- Nur Bausteine aus `design/`. Das einzige neue Icon steht in `411-1` und wird nach Freigabe einmalig aus Lucide in den Katalog übernommen.
- Kein Bezug zu Praxis oder Medizin: Beispiele sind Verwaltung, Büros, Empfang.
- Zeichen in den Skizzen: `[ Text ]` Knopf, `[✔]` Kontrollkästchen, `[+]` einklappbarer Bereich (zu), `▸` nur in der Senderliste „wird bearbeitet“. Ein Zeichen hat genau eine Bedeutung.
- „Hannes“ ist der Auftraggeber und entscheidet über die Freigabe; die Entscheidung geht an die Projektleitung (Frieda).
- Wörter wie `Accent`, `TextSecondary`, `ItemStatus`, `AutomationProperties.Name` sind Entwicklersprache: Farbnamen aus `design/xaml/Design.xaml` bzw. Eigenschaften, mit denen Screenreader Namen und Zustände vorlesen. Sie stehen nur zur Umsetzung da.
- Zielgruppe der Meldungen: Admin (an Admin-PCs). Wo Mitarbeiter betroffen sind, steht es dabei.
- „Liste aller Änderungen“ = die Änderungshistorie im Dashboard.
