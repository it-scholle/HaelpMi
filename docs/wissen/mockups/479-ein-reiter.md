# Skizze Ticket 479: ein Reiter "Geräte / Updates"

Ersetzt den Aufbau beider Reiter aus `437-*.md`. WPF, nur Desktop (mind. 860 px, Standard 1000). Platzhaltertexte tragen `*`, alle anderen gibt es schon.

## Wer nutzt es wofür
- Verwaltungskraft mit Admin-Rolle: sieht, welche PCs eingeschaltet, verifiziert und aktuell sind; rollt eine neue Version aus.
- IT-Betreuer: liest Update-Dateien und Sicherheitsliste ein, hält an, klärt Fehler.

## Reiter und Aufbau
Name "Geräte / Updates"* (`DevicesTabItem` bleibt, `UpdatesTabItem` entfällt). Der ganze Reiter scrollt senkrecht als eine Seite, nie waagerecht.
```
[Banner: Verteilung angehalten]                          (nur dann)
[Hinweisrahmen wie bisher: Verifizieren, Sperre, Altgeräte, Sammelknopf]
[ Lizenz: Pro (10 Geräte) · 7 verfügbar · Ablauf ...          [Lizenz einspielen] ]
[ Version 1.0.7 ausrollen        [Update-Dateien einlesen] [Alle aktualisieren] ]
[ Ladebalken / Rückmeldezeile / [Fehlgeschlagene PCs ansehen]                   ]
  zuletzt aktualisiert um 11:42                       [Sicherheitsliste einlesen]
  Aktiv  Gerät           Raum / Nutzer  Version       Verifiziert (?)   Notiz   Aktionen
  (o)    HAELPMI-PC-01   Empfang (101)  v 1.0.6 [⧗]   ✓ verifiziert     [____]  [⏻][✕]
         NEU ADMIN       m.muster       [Aktualisieren]
  (o)    HAELPMI-PC-02   Büro (102)     v 1.0.7       ! nicht verifiz.  [____]  [⏻][✕]
                                                      [Verifizieren]
```

## Updatekarte: ein Hauptknopf (blau), nie doppelt
"Version X ausrollen" ist nur noch Text, der Knopf dazu heißt "Alle aktualisieren". Der Knopf in der Lizenzleiste entfällt.

| Schritt | Text | Hauptknopf | Nebenknopf |
|---|---|---|---|
| Nichts eingelesen / alles erledigt | Neues Update einlesen | Update-Dateien einlesen | – |
| Dieser PC / für alle freigeben | Version X ausrollen | Alle aktualisieren, nur wenn `ShowAllButton` | Update-Dateien einlesen |
| Läuft | Update läuft. | Verteilung anhalten | Update-Dateien einlesen |
| Von selbst angehalten | wie bisher | Anhalten für alle PCs bestätigen | Update-Dateien einlesen |
| Neu freigeben / Streit | wie bisher | Erneut freigeben / Alle aktualisieren | – |
| Abgleich | Stand wird abgeglichen … | – | – |
| Nur-Lese-Admin | Nur am Admin-PC möglich. | – | – |

- "Aktualisieren" steht nur in der Zeile des eigenen PCs (Schritt "dieser PC"), nie in der Karte.
- "Alle aktualisieren" führt wie bisher den jeweils nächsten Schritt aus (erst dieser PC, dann alle).
- "Sicherheitsliste einlesen": Standardknopf rechts über der Tabelle, nur mit Admin-Schlüssel.

## Spalten
| Überschrift | Breite | Inhalt |
|---|---|---|
| Aktiv* | 52 | Schalter Ein/Aus |
| Gerät* | * (min 170) | Zeile 1 Rechnername, Zeile 2 Abzeichen (umbrechend) |
| Raum / Nutzer* | 120 | zweizeilig, gekürzt mit Tooltip |
| Version | 130 | "v X" + Symbol 24×24; Zeile 2 "Aktualisieren" |
| Verifiziert (?) | 150 | Zeile 1 Symbol + Text; Zeile 2 Knopf, linksbündig |
| Notiz* | 100 | Textfeld |
| Aktionen* | 60 | Deinstalliert markieren, Löschen |

Summe mindestens 782 px. Kopf und Zeilen nutzen dieselben Breiten. Abzeichen unter dem Namen und Knopf unter dem Status lösen die Funde aus 476.

