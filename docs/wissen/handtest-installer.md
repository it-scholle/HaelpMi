# Handtest-Installer aus mehreren Ständen

Für Upgrade-Handtests (z. B. Kundenstand 0.46.1 → Hotfix 0.46.2) brauchen alle Installer dieselbe Test-Kundengruppe
und denselben Lizenz-Prüfschlüssel. Der private Testlizenz-Schlüssel existiert nur im Speicher eines CI-Laufs
(`ci/e2e/testlizenz-erzeugen.ps1`), deshalb entstehen alle Stände in **einem** Lauf von
`.github/workflows/handtest-installer.yml`.

## Ablauf
1. Stände, Inno-Version je Stand, Kundennummer und Lizenzlaufzeit in `ci/handtest/installer.env` eintragen
   (volle Commit-SHAs oder Tags). Commits auf Ticket-Branches sind nur baubar, solange der Branch existiert;
   nach dem Merge den Tag des Stands eintragen.
2. Lauf starten: Label `handtest-installer` an den PR (für einen weiteren Lauf vorher entfernen) oder
   `gh workflow run handtest-installer.yml --ref <branch>`, sobald der Workflow im Default-Branch liegt.
3. Artefakt `handtest-installer` laden (`gh run download <id> -n handtest-installer`), mit
   `sha256sum -c SHA256SUMS.txt` prüfen. Aufbewahrung in GitHub: 7 Tage.

Das Artefakt enthält je Stand `NUR-ZUM-TESTEN_HaelpMi-Admin-Setup-…` und `…-User-Setup-…`, die Testlizenz
`NUR-ZUM-TESTEN_Testlizenz-bis-<Datum>.json`, `BUILD-INFO.txt` (Gruppe, Commits, geprüfte Inno-Versionen) und
`SHA256SUMS.txt`. Nicht an Kunden weitergeben.

## Weiterer Stand für eine bestehende Gruppe
Mit `KUNDENGRUPPE` und `LIZENZ_PRUEFSCHLUESSEL` (öffentlicher Schlüssel, beide aus `deployment.json` eines installierten
Geräts) baut ein späterer Lauf Installer, die ein Update der vorhandenen Installation sind. Eine neue Lizenz entsteht
dabei nicht, die vorhandene gilt weiter.

## Install-Creator
`INSTALL_CREATOR=ja` legt den Install-Creator des neuesten Stands samt Quellstand als ZIP dazu. Er ist das Werkzeug des
Anbieters und geht nicht an Kunden. Start nach dem Entpacken über `tools/InstallCreator/Start.cmd`; zum Bauen braucht das
Gerät .NET-10-SDK, Inno Setup und Internet (NuGet).

## Inno-Version
Stände vor dem Fix #252/#254 (`StringFromGUID2` mit GUID als Wert-Parameter) stürzen mit Inno Setup ab 7.1.0 bei
der Erstinstallation ab. Ein Nachbau des Kundenstands 0.46.1 entsteht deshalb mit 7.0.2. Die tatsächlich verwendete
Version prüft das Skript an der ISCC-Ausgabe „Compiler engine version“.
