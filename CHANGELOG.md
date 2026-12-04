# Changelog

Alle relevanten Änderungen, für Menschen lesbar. Versionen nach SemVer.
Frühere Versionen sind in der Git-Historie beschrieben.

## [0.46.2] – unveröffentlicht
### Behoben
- Alarmfenster ließ sich in seltenen Fällen nicht schließen – behoben.
- Admin- und User-Installer brachen bei einer Erstinstallation mit „Access violation … combase.dll“ ab, wenn sie mit Inno Setup 7.1 oder neuer gebaut waren; danach fehlte `deployment.json` – behoben.
- Eine stille Installation mit `/VERYSILENT /SUPPRESSMSGBOXES` auf einem Gerät ohne Einstellungen zeigte trotzdem die Meldung „nicht unbeaufsichtigt“ und wartete auf OK; eine Softwareverteilung blieb dort hängen. Jetzt bricht der Installer ohne Meldung mit Exit-Code 1 ab und schreibt den Grund ins Setup-Log; das entsteht jetzt immer, auch ohne `/LOG` (`%TEMP%\Setup Log JJJJ-MM-TT #NNN.txt`). Die übrigen Meldungen von Installer und Deinstaller nutzen ebenfalls die unterdrückbare Variante; sie erscheinen ohnehin nur im interaktiven Lauf – behoben.
