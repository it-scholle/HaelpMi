# Skizze: Reiter „Update-Paket“ im Install-Creator

Status: Skizze des UX/UI-Planers, umgesetzt in Ticket #438. Abweichungen: Der Reiter hat ein eigenes Protokollfeld (`UpdateLogBox`, spiegelt `LogBox`), weil ein Element nicht in zwei Reitern stehen kann; Elementnamen deutsch (`VersionBox`, `AusgangsversionBox`, `UpdateTestkanalCheckBox`, `UpdatePaketButton`, `UpdatePaketErgebnisPanel`, `UpdatePaketOrdnerButton`); Nicht umgesetzt (bewusst schlicht): Enter löst nicht aus, Knopftext „Wird erstellt …“ und Beispiel-Hilfetext entfallen; Fehlertexte nutzen `WarningBrush` statt `DangerBrush`. Dateinamen im Ergebnis sind `HaelpMi-Update-<Version>.exe` und `.manifest`.

## Wer nutzt es wofür
Nur Hannes (Entwickler), am Windows-PC mit WPF-Creator, Maus oder Tastatur. Zweck: aus dem aktuellen Build ein signiertes Update-Paket plus Manifest erzeugen. Keine Mobilansicht (Desktop-Werkzeug, nicht für Kunden).

## Platzierung
Neuer dritter Reiter **„Update-Paket“** (nach „Installer erstellen“, vor „Lizenzen“). Begründung: eigener Arbeitsgang mit eigenen Eingaben; im Reiter „Installer erstellen“ stünde er neben Kundenname und Passwort, die hier nicht gelten. Gleiches Layout wie dort: links Eingaben (Spalte 420), rechts das **gemeinsame Protokoll** (`LogBox`, wird wiederverwendet, kein zweites Feld).

## Aufbau (links, in Karte `CardBackgroundBrush`, Radius 12)
```
Update-Paket                              (Überschrift, 16 pt fett)
[x] Testkanal                             TestChannelCheckBox
Version                                   (Label)
[ 0.48.67                      ]          UpdateVersionBox
   Meldung bei Fehler (Inline)            UpdateVersionError
Kleinste Ausgangsversion
[                              ]          MinFromVersionBox
   Beispiel 1.2.3 / Meldung               MinFromVersionError
[ Update-Paket erstellen ]  (Accent)      BuildUpdatePackageButton
-- nach Erfolg --
[Karte SuccessLight]  UpdatePackageResultPanel
 Update-Paket erstellt
 HaelpMi-Update-0.48.68.exe               UpdatePackageFileText
 HaelpMi-Update-0.48.68.manifest.json     UpdateManifestFileText
 [ Ordner anzeigen ]                      UpdateShowFolderButton
```
Rechts: `Protokoll` + `LogBox` unverändert. Fehlermeldung bei Fehlschlag steht links in `UpdatePackageErrorText` (Karte mit TriangleAlert-Icon) und zusätzlich im Protokoll.

## Eingaben und Prüfung
- **Version:** beim Öffnen des Reiters aus `Directory.Build.props` vorbelegt, bearbeitbar. Muster `HAUPT.NEBEN.FIX` (nur Ziffern). Kann der Wert nicht gelesen werden, bleibt das Feld leer und ist Pflicht.
- **Kleinste Ausgangsversion:** Pflicht, gleiches Muster, nicht vorbelegt. Darf nicht größer als die Version sein.
- **Testkanal:** Checkbox, Standard wie „Test-Installer“ (`IsChecked="True"`, bewusst: Test ist der sichere Standardfall).
- Prüfung beim Verlassen des Feldes und beim Klick. Bei Fehler: Text unter dem Feld mit Warn-Icon (nicht nur rote Rahmenfarbe), Fokus springt ins erste fehlerhafte Feld, Knopf bleibt klickbar (löst die Prüfung aus), Start erst bei gültigen Werten.

