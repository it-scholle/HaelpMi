# Skizze Ticket 437 (Teil 1): Version und Aktualisieren

Ersetzt in `mockup-updates.md` die Ausklappfelder und die Spalte „Update“ (Vorgabe von Hannes, 19.12.2026). Skizze der frischen Planer-Instanz, Desktop-Breite; mobil nicht zutreffend (WPF-Desktop-App).

## Wer nutzt es wofür
- Verwaltungskraft: sieht, ob ihre PCs die neue Ausgabe haben, und stößt die Aktualisierung an.
- IT der Verwaltung: prüft den Stand je PC, aktualisiert einzelne PCs oder alle.
- Nur ein Admin-PC mit Admin-Schlüssel hat Knöpfe; alle anderen zeigen nur an.

## Reiter Updates
Entfallen: „Was bedeutet das?“, „Alle Schritte“, „Technische Details“. Die Spalte heißt „Version“. Aufgabe, Statuszeile, PC-Liste und Knöpfe bleiben.

## Reiter Geräte / Lizenz
```
 [Alle aktualisieren] [Lizenz einspielen]
 (o) PC-0815  Empfang   Version 1.0.1 [Aktualisieren]
 (o) PC-0922  Büro 12   Version 1.0.0
```
- Je Gerät „Version x.y.z“; unbekannt als „–“.
- „Aktualisieren“ steht am eigenen PC, solange ein Update eingelesen ist und der eigene PC älter ist (Schritt „dieser PC“); ist er aktuell, verschwindet der Knopf.
- „Alle aktualisieren“ steht oben, solange ein verifiziertes Gerät veraltet ist (Schritte „dieser PC“ und „für alle freigeben“). Ist der eigene PC noch nicht aktuell, führt der Knopf zuerst den Schritt „dieser PC“ aus, danach die Freigabe für alle. Sind alle aktuell oder läuft die Freigabe, verschwindet er.
- **Offen:** „Aktualisieren“ an fremden Geräten. Der Update-Weg kennt keine Freigabe nur für ein fremdes Gerät (die Prüfung lehnt sie ab); das braucht eine Änderung am Vertrauens- und Freigabeweg und eine Entscheidung (siehe PR).
- Ausgeblendet statt deaktiviert; Name des Knopfes „Aktualisieren <Gerätename>“.

## Aktualisierung
Beim Betreten (und Knopf ⟳): letzter Stand sofort, dann Suche bei den Geräten, nach 0,5 s Stand neu holen; Änderung der Geräteliste holt den Stand ebenfalls neu. Schlägt es fehl, bleibt der alte Stand mit „Angezeigt wird Stand von …“.

## Texte
Von Hannes: Version, Aktualisieren, Alle aktualisieren. Es gibt keine weiteren neuen Texte.

## Nicht umgesetzt (Vorschlag der Skizze, offen)
Hinweiszeilen bei laufender Verteilung/offline.
