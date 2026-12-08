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

1. `[Code]` packt Vertrauensliste und Beitrittsschlüssel nach `{tmp}` und startet
   `HaelpMi.Agent.exe --ausweise-einrichten="{tmp}" [--konto=<SID>]` mit den Rechten des Installers.
2. Der Agent (`Ausweisbefehle.cs`) prüft die Rechte des Programmordners (kann ein normaler Nutzer dort schreiben, bricht er ab),
   liest die Beitrittsschlüssel und löscht die `.p8`-Dateien sofort.
3. `Ausweiseinrichtung` legt die Schlüssel an (P-256, Windows-Schlüsselspeicher der Maschine, nicht exportierbar), stellt die Ausweise
   für die Geräte-ID aus und schreibt `ausweise.json` und `vertrauensliste.bin` in den Programmordner.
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
