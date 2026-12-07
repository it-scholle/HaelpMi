# 0011 – Kundendaten des Install-Creators in Vaultwarden

- Datum: 2026-12-07
- Status: angenommen (Vaultwarden als einziger Speicher und direkter Import vom Repo-Owner entschieden, #248; Ablageform mit dem PR)
- Entschieden von: Repo-Owner

## Kontext
Der Install-Creator speicherte Kunden, Lizenzen und die privaten Lizenz-Signaturschlüssel im Klartext
auf der Platte eines Rechners. Gebraucht wird eine verschlüsselte Ablage, auf die nur der Repo-Owner
Zugriff hat, von jedem seiner Rechner aus. Keine eigene Kryptografie, kein Nachbau des
Bitwarden-Protokolls: Zugriff nur über die offizielle Bitwarden-CLI (`bw`).

Möglichkeiten für die Ablage in einem Tresor-Eintrag:

| Form | Bewertung |
|---|---|
| Notiz | Vaultwarden begrenzt Notizen auf 10.000 Zeichen (verschlüsselt). Das reicht für etwa zehn Kunden. |
| Anhang | Keine Größengrenze, aber `bw` liest Anhänge nur aus einer Datei: Die privaten Schlüssel lägen bei jedem Speichern kurz im Klartext auf der Platte. Alter und neuer Anhang lassen sich nicht in einem Schritt austauschen. |
| Textfelder | Keine Datei nötig (Übergabe über stdin), ein Schreibvorgang für alles, der Server lehnt veraltete Stände ab. |

## Entscheidung
- Vaultwarden ist der einzige Speicher für Kunden, Lizenzen, Schlüsselpaare und Zähler. Es gibt keine
  lokale Datei, keinen Zwischenordner und keinen Cache, auch nicht verschlüsselt. Vorhandene Schlüssel
  werden von dort gelesen und weiterverwendet, neue sofort dort hinterlegt.
- Der Import liest die alten Dateien an ihrem Ort und schreibt direkt in den Tresor.
- Ein Eintrag „HälpMi InstallCreator – Kundendaten“ (sichere Notiz). Das JSON mit Schema-`Version`
  liegt in Textfeldern zu je 3.000 Zeichen. Keine verborgenen Felder, weil `bw` deren alte Werte bei
  jeder Änderung in den Passwortverlauf kopiert.
- Test- und Produktivdaten sind im JSON vollständig getrennt (`Produktiv`, `Test`).
- Konflikte: Jeder Schreibvorgang trägt eine neue `SchreibId`. Vor dem Schreiben wird neu geladen und
  verglichen, beim Schreiben prüft der Server das Änderungsdatum, danach wird zurückgelesen. Bei
  einem Konflikt lädt das Programm neu und wendet die Änderung erneut an (höchstens drei Versuche).
- Beim Bauen: erst Kunde und Schlüssel sichern, dann kompilieren, dann den Build eintragen, dann den
  Installer in den Ausgabeordner legen. Scheitert das Speichern, gibt es keinen Installer. Der
  Zwischenstand `installer/UserInstallerPayload` wird nach dem Bauen gelöscht.
- `bw` legt Anmeldung und verschlüsselte Tresor-Kopie immer in einer Datei (`data.json`) ab. Der
  Install-Creator hält deren Inhalt im Arbeitsspeicher, legt die Datei nur für die Dauer eines Befehls in
  einen eigenen Temp-Ordner und löscht ihn danach. Reste eines Absturzes löscht der
  nächste Start, sobald sie zehn Minuten alt sind (vorher könnten sie zu einem zweiten laufenden
  Install-Creator gehören). Eine
  Anmeldung in der normalen CLI bleibt unberührt.
- Lokal gemerkt werden nur die Server-Adresse und eine zufällige Gerätekennung. Ohne sie hielte
  Vaultwarden jeden Start für ein neues Gerät (Liste der Geräte, Benachrichtigung per E-Mail).
- Master-Passwort und Sitzung gehen nur als Umgebungsvariable an den einzelnen `bw`-Prozess, Daten nur
  über stdin. Einzige Ausnahme: Den 2FA-Code nimmt `bw` nur als Argument an; er gilt einmalig.
- Ohne eingestellte Adresse kann `bw` Einstellungen von bitwarden.com abrufen. `config server` und
  `status` laufen deshalb mit gesperrtem Netz (Proxy ohne Gegenstelle). Erst wenn `status` die
  eingetragene Adresse bestätigt, folgt die Anmeldung. Nur `https`
  (Ausnahme: der eigene Rechner).

- Findet sich kein Eintrag (auch nicht in Papierkorb und Archiv), fragt das Programm nach, bevor es einen
  neuen Bestand beginnt.

## Folgen
- Läuft Vaultwarden mit MySQL oder MariaDB, fasst die Spalte für die Textfelder nur 64 KiB, das sind etwa
  45.000 Zeichen JSON. Bei SQLite und PostgreSQL gibt es diese Grenze nicht. Welche Datenbank verwendet
  wird, ist noch offen (`docs/STATUS.md`).
- Ohne Verbindung zu Vaultwarden lassen sich weder Installer noch Lizenzen erstellen.
- Speichern dauert einige Sekunden, weil `bw` je Befehl neu startet.
- Vaultwarden muss gesichert werden; eine zweite Kopie der Schlüssel gibt es nicht.
- Beim Bauen lädt `dotnet publish` wie bisher NuGet-Pakete aus dem Internet. Kundendaten gehen dabei
  nicht mit; die Telemetrie der .NET-CLI ist für diese Aufrufe abgeschaltet.
