# Anbieterschlüssel: Update und Reserve

Zwei Ed25519-Schlüsselpaare signieren Update-Manifeste (Plan Abschnitt A). Die öffentlichen Teile sind im Programm eingebaut, die
geheimen verlässt nie den Anbieter. Sie sind getrennt vom Lizenzschlüssel (`docs/entscheidungen/0006`).

| Schlüssel | Geheimer Teil | Gebrauch |
|---|---|---|
| Update | Vaultwarden, eigene Notiz | jede Version, im Install-Creator |
| Reserve | **nur offline**, getrennt von Vaultwarden | nur im Notfall (Update-Schlüssel verloren oder gestohlen), mit `HaelpMi.UpdateSigner` |

## Stand

Die echten öffentlichen Schlüssel sind am 13.12.2026 eingetragen (`src/HaelpMi.Core/Updates/EingebauteAnbieterSchluessel.cs`, `IstPlatzhalter = false`, #362).

| Schlüssel | Kennung (8 Byte SHA-256 des öffentlichen Werts) | Öffentlicher Wert (Base64) |
|---|---|---|
| Update | `68A7F2EA15A72152` | `ZKrxStwnryvVnwR2TTgEgNr6V4ROmIaI71DP95AdeKw=` |
| Reserve | `BFE6D23D18925F1A` | `aDy82xvQ/bFr28F7LHsQhlx9E1wvcPEcvMo8BUpkjh8=` |

Der Update-Schlüssel (geheimer Teil) liegt in Vaultwarden. Dass der Reserveschlüssel offline gesichert ist, hat der Repo-Owner noch nicht
bestätigt; bis dahin gilt das hier als offen. Die Wiederherstellung ist noch nicht geübt (siehe unten).

Absicherung gegen einen untergeschobenen Schlüssel: Der Test `EingebauteSchluessel_HabenDieErwartetenKennungen` trägt die Kennungen fest;
er schlägt fehl, sobald jemand die eingebauten Werte ändert, ohne die Liste im Test mitzuändern. Vorgeschlagen (braucht GitHub-Einstellung
und Freigabe des Repo-Owners, nicht gesetzt): CODEOWNERS-Eintrag für `EingebauteAnbieterSchluessel.cs` und `UpdateManifestTests.cs`. Bei jedem
Release die Kennungen mit Vaultwarden vergleichen.

## Einmal einrichten

Reihenfolge: erzeugen → sichern → erst dann löschen → öffentliche Werte eintragen → prüfen. Den ersten Teil führt der Repo-Owner selbst aus
(nicht in der Agenten-Umgebung, siehe „Wo ausführen“); die Entwicklung fasst nie einen privaten Schlüssel an.

1. **Erzeugen** nur dort, wo kein KI-Agent mitläuft (Abschnitt „Wo ausführen“). Das Skript legt einen neuen, leeren Ordner an (nie im Repo,
   Rechte nur für den Benutzer) und erzeugt `update-privat.txt`/`update-oeffentlich.txt` und `reserve-privat.txt`/`reserve-oeffentlich.txt`
   (Namen wie `*-privat.txt` stehen in `.gitignore`). Es gibt nur öffentliche Werte und Kennungen aus, nie private.
   - Linux/macOS: `scripts/anbieter-schluessel-erzeugen.sh` (Linux: Standardordner unter `/dev/shm`, also nur im Arbeitsspeicher; macOS:
     zuerst eine RAM-Disk anlegen, `diskutil erasevolume HFS+ HaelpMiRam $(hdiutil attach -nomount ram://2048)`, dann
     `scripts/anbieter-schluessel-erzeugen.sh /Volumes/HaelpMiRam/schluessel`, danach `hdiutil detach /Volumes/HaelpMiRam`).
   - Windows: `scripts\anbieter-schluessel-erzeugen.ps1 -Ausgabe <Ordner auf verschlüsseltem Volumen>` (BitLocker oder VeraCrypt).
     **Das PowerShell-Skript ist ungetestet.** Auf Windows besser Linux/macOS verwenden.
   - Von Hand geht dasselbe mit `dotnet run --project src/HaelpMi.UpdateSigner -- genkey <privat> <oeffentlich>`.
2. **Update-Schlüssel** in Vaultwarden als sichere Notiz „HälpMi InstallCreator – Update-Schlüssel“ mit zwei versteckten Feldern:
   `privat` (Inhalt von `update-privat.txt`) und `oeffentlich` (Inhalt von `update-oeffentlich.txt`).
3. **Reserveschlüssel** offline sichern (zwei verschlüsselte Datenträger an getrennten Orten, nicht Vaultwarden) und auf beiden die
   Lesbarkeit prüfen.
4. **Löschen**, erst nach 2 und 3: `scripts/anbieter-schluessel-erzeugen.sh --loeschen <Ordner>` (bzw. `-Loeschen` unter Windows). Auf einer
   SSD ist Löschen nicht sicher; deshalb liegt der Ordner im Arbeitsspeicher bzw. auf einem verschlüsselten Volumen. Wurden die Dateien per
   `scp -O` kopiert, danach auch die Kopien dort löschen, wo sie nicht mehr gebraucht werden (Update-Schlüssel nach Vaultwarden).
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
signieren mit eigenen Wegwerfschlüsseln. Ein eigener Test-Anbieterschlüssel für die E2E (T49 ff.) ist noch nicht gebaut (die Test-Installer tragen deshalb nur die echten eingebauten Schlüssel); sobald er kommt,
muss er dort eingespeist werden statt in die Produktivdatei.

## Wo ausführen

Alle Entwickler-Sessions (KI-Agenten) laufen auf dem Entwicklungsserver unter eigenen Benutzern (`claude`, `claude-zs`, `leitstand`,
`leitstand-persona`) und könnten private Schlüssel lesen, solange sie irgendwo auf diesem Benutzer-Zugriff liegen, auch im Arbeitsspeicher
(`/dev/shm`). Das Erzeugen-Skript bricht deshalb ab, wenn es als Agenten-Benutzer läuft, wenn Home, aktueller Ordner oder Checkout zur
Agenten-Umgebung gehören (`/home/claude*`, `/var/lib/leitstand*`, `/opt/HaelpMi`), wenn der Benutzer in einer Agenten-Gruppe ist, wenn Checkout,
.NET-Installation oder einer ihrer übergeordneten Ordner für andere Benutzer beschreibbar sind (ein manipuliertes Skript oder SDK könnte sonst
Schlüssel abgreifen; deshalb nie unter `/tmp` oder `/opt` klonen, sondern direkt im eigenen Home) oder wenn eine Prüfung nicht durchläuft.
Das Skript setzt außerdem einen festen `PATH` und entfernt `DOTNET_*`, `NUGET_*`, `MSBUILD*` und ähnliche Umgebungsvariablen. Der Schalter `HAELPMI_SCHLUESSEL_NUR_TEST=1` hebt das auf und gehört nur in die CI-Prüfung mit Wegwerfschlüsseln.

Vorgesehene Wege:

- **(a) Eigener Rechner (Mac/Windows)** mit .NET-SDK 10: `git clone https://github.com/it-scholle/HaelpMi`, auf den freigegebenen Commit
  wechseln, Prüfsummen der Skripte vergleichen, Skript dort ausführen. Kein Schlüssel verlässt den Rechner. Das ist der einfachste Weg.
- **(b) Als root auf dem Server** in einem frischen Checkout unter `/root` (Rechte 700, kein Agenten-Benutzer kann lesen), Ausgabe in
  `/dev/shm/<zufällig>` (700 root). Das .NET-SDK des Servers (`/opt/dotnet`) ist für die Gruppe der Entwickler beschreibbar; das Skript
  lehnt es deshalb ab. Für (b) ein eigenes SDK unter `/root/dotnet` installieren (offizielles `dotnet-install.sh`). Die Dateien müssen
  danach per `scp -O` auf den eigenen Rechner (Standard-`scp` kürzt still) in einen verschlüsselten Ordner, dann `--loeschen` auf dem Server.

Die Prüfsumme der Skripte schützt nicht den Quellcode, den `dotnet run` baut (`src/HaelpMi.UpdateSigner`, `UpdateManifestFormat.cs`,
`Directory.Build.props`). Maßgeblich ist deshalb der Commit: Den Merge-Commit auf github.com ansehen (nicht nur dem Bericht glauben) und
auschecken. Nach dem Erzeugen prüft die Gegenprobe ohne dotnet, dass öffentlicher und privater Wert zusammengehören (nur Dateien, es wird
nichts ausgegeben):

    for n in update reserve; do { printf '\x30\x2e\x02\x01\x00\x30\x05\x06\x03\x2b\x65\x70\x04\x22\x04\x20'; base64 -d < $n-privat.txt; } | openssl pkey -inform DER -pubout -outform DER | tail -c 32 | base64 | diff -w - <(cat $n-oeffentlich.txt; echo) >/dev/null && echo "$n ok"; done

(im Ausgabeordner, mit bash; jede Zeile `update ok` und `reserve ok` muss erscheinen).
Beim Eintragen (Schritt 5) und bei jedem Release die Kennung und den öffentlichen Wert in `EingebauteAnbieterSchluessel.cs` mit der eigenen
Aufzeichnung (Vaultwarden) vergleichen: Das Release-Gate prüft nur „kein Platzhalter“, nicht „der richtige Schlüssel“.

In beiden Wegen: nie aus einem Worktree unter `/opt/HaelpMi/.claude/worktrees`; immer frisch von GitHub klonen, den freigegebenen Commit
auschecken und die Prüfsummen (`sha256sum`) der beiden Skripte mit den im PR bzw. Bericht genannten vergleichen, bevor etwas ausgeführt wird.
`scripts/anbieter-schluessel-eintragen.sh` verarbeitet nur öffentliche Werte, läuft nur unter Linux/macOS und gehört in die normale
Entwicklung (Schritt 5).

## Wiederherstellung des Reserveschlüssels üben

Das Ticket (#322) verlangt, dass die Wiederherstellung geübt ist. Vor dem ersten Release, danach einmal im Jahr:

1. Reserveschlüssel vom Offline-Datenträger auf einen Rechner ohne Netz kopieren.
2. Ein Probepaket (beliebige Datei namens `HaelpMi-Update-9.9.9.exe`) mit dem Reserveschlüssel signieren:
   `UpdateSigner sign … 0.0.1 test reserve-privat.txt`.
3. Mit `UpdateSigner check … reserve-oeffentlich.txt` prüfen und im Test-Build die Prüfung des Programms bestehen lassen.
4. Schlüsseldatei auf dem Rechner löschen, Datum und Ergebnis hier unten eintragen.

Übungen: noch keine; Datum und Ergebnis offen (die Schlüssel existieren seit 13.12.2026, die Reserve-Sicherung ist noch nicht bestätigt).

## Schlüsselwechsel (Brückenversion)

Verlust oder Diebstahl: Plan Abschnitt A „Schlüsselverlust und Wechsel“. Das Manifest trägt eine Liste von Signaturen; ein PC, der
den neuen Schlüssel nicht kennt, nimmt ein mit dem Reserveschlüssel signiertes Zwischen-Update an. Das Zwischen-Update bringt die neuen
öffentlichen Schlüssel mit. Danach folgen Manifeste mit dem neuen Schlüssel. `kleinsteAusgangsversion` zwingt ältere PCs zuerst über die
Brückenversion.
