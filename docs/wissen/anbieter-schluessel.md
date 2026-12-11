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

Reihenfolge: erzeugen → sichern → erst dann löschen → öffentliche Werte eintragen → prüfen. Den ersten Teil führt der Repo-Owner selbst aus;
die Entwicklung fasst nie einen privaten Schlüssel an.

1. **Erzeugen** auf einem vertrauenswürdigen Rechner mit dem Skript (legt einen neuen, leeren Ordner an, nie im Repo, Rechte nur für den Benutzer):
   - Linux: `scripts/anbieter-schluessel-erzeugen.sh` (Standardordner unter `/dev/shm`, also nur im Arbeitsspeicher).
   - macOS: zuerst eine RAM-Disk anlegen (`diskutil erasevolume HFS+ HaelpMiRam $(hdiutil attach -nomount ram://2048)`) und den Ordner
     angeben: `scripts/anbieter-schluessel-erzeugen.sh /Volumes/HaelpMiRam/schluessel`; danach `hdiutil detach /Volumes/HaelpMiRam`.
   - Windows: `scripts\anbieter-schluessel-erzeugen.ps1 -Ausgabe <Ordner auf verschlüsseltem Volumen>` (BitLocker oder VeraCrypt).
   Das Skript legt `update-privat.txt`/`update-oeffentlich.txt` und `reserve-privat.txt`/`reserve-oeffentlich.txt` an (Namen wie `*-privat.txt`
   stehen in `.gitignore`) und gibt nur die öffentlichen Werte und Kennungen aus. Von Hand geht dasselbe mit
   `dotnet run --project src/HaelpMi.UpdateSigner -- genkey <privat> <oeffentlich>`.
2. **Update-Schlüssel** in Vaultwarden als sichere Notiz „HälpMi InstallCreator – Update-Schlüssel“ mit zwei versteckten Feldern:
   `privat` (Inhalt von `update-privat.txt`) und `oeffentlich` (Inhalt von `update-oeffentlich.txt`).
3. **Reserveschlüssel** offline sichern (zwei verschlüsselte Datenträger an getrennten Orten, nicht Vaultwarden) und auf beiden die
   Lesbarkeit prüfen.
4. **Löschen**, erst nach 2 und 3: `scripts/anbieter-schluessel-erzeugen.sh --loeschen <Ordner>` (bzw. `-Loeschen` unter Windows). Auf einer
   SSD ist Löschen nicht sicher; deshalb liegt der Ordner im Arbeitsspeicher bzw. auf einem verschlüsselten Volumen.
5. **Eintragen** (Entwicklung, mit den gemeldeten öffentlichen Werten):
   `scripts/anbieter-schluessel-eintragen.sh <update-oeffentlich> <reserve-oeffentlich>` setzt `Update` und `Reserve` in
   `EingebauteAnbieterSchluessel.cs` und `IstPlatzhalter = false`, aber nur bei zwei gültigen (Base64 oder 64 Hex-Zeichen, 32 Byte),
   verschiedenen Werten, die nicht die Platzhalter sind. Die Kennungen (`Kennung:`) kommen in den PR.
6. **Prüfen**: ein Probepaket signieren und mit `UpdateSigner check` prüfen.

Das Release-Gate (Core.csproj, Ziel `HaelpMiPlatzhalterPruefen`) lässt den Release-Build erst durch, wenn `IstPlatzhalter = false` **und**
beide Platzhalterwerte ersetzt sind. Die CI (Job „Release-Gate (Platzhalterschlüssel)“, `ci/release-gate-pruefen.sh`) beweist das mit
Vorlagen aus `ci/release-gate/` (Parameter `-p:HaelpMiSchluesselDatei=…`), unabhängig vom Stand der echten Datei: Platzhalter brechen ab,
ein bloß umgeschaltetes Flag bricht ab, eingetragene Werte laufen durch. Steht in der echten Datei schon `false`, baut die CI sie zusätzlich
im Release-Modus. Die Skripte selbst prüft `ci/anbieter-schluessel-skripte-pruefen.sh` mit Wegwerfschlüsseln.

Test-Installer (`IsTestInstaller`) bauen ohne `HaelpMiRelease` und tragen weiter die eingebauten Schlüssel. Die Core- und Installer-Tests
signieren mit eigenen Wegwerfschlüsseln. Ein eigener Test-Anbieterschlüssel für die E2E (T49 ff.) ist noch nicht gebaut; sobald er kommt,
muss er dort eingespeist werden statt in die Produktivdatei.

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