## Zustände
| Zustand | Darstellung |
|---|---|
| Leer/vorbelegt | Version gefüllt, Ausgangsversion leer, Ergebnisfeld und Fehlerfeld ausgeblendet. |
| Läuft | Felder, Checkbox, Knopf `IsEnabled=False`; Knopftext „Wird erstellt …“; Schritte im Protokoll (Tresor, signieren, schreiben); Hinweis `UpdateBusyText` mit `AutomationProperties.LiveSetting="Polite"`. Reiter bleiben bedienbar, Reiterwechsel bricht nichts ab. |
| Erfolg | Ergebnisfeld sichtbar (bleibt bis zum nächsten Lauf), Felder wieder frei, Fokus auf „Ordner anzeigen“. |
| Fehler | Fehlerkarte mit Ursache und Lösungsweg (siehe Texte), Felder wieder frei, Eingaben bleiben erhalten. |
| Ungültige Eingabe | Inline am Feld (s. o.). |
| Offline/Tresor gesperrt | Wie Fehler (Tresor-Meldung). Kein eigener Modus. |

## UI-Texte (P = Platzhalter, nicht aus der Anforderung)
| Element | Text |
|---|---|
| Reiter | Update-Paket |
| `TestChannelCheckBox` | Testkanal |
| Label | Version |
| Label | Kleinste Ausgangsversion |
| `BuildUpdatePackageButton` | Update-Paket erstellen |
| `UpdateShowFolderButton` | Ordner anzeigen |
| Ergebnis-Titel | Update-Paket erstellt (P) |
| Überschrift (P) | Update-Paket |
| Läuft (P) | Wird erstellt … |
| Version ungültig (P) | Bitte im Format 1.2.3 eingeben. |
| Ausgangsversion leer (P) | Bitte die kleinste Ausgangsversion eintragen, z. B. 1.0.0. |
| Ausgangsversion zu groß (P) | Darf nicht größer als die Version sein. |
| Fehler Schlüssel (P) | Der Update-Schlüssel fehlt im Tresor. Bitte in Vaultwarden den Eintrag für den Update-Schlüssel anlegen und erneut erstellen. |
| Fehler Tresor gesperrt (P) | Der Tresor ist nicht angemeldet. Bitte den Creator neu starten und anmelden. |
| Fehler allgemein (P) | Das Paket konnte nicht erstellt werden: {Ursache}. Details stehen im Protokoll. |
| Ordner fehlt (P) | Der Ordner wurde nicht gefunden. Bitte das Paket neu erstellen. |

Beispiel-Beschriftung „Beispiel 1.2.3“ ist als `TextSecondaryBrush`-Hilfetext unter dem Feld nur, solange kein Fehler angezeigt wird (P). Dateinamen im Ergebnis sind Platzhalter-Muster, das echte Namensschema liefert die Umsetzung.

## Bedienung und Barrierefreiheit
- Tab-Reihenfolge: Testkanal, Version, Ausgangsversion, Erstellen, (Ordner anzeigen). Enter in einem Feld löst Erstellen aus.
- `AutomationProperties.Name` an allen Eingaben und Knöpfen (= sichtbarer Text, bei Feldern zusätzlich „Pflichtfeld“ bei Ausgangsversion); Fehlertexte per `LiveSetting="Assertive"`, damit Screenreader sie ansagen.
- Kontrast nur über Design-Ressourcen (`TextPrimaryBrush`, `TextSecondaryBrush`, `DangerBrush`, `SuccessLightBrush`); Fehler und Erfolg zusätzlich mit Icon und Text (Check, TriangleAlert aus `design/xaml/Design.xaml`), nie nur Farbe.
- „Ordner anzeigen“: kein Icon nötig. Bei Bedarf Katalog-Lücke melden (kein Ordner-Icon vorhanden), nichts neu erfinden.
- Kein Passwort, kein Schlüssel wird angezeigt oder kopierbar gemacht.

## Fenstergrößen
- **Klein (MinWidth 720):** linke Spalte 420 würde das Protokoll auf unter 250 px drücken; deshalb linke Spalte `MinWidth=320`, bei schmalem Fenster scrollt die linke Spalte (`ScrollViewer` wie im ersten Reiter), das Protokoll behält `*`.
- **Groß:** Eingaben bleiben bei 420 px, das Protokoll nimmt den Rest und die volle Höhe. Kein Strecken der Felder.

## Abgleich mit AGENTS.md
Nur Design-System-Bausteine (`AccentButtonStyle`, Karte, Brushes); keine neuen Icons/Farben; Aktion gibt Rückmeldung (Zustand „Läuft“, Ergebnis, Fehler); keine gefährliche Aktion, daher keine Bestätigung (das Erstellen ändert nur Dateien im Ausgabeordner). Fehlertexte nennen den Lösungsweg. Nutzergruppen-Tester: eine Gruppe (Entwickler), Test mit frischer Instanz vor Abnahme.
