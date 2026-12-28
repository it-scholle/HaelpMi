# 0011 – Kundendaten des Install-Creators in Vaultwarden

- Datum: 2026-12-07
- Status: angenommen (Vaultwarden als einziger Speicher und direkter Import vom Repo-Owner entschieden, #248; Ablageform mit dem PR); kurzlebige Dateien beim Bauen ergänzt durch 0012 (2026-12-07)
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
| Textfelder | Keine Datei nötig, aber alle Felder liegen in einer Datenbankspalte. Bei MySQL und MariaDB fasst sie 64 KiB, das sind etwa 45.000 Zeichen JSON. Welche Datenbank verwendet wird, ist nicht bekannt. |
| Anhang | Liegt im Dateispeicher von Vaultwarden, unabhängig von der Datenbank (bis 525 MB je Datei). `bw` liest Anhänge aber nur aus einer Datei, und alter und neuer Anhang lassen sich nicht in einem Schritt austauschen. |

## Entscheidung
- Vaultwarden ist der einzige Speicher für Kunden, Lizenzen, Schlüsselpaare und Zähler. Es gibt keine
  lokale Datei, keinen Zwischenordner und keinen Cache, auch nicht verschlüsselt. Vorhandene Schlüssel
  werden von dort gelesen und weiterverwendet, neue sofort dort hinterlegt.
- Der Import liest die alten Dateien an ihrem Ort und schreibt direkt in den Tresor.
- Ein Eintrag „HälpMi InstallCreator – Kundendaten“ (sichere Notiz). Das JSON mit Schema-`Version`
  liegt als Anhang `kundendaten-<SchreibId>` daran. Der Eintrag selbst enthält nur kurze Textfelder: den
  gültigen Stand (`SchreibId`) und den Schlüssel des Anhangs, dazu beides für den Vorgänger. Keine verborgenen Felder, weil `bw`
  deren alte Werte bei jeder Änderung in den Passwortverlauf kopiert.
- Der Anhang ist schon verschlüsselt, bevor `bw` ihn zu sehen bekommt (AES-256-GCM aus .NET, neuer
  Zufallsschlüssel je Speichern). So liegt auch während des Hochladens nichts im Klartext auf der Platte.
  `bw` verschlüsselt ihn zusätzlich wie jeden Anhang. Das ist kein eigenes Verfahren: Nur der
  Standardbaustein von .NET wird aufgerufen, und der Schlüssel liegt ausschließlich im Tresor.
- Speichern in drei Schritten: neuen Anhang hochladen, ihn herunterladen und vergleichen, dann den Eintrag
  auf ihn umstellen. Gültig wird der neue Stand erst mit dem letzten Schritt. Bricht es vorher ab oder kam der
  Anhang beschädigt an, gilt unverändert der alte.
- Der unmittelbare Vorgänger bleibt samt Schlüssel erhalten, ältere Anhänge werden gelöscht. So bleibt ein
  Rückweg, wenn der gültige Anhang verloren geht oder Datenbank und Anhänge zu leicht verschiedenen Zeitpunkten
  gesichert wurden. Der Rückgriff geschieht nur von Hand (Handbuch), nie still durch das Programm.
- Test- und Produktivdaten sind im JSON vollständig getrennt (`Produktiv`, `Test`).
- Konflikte: Jeder Schreibvorgang trägt eine neue `SchreibId`. Vor und nach dem Hochladen wird neu geladen
  und verglichen, beim Umstellen des Eintrags prüft der Server das Änderungsdatum (Vaultwarden mit knapp zwei
  Sekunden Spielraum), danach wird der Stand noch einmal gelesen. Bei
  einem Konflikt lädt das Programm neu und wendet die Änderung erneut an (höchstens drei Versuche).
- Beim Bauen: erst Kunde und Schlüssel sichern, dann kompilieren, dann den Build eintragen, dann den
  Installer in den Ausgabeordner legen. Scheitert das Speichern, gibt es keinen Installer. Der
  Zwischenstand wird nach dem Bauen gelöscht (Ablage: `docs/wissen/installer-schluessel.md`).
- `bw` legt Anmeldung und verschlüsselte Tresor-Kopie immer in einer Datei (`data.json`) ab. Der
  Install-Creator hält deren Inhalt im Arbeitsspeicher, legt die Datei nur für die Dauer eines Befehls in
  einen eigenen Temp-Ordner und löscht ihn danach. Reste eines Absturzes löscht der
  nächste Start, sobald sie zehn Minuten alt sind (vorher könnten sie zu einem zweiten laufenden
  Install-Creator gehören). Eine
  Anmeldung in der normalen CLI bleibt unberührt.
- Lokal gemerkt werden nur die Server-Adresse und eine zufällige Gerätekennung. Ohne sie hielte
  Vaultwarden jeden Start für ein neues Gerät (Liste der Geräte, Benachrichtigung per E-Mail).
- Master-Passwort und Sitzung gehen nur als Umgebungsvariable an den einzelnen `bw`-Prozess, der Eintrag nur
  über stdin, die Kundendaten nur als verschlüsselte Datei im selben kurzlebigen Temp-Ordner. Einzige Ausnahme: Den 2FA-Code nimmt `bw` nur als Argument an; er gilt einmalig.
- Ohne eingestellte Adresse kann `bw` Einstellungen von bitwarden.com abrufen. `config server` und
  `status` laufen deshalb mit gesperrtem Netz (Proxy ohne Gegenstelle). Erst wenn `status` die
  eingetragene Adresse bestätigt, folgt die Anmeldung. Nur `https`
  (Ausnahme: der eigene Rechner).

- Findet sich kein Eintrag (auch nicht in Papierkorb und Archiv), fragt das Programm nach, bevor es einen
  neuen Bestand beginnt.

## Folgen
- Die Größe hängt nicht mehr von der Datenbank ab. Grenzen setzen nur noch der Server
  (`USER_ATTACHMENT_LIMIT`, standardmäßig aus) und ein vorgeschalteter Proxy (z. B. `client_max_body_size`
  bei nginx, ohne Einstellung 1 MB).
- **Eine Sicherung von Vaultwarden muss den Ordner `attachments` enthalten.** Die Datenbank allein genügt nicht.
- Anhänge lädt `bw` von der Adresse, die Vaultwarden nennt (Einstellung `DOMAIN`). Liegen die Anhänge in einem
  externen Speicher (S3), ist das dessen Adresse; übertragen werden auch dorthin nur verschlüsselte Daten.
- Der Ablauf wird in der CI mit der echten `bw`-CLI gegen einen Wegwerf-Vaultwarden geprüft, je einmal mit SQLite
  und MariaDB (`tests/HaelpMi.InstallCreator.Vaultwarden.Tests`).
- Ohne Verbindung zu Vaultwarden lassen sich weder Installer noch Lizenzen erstellen.
- Speichern dauert etwa 10 bis 20 Sekunden, weil `bw` je Befehl neu startet.
- Vaultwarden muss gesichert werden; eine zweite Kopie der Schlüssel gibt es nicht.
- Beim Bauen lädt `dotnet publish` wie bisher NuGet-Pakete aus dem Internet. Kundendaten gehen dabei
  nicht mit; die Telemetrie der .NET-CLI ist für diese Aufrufe abgeschaltet.
