---
id: entwickler-bauen-und-installieren
titel: HälpMi bauen und installieren
kapitel: Entwicklung
reihenfolge: 10
zielgruppe: entwickler
ab_version: 0.16.0
schlagworte: [build, installer, install-creator, signieren]
siehe_auch: [entwickler-alpha-testplan, entwickler-kundendaten-vaultwarden]
---

# HälpMi – Bauen und Installieren

Diese eine Datei ersetzt die früheren, sich überschneidenden Anleitungen. Alle Pfade hier
sind vollständig ab dem Projekt-Root angegeben (dem Ordner, der `HälpMi.sln` enthält),
damit sie sich unabhängig vom eigenen Checkout-Pfad wiederfinden lassen.

Diese Sitzung hat den kompletten Ablauf einmal real durchgespielt (echtes Inno Setup 7,
nicht nur Code gelesen) - was unten steht, ist tatsächlich geprüft, nicht nur behauptet.

## Überblick: was am Ende existiert

- **Ein** Installer-Typ wird von dir gebaut: der **Admin-Installer**. Er bringt alles mit,
  was für einen normalen Arbeitsplatz-Rechner nötig ist, PLUS das Admin-Dashboard, PLUS
  einen Bausatz, aus dem das Dashboard später selbst einen **User-Installer** exportiert.
- Du gibst dem Sysadmin beim Kunden **nur diese eine Admin-Installer-Datei**. Alles
  Weitere (User-Installer für die übrigen Arbeitsplätze) exportiert er sich selbst aus dem
  laufenden Admin-Dashboard heraus - siehe Abschnitt "User-Installer exportieren" unten.

## Einmalige Einrichtung (nur auf deinem eigenen Rechner, nicht beim Kunden)

