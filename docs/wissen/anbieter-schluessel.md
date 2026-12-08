# Anbieterschlüssel: Update und Reserve

Zwei Ed25519-Schlüsselpaare signieren Update-Manifeste (Plan Abschnitt A). Die öffentlichen Teile sind im Programm eingebaut, die
geheimen verlässt nie den Anbieter. Sie sind getrennt vom Lizenzschlüssel (`docs/entscheidungen/0006`).

| Schlüssel | Geheimer Teil | Gebrauch |
|---|---|---|
| Update | Vaultwarden, eigene Notiz | jede Version, im Install-Creator |
| Reserve | **nur offline**, getrennt von Vaultwarden | nur im Notfall (Update-Schlüssel verloren oder gestohlen), mit `HaelpMi.UpdateSigner` |

## Stand

Im Repo stehen **Platzhalter** (`src/HaelpMi.Core/Updates/EingebauteAnbieterSchluessel.cs`, `IstPlatzhalter = true`). Ihre geheimen
Teile wurden beim Erzeugen verworfen; es lässt sich nichts damit signieren. Echte Schlüssel erzeugt und legt der Repo-Owner ab.
Bis dahin bricht jeder Build mit `-p:HaelpMiRelease=true` ab, und der Install-Creator setzt das für jeden Kunden-Installer.

## Einmal einrichten

1. Auf einem vertrauenswürdigen Rechner zwei Paare erzeugen (Dateien nie ins Repo; Namen wie `*-privat.txt` stehen in `.gitignore`):
   ```powershell
   dotnet run --project src\HaelpMi.UpdateSigner -- genkey update-privat.txt update-oeffentlich.txt
   dotnet run --project src\HaelpMi.UpdateSigner -- genkey reserve-privat.txt reserve-oeffentlich.txt
   ```
2. **Update-Schlüssel** in Vaultwarden als sichere Notiz „HälpMi InstallCreator – Update-Schlüssel“ mit zwei versteckten Feldern:
   `privat` (Inhalt von `update-privat.txt`) und `oeffentlich` (Inhalt von `update-oeffentlich.txt`). Danach `update-privat.txt` sicher löschen.
3. **Reserveschlüssel** offline sichern (zwei verschlüsselte Datenträger an getrennten Orten, nicht Vaultwarden), `reserve-privat.txt`
   danach vom Rechner löschen.
4. Die beiden **öffentlichen** Werte in `EingebauteAnbieterSchluessel.cs` eintragen (`Update`, `Reserve`) und `IstPlatzhalter = false`
   setzen. Die Kennungen (`Kennung:` bei `genkey`) im PR vermerken.
5. Test: ein Probepaket signieren und mit `UpdateSigner check` prüfen.

## Wiederherstellung des Reserveschlüssels üben

Das Ticket (#322) verlangt, dass die Wiederherstellung geübt ist. Vor dem ersten Release, danach einmal im Jahr:

1. Reserveschlüssel vom Offline-Datenträger auf einen Rechner ohne Netz kopieren.
2. Ein Probepaket (beliebige Datei namens `HaelpMi-Update-9.9.9.exe`) mit dem Reserveschlüssel signieren:
   `UpdateSigner sign … 0.0.1 test reserve-privat.txt`.
3. Mit `UpdateSigner check … reserve-oeffentlich.txt` prüfen und im Test-Build die Prüfung des Programms bestehen lassen.
4. Schlüsseldatei auf dem Rechner löschen, Datum und Ergebnis hier unten eintragen.

Übungen: noch keine (offen bis die echten Schlüssel existieren).

## Schlüsselwechsel (Brückenversion)

Verlust oder Diebstahl: Plan Abschnitt A „Schlüsselverlust und Wechsel“. Das Manifest trägt eine Liste von Signaturen; ein PC, der
den neuen Schlüssel nicht kennt, nimmt ein mit dem Reserveschlüssel signiertes Zwischen-Update an. Das Zwischen-Update bringt die neuen
öffentlichen Schlüssel mit. Danach folgen Manifeste mit dem neuen Schlüssel. `kleinsteAusgangsversion` zwingt ältere PCs zuerst über die
Brückenversion.
