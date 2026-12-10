---
id: admin-installer-passwort
titel: Admin-Installer mit Passwort
kapitel: Installation
reihenfolge: 20
zielgruppe: admin
ab_version: 1.0.0
schlagworte: [admin-installer, passwort, windows-konto, zugang zum dashboard, weiterer admin-pc, stille installation]
siehe_auch: [admin-migration-1-0, admin-schluesselverlust]
---

# Admin-Installer mit Passwort

Ein PC wird zum Admin-PC, indem Sie auf ihm den **Admin-Installer** ausführen. Die Datei ist verschlüsselt; ohne das **Passwort** lässt sie sich nicht öffnen.
Wer die Datei und das Passwort hat, kann einen PC zum Admin-PC machen. Behandeln Sie beides wie einen Schlüssel zu Ihren Einstellungen.

## Aufbewahren

- Datei und Passwort immer **auf getrenntem Weg** weitergeben und aufbewahren (zum Beispiel Datei im Netz, Passwort im Passwort-Manager).
- Das Passwort ist zufällig, wird beim Erstellen einmal angezeigt und von HälpMi nirgends gespeichert. Ist es verloren, erstellt Ihr Installationspartner einen neuen Admin-Installer.
- Legen Sie die Datei nicht auf eine öffentlich zugängliche Ablage. Sie enthält den User-Installer; wer ihn hat, kann einen weiteren User-PC anmelden. Der PC erscheint im Dashboard als „noch nicht zugelassen“ und lässt sich sperren.

## Installieren

1. Admin-Installer starten, Passwort eingeben.
2. Auf der Seite **„Zugang zum Dashboard“** steht ein Windows-Konto (Domäne\Name). Vorgeschlagen wird die Person, die gerade am PC angemeldet ist, auch wenn eine IT-Kraft mit ihrem eigenen Administratorkonto die Windows-Abfrage bestätigt hat.
   Prüfen Sie das Konto und ändern Sie es bei Bedarf, zum Beispiel in `FIRMA\max.muster`. **Nur dieses Konto** kann auf dem PC das Dashboard öffnen und Änderungen freigeben.
3. Nach der Installation hat der PC einen eigenen Schlüssel und einen Ausweis als Admin-PC. Diese Schlüssel lassen sich nicht kopieren.

Das Konto später wechseln: Admin-Installer erneut ausführen und das Konto ändern.

## Weitere Admin-PCs

Mit demselben Admin-Installer und Passwort auf dem nächsten PC. Der neue Admin-PC übernimmt Einstellungen und den Stand der Updates von den anderen Admin-PCs.
Ein PC kann sich nicht selbst zulassen oder sperren.

## Stille Installation (Softwareverteilung)

```
<Admin-Installer>.exe /VERYSILENT /SUPPRESSMSGBOXES /PASSWORTDATEI=<Pfad zur Passwortdatei> /KONTO=Domäne\Name
```

- Ohne `/KONTO` bleibt das bisherige Konto; gibt es keines, gilt die Person der laufenden Sitzung. Beim ersten Update von vor 1.0 ist nur ein Name ohne Domäne bekannt: Geben Sie `/KONTO` dann immer an.
- Die Passwortdatei enthält in der ersten Zeile das Passwort und soll nur das ausführende Konto lesen dürfen. Löschen Sie sie nach dem Lauf. Das Passwort nicht mit `/PASSWORD=` übergeben: Inno Setup schreibt die Kommandozeile ins Setup-Log, dort stünde das Passwort im Klartext. Haben Sie das früher getan, löschen Sie die alten Logs (`%TEMP%\Setup Log*.txt` und Ihre `/LOG`-Dateien).
- Exit-Code 20 bedeutet: HälpMi ist installiert, aber Schlüssel oder Ausweise fehlen. Der Grund steht im Setup-Log; meist hilft ein erneuter Lauf.

## Ein Hinweis zum eingebauten Administratorkonto

Wird HälpMi mit dem **eingebauten Windows-Administratorkonto** (Konto „Administrator“) benutzt, gibt es dort kein eingeschränktes Konto: Das Hintergrundprogramm
von HälpMi läuft nach einem Update und über die Autostart-Aufgabe mit erhöhten Rechten. Nutzen Sie für den Alltag besser ein normales Konto.