## Zustand hinter der Version
Tooltip ist `StateHelp`, Screenreader-Name ist `PcRowView.ScreenReader` ("Gerät, Raum, Version X, Zustand"). Kein Zustandstext in der Zeile.

| PcState | Symbol | Tooltip (Schlüssel) | Zustand im Namen |
|---|---|---|---|
| Current | keins | – | aktuell |
| NoRelease, keine Zeile, kein Stand, deinstalliert | keins | – | (nur Version) |
| Pending | Sanduhr | State.PendingHelp | ausstehend |
| Offline | Sanduhr | State.OfflineHelp | State.OfflineName |
| AlarmRunning | Sanduhr | State.AlarmHelp | State.AlarmRunningName |
| AwaitingReport | Sanduhr | State.AwaitingReportHelp | State.AwaitingReportName |
| Halted | Sanduhr | State.HaltedHelp | angehalten |
| NotConfirmed | Sanduhr | State.NotConfirmedHelp (Reitername anpassen*) | nicht verifiziert |
| Running | `Icon.RefreshCw`, dreht | State.RunningHelp | wird installiert |
| Failed | `Icon.TriangleAlert`, Knopf | State.FailedHelp + "Lösung ansehen" | Fehler |

- `RefreshCw` neu aus Lucide 0.460.0 (`design/`, Katalog). Dreht nur bei `SystemParameters.ClientAreaAnimation`, sonst statisch.
- `Hourglass` und `TriangleAlert` sind vorhanden. Katalog nachziehen, unbenutzte Verwendungen streichen. Farbe `TextPrimaryBrush`, Form trägt die Bedeutung.
- Eigener PC bei `OwnUpdateRunning`: immer Running.

## Tastatur und Screenreader
- Jedes Symbol ist ein fokussierbarer Knopf (`HilfeKnopfStyle`, 24×24). Tooltip erscheint bei Maus und Tastaturfokus; Enter/Leertaste/Klick öffnet ihn ebenfalls, Esc schließt.
- Beim Fehler öffnet Enter/Klick direkt den Dialog "Lösung ansehen" (bisheriges `SolutionButton_Click`).
- "Fehlgeschlagene PCs ansehen" aus dem Anhalte-Dialog scrollt zur ersten Fehlerzeile und fokussiert ihr Warnsymbol.
- Tab-Reihenfolge: Karten von oben nach unten, dann zeilenweise. Verschwindet der fokussierte Knopf, geht der Fokus auf die Rückmeldezeile.
- `TaskText` polite, `FeedbackText` assertive (wie bisher).

## Zustände der Seite
| Fall | Anzeige |
|---|---|
| Leer | Nur der eigene PC; Karte "Neues Update einlesen". Kein eigener Leertext. |
| Eins / viele | Gleiche Zeilen, Seite scrollt. Sortierung wie bisher (NEU, dann Name). |
| Laden | Tabelle und letzter Stand sofort, `BusyBar`, Symbole ersetzen ohne Sprung (feste Breite). |
| Aktion fehlgeschlagen | Rückmeldezeile mit vorhandenem Fehlertext und Lösungsweg. |
| Update-Dienst antwortet nicht | letzter Stand + "Angezeigt wird der Stand von {0}"; ohne Stand `Overview.ServiceNote`. |
| Gerät offline | Sanduhr mit Grund; Version ist die zuletzt gemeldete. |
| Nur-Lese-Admin | Keine Update-, Sicherheitslisten- und Verifizieren-Knöpfe; Symbole und Tooltips bleiben. |

## Elemente
`UpdatesTab` wird zur Updatekarte über der Tabelle (`TaskText`, `TaskButton`, `SecondaryTaskButton`, `BusyBar`, `FeedbackPanel`, `FailedHintButton`, `UpdatedAtText`, `StaleText`, `TrustListButton`, `BannerBorder`).
Entfallen: `PcList`, `TaskTitleText`, `PcsTitleText`, `NoDistributionText`, `UpdateAllButton`. `DevicesList` bleibt, Zeile neu: `UpdateStateButton_{DeviceId}`.
Beim Wählen des Reiters wird nur einmal gesucht; offene Dialoge (angehalten, neu freigeben, Streit) erscheinen wie bisher.
Fußzeile "Deaktivierte Geräte zählen nicht ..." bleibt.
