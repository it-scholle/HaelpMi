# Schlüssel in den Installern

Was der Install-Creator erzeugt, wo es liegt und was die Installation vorfindet. Formate der Zertifikate und der
Vertrauensliste: `vertrauenskern.md`.

## Wo was liegt

| Geheimnis | Tresor | User-Installer | Admin-Installer |
|---|---|---|---|
| Kundenwurzel (geheimer Teil) | ja | nie | nie |
| Lizenzschlüssel (geheimer Teil) | ja | nie | nie |
| Beitrittsschlüssel User | ja | ja | ja |
| Beitrittsschlüssel Admin | ja | nie | ja |
| Passwort des Admin-Installers | nein | – | – |

Der Admin-Installer enthält beide Beitrittsschlüssel, weil auch ein Admin-PC einen Geräteausweis der Rolle User braucht.
Das Passwort entsteht bei jedem Build neu, wird einmal angezeigt und nirgends gespeichert. Geht es verloren, wird neu gebaut.

Der User-Installer hat kein Passwort. Wer die Datei besitzt, kann den Beitrittsschlüssel User auslesen und damit Geräte
der Rolle User anmelden, aber keine Konfiguration signieren.

## Dateien

| Datei | Inhalt |
|---|---|
| `kundenwurzel.cer` | Zertifikat der Kundenwurzel (DER) |
| `vertrauensliste.bin` | signierter Umschlag der Art 5 |
| `beitritt-user.cer`, `beitritt-admin.cer` | Zertifikat der Zwischenstelle (DER) |
| `beitritt-user.p8`, `beitritt-admin.p8` | geheimer Schlüssel dazu (PKCS#8, DER, unverschlüsselt) |

Sie stehen mit `Flags: dontcopy` unter `[Files]` und werden nicht installiert. `[Code]` holt sie mit
`ExtractTemporaryFile('beitritt-user.p8')` nach `{tmp}`. Im Admin-Installer geht das erst nach Eingabe des Passworts.
Wer sie auspackt, löscht die `.p8`-Dateien gleich nach Gebrauch (siehe „Bei der Installation“). Test-Installer, die direkt mit ISCC gebaut wurden,
enthalten die Dateien nicht.

Im Admin-Installer verschlüsselt `Encryption=yes` alles unter `[Files]` mit dem Passwort, aber nicht das Skript.
Schlüssel dürfen deshalb nie als `#define` oder im `[Code]` stehen.

## Beim Bauen

`Baudaten.cs` schreibt die Dateien in zwei Ordner (User, Admin) unter `%TEMP%\haelpmi-bau-…`, nur für die angemeldete
Person lesbar, und löscht sie nach dem Kompilieren. Auch der fertige User-Installer liegt bis zum Einbetten dort. ISCC bekommt nur den Ordner (`/DBaudaten=…`); Passwort und
Schlüssel stehen nie auf der Kommandozeile. Die Prüfungen in `installer/HaelpMiBaudaten.iss.inc` testet die CI mit
`ci/installer-baudaten-pruefen.ps1`.

## Bei der Installation

Ablauf in `installer/HaelpMiAusweise.iss.inc`, nach dem Kopieren und vor dem ersten Start eines HälpMi-Programms:

1. Vor dem Kopieren prüft `[Code]` einen vorhandenen Programmordner. Können normale Nutzer dort schreiben oder scheitert die Prüfung, bricht die Installation ab:
   Dort könnten fremde DLLs liegen. Nach dem Kopieren setzt `icacls` Besitzer und Rechte auf den Standard.
2. `[Code]` packt Vertrauensliste und Beitrittsschlüssel nach `{tmp}` und startet
   `HaelpMi.Agent.exe --ausweise-einrichten="{tmp}" [--konto=<SID>]` mit den Rechten des Installers.
3. Der Agent (`Ausweisbefehle.cs`, `Ausweiseinrichtung`) löscht zuerst den Admin-Schlüssel (User-PC) oder setzt seine Rechte auf das bestätigte
   Konto (Admin-PC). Kein späterer Fehler, auch keine beschädigte `settings.json`, lässt die bisherige Person berechtigt. Dann liest er die
   Beitrittsschlüssel, löscht die `.p8`-Dateien, prüft den Programmordner noch einmal, legt den Geräteschlüssel an, stellt die Ausweise
   für die Geräte-ID aus und schreibt `ausweise.json` und `vertrauensliste.bin` in den Programmordner.
   Schlüssel: P-256, Windows-Schlüsselspeicher der Maschine, nicht exportierbar.
4. `[Code]` löscht die `.p8`-Dateien noch einmal, falls der Agent nicht so weit kam.

| Schlüssel | Zugriff |
|---|---|
| `HaelpMi.Geraeteschluessel` | SYSTEM und Administratoren voll, angemeldete Personen nur nutzen |
| `HaelpMi.Adminschluessel` | SYSTEM und Administratoren voll, das bestätigte Konto nur nutzen |

| Fall | Schlüssel | Ausweise |
|---|---|---|
| Reparatur, Update | bleiben | bleiben, solange sie gültig sind, sonst neu für denselben Schlüssel |
| Anderes Konto bestätigt | bleiben, Rechte wechseln | bleiben |
| User-Installer über Admin-Installation | Admin-Schlüssel gelöscht | Admin-Ausweis gelöscht |
| Deinstallation, Daten behalten | bleiben | gelöscht, die nächste Installation stellt neue aus |
| Deinstallation mit Daten (still immer) | gelöscht | gelöscht |

Ein Fehler bricht die Installation nicht ab, weil Alarme nicht an den Ausweisen hängen; der Installer zeigt den Grund und endet mit
Exit-Code 20. Der laufende Agent prüft Schlüssel und Ausweis beim Start nur (`Eigenpruefung`) und legt nie selbst Schlüssel
an: Ein fehlendes Recht sieht in Windows genauso aus wie ein fehlender Schlüssel.

Der Deinstallations-Code liegt in `installer/HaelpMiDeinstallation.iss.inc`. Jeder Installer, der über eine vorhandene Installation
läuft, muss ihn einbinden, sonst bleiben Schlüssel und Datenordner zurück.

`ci/installer-lebenszyklus.ps1` prüft den ganzen Ablauf in der CI mit echten Installern und Wegwerfschlüsseln
(`ci/testschluessel-erzeugen.ps1`).

## Bekannte Grenzen

- Auf Admin-PCs liegt `HaelpMi-User-Setup.exe` zum Weitergeben im Programmordner, für alle Nutzer des PCs lesbar. Damit liegt dort auch der
  Beitrittsschlüssel User (nie der für Admins). Das nimmt der Plan hin: Wer den User-Installer hat, kann Geräte der Rolle User
  anmelden. Der Wechsel zu einem User-PC entfernt die Datei.
- Gegen untergeschobene Umleitungen in Ordnern normaler Nutzer schützt `RedirectionGuard` (Inno Setup ab 6.7). Windows unterstützt das
  nur auf Windows 11 und Windows 10 22H2, ältere Stände sind nicht geschützt.
