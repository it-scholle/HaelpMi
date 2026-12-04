# Changelog

Alle relevanten Änderungen, für Menschen lesbar. Versionen nach SemVer.
Frühere Versionen sind in der Git-Historie beschrieben.

## [0.46.2] – unveröffentlicht
### Behoben
- Alarmfenster ließ sich in seltenen Fällen nicht schließen – behoben.
- Admin- und User-Installer brachen bei einer Erstinstallation mit „Access violation … combase.dll“ ab, wenn sie mit Inno Setup 7.1 oder neuer gebaut waren; danach fehlte `deployment.json` – behoben.
