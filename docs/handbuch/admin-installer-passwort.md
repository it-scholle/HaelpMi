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

## Windows-Warnung bei der Installation (SmartScreen)

**Kurz:** Beim Start der Installer zeigt Windows eine Warnung, weil HälpMi 1.0 noch keine Windows-Codesignatur („Authenticode“, ein digitaler Herstellerstempel) trägt. Das ist zu erwarten. Klicken Sie nur dann auf **„Weitere Informationen“ → „Trotzdem ausführen“**, wenn Sie den Installer von Ihrem Installationspartner (dem Unternehmen, das Ihnen HälpMi eingerichtet hat) auf dem vereinbarten Weg bekommen haben. Ein signierter Installer ist für eine spätere Version geplant; einen Termin gibt es noch nicht.

**Was Sie sehen:**
- Ein blaues Fenster „Der Computer wurde durch Windows geschützt“ (SmartScreen).
- Danach die Windows-Abfrage nach Administratorrechten mit dem Herausgeber „Unbekannt“. Bestätigen Sie sie mit „Ja“.
- Das betrifft Admin-Installer und User-Installer. Die Warnung erscheint vor allem bei Dateien, die per Mail oder Download auf den PC gekommen sind (Windows merkt sich die Herkunft an der Datei). Bei Dateien von einem Netzlaufwerk hängt es von den Windows-Einstellungen ab.

**Echtheit:** In 1.0 gibt es keine Prüfsumme und keine Signatur am Installer, mit der Sie die Datei selbst prüfen könnten. Verlassen Sie sich deshalb auf den Übergabeweg: Installer und Passwort bekommen Sie getrennt voneinander (siehe oben „Aufbewahren“). Kommt die Datei anders an, als mit Ihrem Installationspartner vereinbart, oder ist Ihnen der Absender nicht sicher, führen Sie sie nicht aus, sondern fragen Sie dort telefonisch nach. Wer in Ihrer Einrichtung die Warnung bestätigen darf, regeln Sie intern (Verwaltungs-IT bzw. IT-Sicherheit).

**Updates sind etwas anderes:** Updates, die Sie im Dashboard einlesen, installiert ein PC nur, wenn sie mit dem Schlüssel des Anbieters signiert sind **und** ein Admin-PC sie freigegeben hat (siehe „Updates verteilen“). Dafür gibt es keine Windows-Warnung. Das schützt die Updates, nicht den ersten Installer.

**Für die IT:**
- Softwareverteilung: Die stille Installation (siehe unten „Stille Installation“) zeigt keine Warnung. Erlaubt Ihre Richtlinie nur signierte Programme (z. B. AppLocker, WDAC oder eine Signaturpflicht im Verteilprogramm), lehnt sie die unsignierten Installer ab, solange es keine Signatur gibt. Die Datei lässt sich einzeln entsperren (Rechtsklick → Eigenschaften → „Zulassen“).
- Virenscanner: Wir empfehlen eine Ausnahme für die Ordner `C:\Program Files\HaelpMi` und `C:\Program Files\HaelpMi-Update`. Netzwerkports und Firewall-Regeln stehen in `docs/betrieb.md` (Installation und Start).
- Ob die einzelnen Programmdateien in den Ordnern signiert sind, gilt für 1.0 dasselbe: nein, sie tragen keine Windows-Codesignatur.

## Ein Hinweis zum eingebauten Administratorkonto

Wird HälpMi mit dem **eingebauten Windows-Administratorkonto** (Konto „Administrator“) benutzt, gibt es dort kein eingeschränktes Konto: Das Hintergrundprogramm
von HälpMi läuft nach einem Update und über die Autostart-Aufgabe mit erhöhten Rechten. Nutzen Sie für den Alltag besser ein normales Konto.