1. [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
2. Inno Setup: nichts zu tun. Der Install-Creator braucht genau die getestete Version **7.1.1** (Stand 1.0). Findet er
   keine solche Installation, lädt er sie beim ersten Bau selbst von der Hersteller-Quelle
   (github.com/jrsoftware/issrc, verlinkt von <https://jrsoftware.org/isdl.php>), prüft die fest hinterlegte
   SHA-256-Prüfsumme und installiert sie ohne Adminrechte nach `%LocalAppData%\HaelpMi-InstallCreator\inno\7.1.1`.
   Eine vorhandene Inno-Setup-Installation bleibt unberührt. Schlägt das Laden fehl (offline, Prüfsumme falsch), bricht der Bau mit
   einer Meldung im Protokoll ab; dann Inno Setup 7.1.1 von Hand installieren. Lässt sich die Version einer
   vorhandenen Installation nicht lesen, versucht er zuerst das Laden; scheitert das, warnt er und baut mit der vorhandenen weiter (direkter ISCC-Aufruf prüft nichts). Andere Versionen
   können Installer erzeugen, die abstürzen (Access violation). Der alte Stand 0.46.x braucht 7.0.2 und prüft/lädt nichts.
   Die Versions- und Prüfsummenliste steht in `InnoSetupLader.cs`.
3. Kompletten Inhalt deiner Inno-Setup-Installation (nicht nur `ISCC.exe` - welche
   Begleitdateien der Compiler exakt braucht, lässt sich nicht zuverlässig eingrenzen,
   daher lieber alles) hierher kopieren:
   ```
   HälpMi\installer\inno-compiler\
   ```
   Typische Quelle: `C:\Program Files\Inno Setup 7\` oder
   `%LocalAppData%\Programs\Inno Setup 7\`.
4. Dieser Ordner ist in `HälpMi\.gitignore` eingetragen (Drittanbieter-Binärdateien,
   nicht Teil des Repos) - muss aber lokal existieren, bevor du einen Admin-Installer
   bauen kannst.
5. Bitwarden-CLI installieren (`winget install Bitwarden.CLI`). Der Install-Creator speichert die
   Kundendaten in Vaultwarden und fragt beim Start nach der Anmeldung, siehe
   `docs/handbuch/entwickler-kundendaten-vaultwarden.md`.

Das war's - kein weiterer manueller Schritt. Alles Folgende automatisiert Install-Creator.

## Schritt 1: Payload bauen

**Bugfix 11.08.2026: dieser Schritt läuft jetzt automatisch als Teil von Install-Creator
(Schritt 2 unten) - vor jedem Admin-Installer-Build mit den exakt gleichen Befehlen wie
unten dokumentiert (siehe `RefreshPayloadAsync` in `HaelpMi.InstallCreator/MainWindow.xaml.cs`).**
Vorher blieb das reine Handarbeit, die niemand automatisch erinnert hat - ein vergessener
Durchlauf hier bedeutete, dass Install-Creator klaglos einen Installer mit veraltetem Code
gebaut hat, ohne jede Warnung. Manuell nur noch nötig, wer Schritt 2 nicht über
Install-Creator, sondern direkt per ISCC fährt (siehe "Direkt per ISCC kompilieren" unten):

Im Projekt-Root (`HälpMi\`):

```powershell
dotnet publish HälpMi\src\HaelpMi.Agent\HaelpMi.Agent.csproj         -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o HälpMi\installer\payload
dotnet publish HälpMi\src\HaelpMi.Config\HaelpMi.Config.csproj       -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o HälpMi\installer\payload
dotnet publish HälpMi\src\HaelpMi.Notify\HaelpMi.Notify.csproj       -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o HälpMi\installer\payload
dotnet publish HälpMi\src\HaelpMi.UpdateService\HaelpMi.UpdateService.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o HälpMi\installer\payload
```

Erzeugt einen ganzen Ordner voller Dateien (`HaelpMi.Agent.exe` + `HaelpMi.Core.dll` +
`HaelpMi.UI.dll` + Laufzeit-DLLs usw., kein einzelnes gebündeltes Exe mehr) unter
`HälpMi\installer\payload\` - das `[Files]`-Statement in `HaelpMiCommon.iss.inc` kopiert
per `recursesubdirs` ohnehin den ganzen Ordner, das war schon immer so vorbereitet.

Die Lizenztexte Dritter (`THIRD-PARTY-NOTICES` im Repo-Stamm und `installer\lizenzen\THIRD-PARTY-NOTICES-dotnet.txt`) gehören nicht zur Nutzlast: Die Installer-Skripte holen sie direkt aus dem Repo nach `{app}\Lizenzen`, auch der Install-Creator braucht dafür nichts Zusätzliches. Wechselt die .NET-Laufzeit, meldet die CI (`ci/installer-lizenzdateien-pruefen.py --payload installer\payload`), wenn die Kopie der Hinweisdatei nicht mehr zu ihr passt: Datei `THIRD-PARTY-NOTICES.TXT` aus dem Laufzeitpaket im NuGet-Ordner dorthin kopieren.

> **06.08.2026 - `PublishReadyToRun` erneut versucht, diesmal mit Erfolg:** der erste
> Versuch (05.08.2026) hatte tatsächlich zwei voneinander unabhängige Probleme
> übereinandergestapelt: (1) `-r win-x64` ohne explizites `-p:Platform=x64` bei Projekten
> mit `<Platforms>x64;ARM64</Platforms>` - jetzt immer explizit mitgegeben, PE-Header aller
> vier Exen + ihrer eigenen (R2R-kompilierten) DLLs jedes Mal direkt nachgeprüft (Machine
> = 0x8664), nicht nur "hat kompiliert" vertraut. (2) `-p:PublishSingleFile=true` UND
> `-p:PublishReadyToRun=true` gemeinsam sind selbst ein zusätzlicher Risikofaktor
> (Bundle-Extraktion + R2R-Bild ist eine seltener getestete Kombination) - deshalb jetzt
> bewusst OHNE Single-File: ein normaler, mehrdateiiger self-contained-Ordner startet
> nachweislich spürbar schneller (die eigenen App-DLLs sind jetzt vorkompiliert statt bei
> jedem Start kalt zu jitten, UND es entfällt die Bundle-Öffnen-Overhead beim Start), ohne
> dass das am Installer irgendetwas ändert (der kopiert ohnehin den ganzen Payload-Ordner).
> Vor jedem Ausliefern trotzdem: PE-Header prüfen UND die Datei einmal wirklich starten
> lassen, nicht nur den Compiler-Exitcode ansehen - das bleibt Pflicht, kein Vertrauen auf
> "hat compiliert" allein.

> Läuft dein Rechner nicht auf x64 (z. B. ARM64): `-r win-x64 -p:Platform=x64` funktioniert
> trotzdem, .NET kann problemlos für eine andere Ziel-Architektur "cross-publishen" - genau
> das war beim ersten R2R-Versuch aber der ungeprüfte, riskante Teil.

Diesen Schritt nur nach Codeänderungen wiederholen müssen - für reines Neu-Bauen des
Installers mit anderer Kunden-Gruppen-ID reicht Schritt 2.

## Schritt 1b: Update-Paket erstellen und signieren (für Auto-Update)

Pro Version entsteht ein kundenneutrales Update-Paket: der stille Update-Installer `installer/HaelpMi-Update.iss` und daneben ein
signiertes Manifest (`HaelpMi-Update-<Version>.exe` und `HaelpMi-Update-<Version>.manifest`). Das Paket enthält weder Kundengruppe
noch Schlüssel noch Passwort und gilt für alle Kunden. Aufbau, Prüfregeln und Entscheidungen: `docs/wissen/update-paket.md`.
Den Update-Dienst, der es auf den PCs installiert, gibt es erst mit Arbeitspaket 6; bis dahin wird nur gebaut und signiert.

**Voraussetzung (einmalig):** Update- und Reserveschlüssel erzeugen, ablegen und eintragen: `docs/wissen/anbieter-schluessel.md`.
Ohne echte Schlüssel im Programm bricht jeder Kunden-Build ab (Release-Gate, `-p:HaelpMiRelease=true`).

**Normalweg (Install-Creator):** Der Install-Creator kompiliert den Update-Installer, holt den geheimen Update-Schlüssel aus
Vaultwarden (Notiz „HälpMi InstallCreator – Update-Schlüssel“), signiert im Arbeitsspeicher und schreibt Installer und Manifest in
`Output`. Der Schlüssel liegt dabei nie auf der Platte. Im Reiter „Update-Paket“ die Version (aus `Directory.Build.props`
vorbelegt), die kleinste Ausgangsversion und bei Bedarf den Testkanal eintragen und „Update-Paket erstellen“ wählen; die
Anmeldung bei Vaultwarden ist die vom Start des Creators. Danach zeigt „Ordner anzeigen“ Paket und Manifest. Skizze:
`docs/wissen/mockups/update-paket-erstellen.md`.

**Fallback und Notfall (`HaelpMi.UpdateSigner`, Schlüssel als Datei):**

```powershell
# Paket bauen (die Nutzlast liegt nach Schritt 1 in installer\payload)
ISCC.exe installer\HaelpMi-Update.iss
# signieren: Version steht im Dateinamen; dann kleinste Ausgangsversion, Kanal und ein oder mehrere Schlüssel
dotnet run --project HälpMi\src\HaelpMi.UpdateSigner -- sign installer\Output\HaelpMi-Update-1.0.1.exe HaelpMi-Update-1.0.1.manifest 1.0.0 produktiv update-privat.txt
# gegenprüfen
dotnet run --project HälpMi\src\HaelpMi.UpdateSigner -- check HaelpMi-Update-1.0.1.manifest installer\Output\HaelpMi-Update-1.0.1.exe update-oeffentlich.txt
```

Den Reserveschlüssel benutzt nur dieser Weg, auf einem Rechner ohne Netz. Schlüsseldateien gehören nie ins Repo und nie ins Log.

## Schritt 2: Install-Creator - hier baust du den Admin-Installer

**Bugfix 11.08.2026: Verknüpfung/Doppelklick auf `Start.cmd` starten, nicht mehr auf die
exe direkt** - `Start.cmd` (git-getrackt, im Gegensatz zur exe selbst) prüft beim Start, ob
`src\HaelpMi.InstallCreator` neuer ist als die zuletzt veröffentlichte exe daneben, und baut
bei Bedarf automatisch neu, bevor sie startet. Vorher blieb eine veraltete exe unbemerkt
stehen, bis jemand von Hand dran dachte, sie neu zu publishen (siehe Speicher
`haelpmi-tools-installcreator-stale-copy`):

```
HälpMi\tools\InstallCreator\Start.cmd
```

Ein manuelles Neu-Bauen ist dadurch normalerweise nicht mehr nötig - `Start.cmd` erledigt
das selbst. Nur falls du es doch einmal von Hand auslösen willst (z. B. zum Debuggen):

```powershell
dotnet publish HälpMi\src\HaelpMi.InstallCreator\HaelpMi.InstallCreator.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -o HälpMi\tools\InstallCreator
```

**Wichtig:** Dieses Werkzeug muss innerhalb des Repo-Checkouts liegen bleiben (sucht beim
Start automatisch nach oben nach dem `installer`-Ordner) - nicht einzeln auf einen anderen
Rechner kopieren, ohne den Rest des Repos mitzunehmen.

**Zusätzliche Absicherung seit 16.08.2026:** wer aus diesem Checkout heraus an
`src\HaelpMi.InstallCreator` committet, sollte einmalig `git config core.hooksPath .githooks`
setzen - ein Pre-Commit-Hook baut die Kopie in `tools\InstallCreator` dann automatisch bei jedem
Commit neu, der den Quellcode berührt, statt sich auf `Start.cmd` beim nächsten Start zu
verlassen. Details: `docs/wissen/installcreator-rebuild-hook.md`.

In der App:
1. Häkchen "Test-Installer" setzen (für interne Tests) oder den Kundennamen
   eintragen (für eine echte Auslieferung).
2. "Admin-Installer erstellen" klicken - baut jetzt zuerst automatisch den Payload (Schritt 1
   oben) neu, bevor ISCC läuft. Dauert dadurch spürbar länger als früher (mehrere `dotnet
   publish`-Durchläufe), garantiert dafür aktuellen Code statt eines vergessenen Handschritts.
3. Ergebnis liegt unter `HälpMi\installer\Output\HaelpMi-Setup-Admin-<Version>.exe` -
   **das** ist die eine Datei für den Sysadmin.
4. Links erscheint das Passwort für genau diesen Installer. Jetzt kopieren und auf getrenntem Weg
   weitergeben (z. B. am Telefon). Es wird nirgends gespeichert; geht es verloren, den Installer neu
   bauen. Nötig ist die getestete Inno-Setup-Version 7.1.1 (der Creator lädt sie bei Bedarf selbst).

Das Protokollfenster zeigt die verwendete Kunden-Gruppen-ID (nie das Passwort - das landet
absichtlich nirgends, auch nicht im Log).

## Schritt 3: Admin-Installer installieren

- Datei ausführen, UAC-Bestätigung (braucht Adminrechte für die maschinenweite
  Installation, FR-34 - der laufende Agent selbst bleibt trotzdem rechtelos).
- Seite "Raum-Zuordnung": Raumbezeichnung + Raumnummer sind Pflichtfelder.
- Nach Abschluss läuft `HaelpMi.Agent.exe` automatisch, Start-Menü-Verknüpfung
  "HälpMi Konfiguration" ist da, Windows-Dienst `HaelpMiUpdateService` läuft.

## Schritt 4: User-Installer exportieren (aus dem laufenden Admin-Dashboard)

1. "HälpMi Konfiguration" öffnen → "Admin-Dashboard öffnen".
2. Oben: "User-Installer exportieren" klicken.
3. Kurze Wartezeit (kompiliert im Hintergrund, nutzt den mitgelieferten Bausatz - kein
   Inno Setup auf diesem Rechner nötig), dann landet die fertige Datei automatisch im
   echten Windows-Downloads-Ordner, mit kurzer Erfolgs-Animation unten rechts.
4. Diese Datei an alle übrigen Arbeitsplätze verteilen - trägt automatisch dieselbe
   Kunden-Gruppen-ID wie der Admin-Installer, aus dem sie exportiert wurde.
5. Beliebig oft wiederholbar (z. B. falls die Datei verlorengeht).

## Direkt per ISCC kompilieren (ohne Install-Creator, z. B. zum schnellen Testen)

```powershell
& "HälpMi\installer\inno-compiler\ISCC.exe" /DTestOhnePasswort HälpMi\installer\HaelpMi-Admin.iss
& "HälpMi\installer\inno-compiler\ISCC.exe" HälpMi\installer\HaelpMi.iss
```

Ohne `/DCustomerGroupId=...` entsteht ein Test-Installer (`IsTestInstaller=true`) mit einer
zufälligen Test-Kundengruppe. Sie wird beim ersten Build in `HälpMi\installer\test-kundengruppe.txt`
angelegt (nicht im Repo) und danach wiederverwendet, damit Admin- und User-Installer aus
derselben Arbeitskopie zusammenpassen; ISCC zeigt sie als „Test-Kundengruppe …“ im Protokoll.
Eine neue Gruppe gibt es durch Löschen der Datei. Mit `/DIsTestInstaller=false` ohne
`/DCustomerGroupId` bricht ISCC ab: Kunden-Installer baut nur der Install-Creator (siehe
`HälpMi\installer\HaelpMiKundengruppe.iss.inc`).

So gebaute Installer enthalten keine Schlüssel. Ohne `/DTestOhnePasswort` bricht der Admin-Installer
ab, weil er sonst immer ein Passwort braucht; für Kunden-Installer ist der Schalter gesperrt.

Die Versionsnummer liest ISCC selbst aus `HälpMi\Directory.Build.props` (über
`installer\HaelpMiVersion.iss.inc`). Dafür muss der Ordner `installer` wie im Repo direkt
neben `Directory.Build.props` liegen; eine Versionsangabe auf der Kommandozeile ist nicht nötig.

## Deinstallation

Über "Apps & Features" - entfernt bewusst *alles*, nicht nur den Programmordner: den
laufenden Agent-Prozess, den Task-Planer-Autostart-Eintrag, den Windows-Dienst
`HaelpMiUpdateService`, und nach Rückfrage auch `C:\ProgramData\HaelpMi` (Geräteliste,
Einstellungen, Änderungshistorie). Bei einer stillen/automatisierten Deinstallation wird
automatisch alles entfernt.

## Bekannte Fallstricke

- Beide installierten Geräte müssen im **gleichen Subnetz** sein - Broadcast-Discovery
  funktioniert nicht über VPN/getrennte VLANs.
- Ohne `HälpMi\installer\inno-compiler\ISCC.exe` bricht Install-Creator mit einer klaren
  Fehlermeldung ab (nicht mit einem kryptischen ISCC-Fehler) - siehe Schritt "Einmalige
  Einrichtung" oben.
- Der Agent läuft ohne eigenes Fenster im Hintergrund (kein Tray-Icon) - erreichbar über
  die Konfiguration, nicht über ein sichtbares Programmfenster.

## Testablauf

Die eigentliche Test-Checkliste (was genau durchzuklicken ist und was zurückgemeldet
werden sollte) steht separat in `docs/handbuch/entwickler-alpha-testplan.md`.
