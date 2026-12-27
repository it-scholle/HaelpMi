---
id: admin-migration-1-0
titel: Von 0.46.1 auf 1.0 umstellen
kapitel: Installation
reihenfolge: 10
zielgruppe: admin
ab_version: 1.0.0
schlagworte: [migration, umstellen, 0.46.1, update von hand, reihenfolge, rückweg]
siehe_auch: [admin-installer-passwort, admin-pcs-zulassen, admin-updates]
---

# Von 0.46.1 auf 1.0 umstellen

Die Umstellung auf 1.0 müssen Sie **einmal an jedem PC von Hand** machen. Danach genügt es, ein Update an einem Admin-PC einzulesen
(siehe „Updates verteilen“); die anderen PCs holen es sich selbst. Der Alarm funktioniert während der Umstellung in allen Richtungen
unverändert, auch zwischen PCs mit alter und neuer Version.

## Vorher

- Sie brauchen den **Admin-Installer 1.0** und sein **Passwort**. Beides bekommen Sie getrennt von Ihrem Installationspartner (siehe „Admin-Installer mit Passwort“).
- Sichern Sie auf dem ersten Admin-PC den Ordner `C:\ProgramData\HaelpMi` (Kopie an einen anderen Ort). Er enthält Geräte-ID, Lizenz und Einstellungen.
- HälpMi 1.0 wird immer nach `C:\Program Files\HaelpMi` installiert. Liegt HälpMi bei Ihnen woanders, bricht der Installer mit einer Anleitung ab.

## Reihenfolge

1. **Admin-PC zuerst.** Starten Sie den Admin-Installer 1.0 über die vorhandene Installation und geben Sie das Passwort ein. Geräte-ID, Lizenz und
   Einstellungen bleiben erhalten. Bestätigen Sie auf der Seite „Zugang zum Dashboard“ das Windows-Konto, das HälpMi verwalten darf.
2. **Dashboard öffnen.** Prüfen Sie Gruppen, Alarmarten, Zuordnungen und Geräte. Eine Rückfrage dazu gibt es nicht: Beim ersten Speichern unterschreibt
   Ihr Admin-PC die vorhandenen Einstellungen still und vermerkt das im Reiter „Änderungen“. Unter 0.46.1 war nichts davor geschützt, verändert zu werden;
   sehen Sie deshalb vor dem ersten Speichern genau hin und fragen Sie im Zweifel Ihre IT.
3. **Weitere Admin-PCs** mit demselben Admin-Installer, dann alle anderen PCs mit dem **User-Installer**. Den User-Installer exportieren Sie im Dashboard.
4. **PCs verifizieren.** Neue Geräte stehen im Dashboard unter „Geräte / Updates“ als „noch nicht verifiziert“ (siehe „PCs verifizieren und sperren“). Der Alarm funktioniert auch ohne Verifizieren.

Aktualisieren Sie die **Admin-PCs vor den anderen**: Einstellungen, die ein PC mit 0.46.1 sendet, nimmt ein PC mit 1.0 nicht mehr an. PCs mit 0.46.1 bekommen die Einstellungen eines Admin-PCs mit 1.0 weiterhin in der alten Form, sofern sie hineinpassen (Deaktivierungen schickt das Dashboard zusätzlich auf dem alten Weg); ist die Einstellung dafür zu groß, warnt das Dashboard.

## Windows-Warnung bei der Installation (SmartScreen)

HälpMi 1.0 hat noch keine Windows-Codesignatur („Authenticode“); ein Zertifikat kommt später. Windows kennt den Herausgeber der Installer daher nicht. Das ist erwartet.
Programm-Updates sind davon unabhängig durch den Schlüssel des Anbieters und die Freigabe eines Admins geschützt.

- Bei der Installation kann die Meldung „Der Computer wurde durch Windows geschützt“ erscheinen, die Windows-Abfrage nennt den Herausgeber „Unbekannt“. Weg: **„Weitere Informationen“** → **„Trotzdem ausführen“**, dann die Abfrage mit „Ja“ bestätigen. Das gilt für jeden PC, auch bei der Umstellung von Hand.
- Nur Installer vom Installationspartner auf dem vereinbarten Weg verwenden, das Passwort getrennt davon. Eine Prüfsumme zum Vergleich gibt es in 1.0 nicht; bei Zweifel zur Herkunft beim Installationspartner nachfragen.
- Ausführlich: „Admin-Installer mit Passwort“, Abschnitt „Windows-Warnung bei der Installation (SmartScreen)“. Wer per Softwareverteilung installiert, muss unsignierte Installer verifizieren.
- Virenscanner: Für `C:\Program Files\HaelpMi` und `C:\Program Files\HaelpMi-Update` empfehlen wir eine Ausnahme.
- Ein signierter Installer ist für eine spätere Version geplant.

## Was sich ändert

| | 0.46.1 | 1.0 |
|---|---|---|
| Einstellungen | jeder PC im Netz konnte sie senden | nur ein Admin-PC mit Passwort-Installer kann sie signieren; jeder PC prüft sie |
| Admin-PC | wird, wer sich so meldet | wird, wer den Admin-Installer mit Passwort ausführt und als Konto bestätigt ist |
| Installationsordner | frei wählbar | fest `C:\Program Files\HaelpMi` |
| Updates | an jedem PC von Hand | ab dem ersten 1.0-Stand über das Dashboard |
| Neues Hintergrundprogramm | – | Windows-Dienst „HaelpMiUpdateService“ (läuft als SYSTEM, spricht nie ins Netz) |
| Alarme, Rückmeldungen | ungeprüft | **unverändert ungeprüft**, siehe „Bekannte Einschränkungen“ in den Versionshinweisen |

## Rückweg auf 0.46.1

Es gibt keinen direkten Weg zurück: Deinstallieren (Frage nach dem Entfernen der Einstellungen mit „Nein“ beantworten), den alten Installer
ausführen und Gruppen, Alarm-Profile und Lizenz im Dashboard mit Ihrer Sicherung vergleichen; Abweichungen stellen Sie im Dashboard von Hand richtig. Kopieren Sie die alte
`shared-config.json` **nicht** zurück: Sie trägt eine ältere Versionsnummer, die anderen PCs würden sie und spätere Änderungen ohne Meldung ignorieren. Muss ein Admin-PC zurück, müssen alle PCs zurück, die Admin-PCs zuerst. Bei einer stillen Deinstallation gehen die Einstellungen immer verloren.
