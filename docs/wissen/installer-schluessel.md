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
Wer sie auspackt, löscht die `.p8`-Dateien gleich nach Gebrauch. Test-Installer, die direkt mit ISCC gebaut wurden,
enthalten die Dateien nicht.

Im Admin-Installer verschlüsselt `Encryption=yes` alles unter `[Files]` mit dem Passwort, aber nicht das Skript.
Schlüssel dürfen deshalb nie als `#define` oder im `[Code]` stehen.

## Beim Bauen

`Baudaten.cs` schreibt die Dateien in zwei Ordner (User, Admin) unter `%TEMP%\haelpmi-bau-…`, nur für die angemeldete
Person lesbar, und löscht sie nach dem Kompilieren. Auch der fertige User-Installer liegt bis zum Einbetten dort. ISCC bekommt nur den Ordner (`/DBaudaten=…`); Passwort und
Schlüssel stehen nie auf der Kommandozeile. Die Prüfungen in `installer/HaelpMiBaudaten.iss.inc` testet die CI mit
`ci/installer-baudaten-pruefen.ps1`.
