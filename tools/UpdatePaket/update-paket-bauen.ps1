<#
.SYNOPSIS
    Baut das Update-Paket (HaelpMi-Update-<Version>.exe und .manifest) aus diesem Quellstand und signiert es mit dem Update-Schlüssel aus Vaultwarden.
.DESCRIPTION
    Der Install-Creator hat dafür keine Schaltfläche (docs/wissen/update-paket.md, Abschnitt 'Mockup-Vorschlag' ). Dieses Skript geht denselben Weg
    wie UpdatePaketAblauf: Nutzlast bauen, Update-Installer kompilieren, Schlüssel aus Vaultwarden holen, signieren, gegenprüfen.

    Der geheime Schlüssel wird nie angezeigt und nie in eine Datei im Quellordner geschrieben. Das Signierwerkzeug (HaelpMi.UpdateSigner) liest
    ihn nur aus einer Datei; diese entsteht deshalb für wenige Sekunden in einem eigenen Ordner unter %TEMP%, nur für das eigene Konto lesbar,
    und wird danach überschrieben und gelöscht (auch bei einem Fehler). Gebaut werden darf nur auf einem Rechner mit verschlüsseltem Laufwerk
    (BitLocker), weil gelöschte Dateien auf dem Datenträger Reste hinterlassen können.

    Die Gegenprobe prüft die Signatur gegen den Update-Schlüssel, der im Programm eingebaut ist (src\HaelpMi.Core\Updates\EingebauteAnbieterSchluessel.cs).
    Passt der Schlüssel aus Vaultwarden nicht dazu, würde jedes Gerät das Paket ablehnen; das Skript bricht dann ab und legt nichts ab.

    Voraussetzungen: .NET SDK 10, Inno Setup 6.7 oder neuer, Bitwarden-CLI (bw.exe), Internet (NuGet, Vaultwarden).
.PARAMETER ErwarteteVersion
    Schutz vor dem falschen Quellstand: Steht in Directory.Build.props eine andere Version, bricht das Skript ab. Z. B. 1.0.1.
.PARAMETER KleinsteAusgangsversion
    Wer älter ist, braucht zuerst eine Brückenversion. Vorgabe 1.0.0.
.PARAMETER Kanal
    produktiv (Vorgabe) oder test. Ein Testpaket nehmen nur Geräte an, die mit einem Test-Installer eingerichtet wurden; ein produktives Paket nehmen alle an.
.PARAMETER Ausgabe
    Zielordner für die beiden fertigen Dateien. Vorgabe: Ordner update-paket-<Version> neben dem Quellordner.
.PARAMETER Testschluessel
    Nur für einen Probelauf ohne Vaultwarden: Datei mit einem Wegwerf-Schlüssel (privat, Base64), zusammen mit -TestOeffentlich. Kanal ist dann immer test.
.PARAMETER TestOeffentlich
    Zum Testschlüssel gehörende Datei mit dem öffentlichen Schlüssel.
.PARAMETER VorhandenesPaket
    Nur für einen Probelauf: überspringt Nutzlast und Compiler und signiert diese bereits vorhandene Datei HaelpMi-Update-<Version>.exe.
.EXAMPLE
    tools\UpdatePaket\update-paket-bauen.ps1 -ErwarteteVersion 1.0.1
#>
[CmdletBinding()]
param(
    [string]$ErwarteteVersion,
    [string]$KleinsteAusgangsversion = '1.0.0',
    [ValidateSet('produktiv', 'test')][string]$Kanal = 'produktiv',
    [string]$Ausgabe,
    [string]$Testschluessel,
    [string]$TestOeffentlich,
    [string]$VorhandenesPaket
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path.TrimEnd('\')
$istProbelauf = [bool]$Testschluessel

# throw statt exit: So laufen die aufräumenden finally-Blöcke unten (Schlüsseldatei überschreiben, bw abmelden) auch beim Abbruch.
function Stop-Mit([string]$Text) { throw "ABBRUCH: $Text" }
function Schritt([string]$Text) { Write-Host ''; Write-Host "== $Text" -ForegroundColor Cyan }

try {
# --- Vorprüfungen -------------------------------------------------------------------------------------------------------------------------

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Stop-Mit 'Das .NET SDK 10 fehlt. Herunterladen: https://dotnet.microsoft.com/download/dotnet/10.0 (SDK, nicht nur Runtime), danach ein neues PowerShell-Fenster öffnen.'
}
if ($istProbelauf) {
    if (-not $TestOeffentlich) { Stop-Mit '-Testschluessel braucht auch -TestOeffentlich.' }
    $Kanal = 'test'
} else {
    if ($Testschluessel -or $TestOeffentlich -or $VorhandenesPaket) { Stop-Mit '-TestOeffentlich und -VorhandenesPaket gehören nur zu einem Probelauf mit -Testschluessel.' }
    if (-not (Get-Command bw -ErrorAction SilentlyContinue)) {
        Stop-Mit 'Die Bitwarden-CLI (bw.exe) fehlt. Installieren: winget install Bitwarden.CLI, danach ein neues PowerShell-Fenster öffnen.'
    }
}

[xml]$props = Get-Content -LiteralPath (Join-Path $repo 'Directory.Build.props') -Raw
$version = ($props.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1).Trim()
if ($version -notmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}$') { Stop-Mit "Die Version in Directory.Build.props ($version) muss HAUPT.NEBEN.FIX heißen." }
if ($ErwarteteVersion -and $version -ne $ErwarteteVersion) {
    Stop-Mit "Dieser Quellstand hat die Version $version, erwartet war $ErwarteteVersion. Bitte den richtigen Quellordner (ZIP 1.0.1) verwenden."
}
if ($KleinsteAusgangsversion -notmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}$') { Stop-Mit 'Die kleinste Ausgangsversion muss HAUPT.NEBEN.FIX heißen, z. B. 1.0.0.' }

$paketName = "HaelpMi-Update-$version"
if (-not $Ausgabe) { $Ausgabe = Join-Path (Split-Path $repo -Parent) "update-paket-$version" }
$Ausgabe = [IO.Path]::GetFullPath($Ausgabe)
if (($Ausgabe + '\').StartsWith($repo + '\', [StringComparison]::OrdinalIgnoreCase)) { Stop-Mit 'Der Ausgabeordner liegt im Quellordner. Bitte einen Ordner außerhalb wählen (-Ausgabe).' }
foreach ($datei in "$paketName.exe", "$paketName.manifest") {
    if (Test-Path -LiteralPath (Join-Path $Ausgabe $datei)) { Stop-Mit "$datei liegt schon in $Ausgabe. Ein signiertes Paket wird nie überschrieben; Ordner leeren oder -Ausgabe ändern." }
}

$signerProjekt = Join-Path $repo 'src\HaelpMi.UpdateSigner'
$installerOrdner = Join-Path $repo 'installer'
$paketQuelle = Join-Path $installerOrdner "Output\$paketName.exe"

# Den Schlüssel, der im Programm eingebaut ist: Gegenprobe, dass das Paket auf den Geräten angenommen wird.
$schluesselDatei = Get-Content -LiteralPath (Join-Path $repo 'src\HaelpMi.Core\Updates\EingebauteAnbieterSchluessel.cs') -Raw
$eingebaut = [regex]::Match($schluesselDatei, 'const string Update = "([A-Za-z0-9+/=]{44})"')
if (-not $eingebaut.Success) { Stop-Mit 'Der eingebaute Update-Schlüssel ist in EingebauteAnbieterSchluessel.cs nicht zu finden.' }
if ($schluesselDatei -match 'IstPlatzhalter\s*=\s*true') { Stop-Mit 'Im Programm sind noch Platzhalter-Schlüssel eingetragen. Kein Paket baubar.' }

# --- Nutzlast und Update-Installer ------------------------------------------------------------------------------------------------------

if ($VorhandenesPaket) {
    Schritt 'Probelauf: vorhandenes Paket verwenden, Bauen übersprungen'
    if ((Split-Path $VorhandenesPaket -Leaf) -ne "$paketName.exe") { Stop-Mit "Die Datei muss $paketName.exe heißen." }
    $paketQuelle = [IO.Path]::GetFullPath($VorhandenesPaket)
    if (-not (Test-Path -LiteralPath $paketQuelle -PathType Leaf)) { Stop-Mit "$paketQuelle gibt es nicht." }
} else {
    $iscc = $null
    $kandidaten = foreach ($wurzel in ${env:ProgramFiles(x86)}, $env:ProgramFiles, (Join-Path $env:LOCALAPPDATA 'Programs')) {
        foreach ($name in 'Inno Setup 7', 'Inno Setup 6') { Join-Path $wurzel "$name\ISCC.exe" }
    }
    $iscc = $kandidaten | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $iscc) { Stop-Mit 'Inno Setup (ISCC.exe) fehlt. Herunterladen: https://jrsoftware.org/isdl.php (Version 6.7 oder neuer), normal installieren.' }

    $nutzlast = Join-Path $installerOrdner 'payload'
    if (Test-Path -LiteralPath $nutzlast) { Remove-Item -LiteralPath $nutzlast -Recurse -Force }
    New-Item -ItemType Directory -Path $nutzlast | Out-Null
    $projekte = 'HaelpMi.Agent', 'HaelpMi.Config', 'HaelpMi.Notify', 'HaelpMi.UpdateService'
    $nr = 0
    foreach ($projekt in $projekte) {
        $nr++
        Schritt "Nutzlast $nr/$($projekte.Count): $projekt (mehrere Minuten)"
        & dotnet publish (Join-Path $repo "src\$projekt\$projekt.csproj") -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishReadyToRun=true -p:HaelpMiRelease=true -o $nutzlast
        if ($LASTEXITCODE -ne 0) { Stop-Mit "dotnet publish für $projekt ist fehlgeschlagen (Exitcode $LASTEXITCODE). Meldung oben ablesen." }
    }

    Schritt 'Update-Installer kompilieren (Inno Setup)'
    if (Test-Path -LiteralPath $paketQuelle) { Remove-Item -LiteralPath $paketQuelle -Force }
    & $iscc (Join-Path $installerOrdner 'HaelpMi-Update.iss')
    if ($LASTEXITCODE -ne 0) { Stop-Mit "Inno Setup ist fehlgeschlagen (Exitcode $LASTEXITCODE). Meldung oben ablesen." }
    if (-not (Test-Path -LiteralPath $paketQuelle)) { Stop-Mit "Inno Setup meldete Erfolg, aber $paketQuelle fehlt." }
}

# --- Schlüssel holen ----------------------------------------------------------------------------------------------------------------------

$vaultwardenAngemeldet = $false
$arbeitsOrdner = $null
$privatDatei = $null
try {
    if ($istProbelauf) {
        Schritt 'Probelauf: Wegwerf-Schlüssel statt Vaultwarden'
        $privatQuelle = [IO.Path]::GetFullPath($Testschluessel)
        $pruefSchluessel = [IO.Path]::GetFullPath($TestOeffentlich)
    } else {
        Schritt 'Update-Schlüssel aus Vaultwarden holen'
        $status = (& bw status | ConvertFrom-Json).status
        if (-not $env:BW_SESSION) {
            if ($status -eq 'unauthenticated') {
                $adresse = Read-Host 'Adresse Ihres Vaultwarden (https://...)'
                if ($adresse -notmatch '^https://\S+$') { Stop-Mit 'Die Adresse muss mit https:// beginnen.' }
                & bw config server $adresse | Out-Null
                Write-Host 'Anmeldung (E-Mail, Master-Passwort, ggf. Code für den zweiten Faktor) fragt bw selbst ab:'
                $env:BW_SESSION = (& bw login --raw)
                $vaultwardenAngemeldet = $true
            } else {
                Write-Host 'Master-Passwort fragt bw selbst ab:'
                $env:BW_SESSION = (& bw unlock --raw)
            }
            if (-not $env:BW_SESSION) { Stop-Mit 'Die Anmeldung bei Vaultwarden hat nicht geklappt. Zugangsdaten und Netzwerk bzw. VPN prüfen und noch einmal starten.' }
        }
        & bw sync --force | Out-Null
        if ($LASTEXITCODE -ne 0) { Stop-Mit 'Vaultwarden ist nicht erreichbar. Netzwerk bzw. VPN prüfen und noch einmal starten.' }

        # Nach ASCII-Teilen filtern: Umlaut und Gedankenstrich im Namen gehen auf Windows PowerShell 5.1 leicht verloren.
        $eintraege = @(& bw list items --search InstallCreator | ConvertFrom-Json | Where-Object { $_.name -like '*Update-Schl*ssel*' })
        if ($eintraege.Count -ne 1) {
            Stop-Mit "Im Tresor gibt es $($eintraege.Count) Einträge 'HälpMi InstallCreator - Update-Schlüssel' (erwartet: 1). In Vaultwarden prüfen (docs/wissen/anbieter-schluessel.md)."
        }
        $privat = ($eintraege[0].fields | Where-Object { $_.name -eq 'privat' }).value
        $oeffentlich = ($eintraege[0].fields | Where-Object { $_.name -eq 'oeffentlich' }).value
        if (-not $privat -or -not $oeffentlich) { Stop-Mit 'Dem Eintrag fehlt das Feld 'privat' oder 'oeffentlich'.' }
        $privat = $privat.Trim()
        $oeffentlich = $oeffentlich.Trim()
        try { $laenge = [Convert]::FromBase64String($privat).Length } catch { $laenge = -1 }
        if ($laenge -ne 32) { Stop-Mit 'Das Feld 'privat' ist kein gültiger Ed25519-Schlüssel (32 Byte, Base64).' }
        if ($oeffentlich -ne $eingebaut.Groups[1].Value) {
            Stop-Mit 'Der öffentliche Schlüssel in Vaultwarden ist nicht der, der im Programm eingebaut ist. Jedes Gerät würde das Paket ablehnen. Es wurde nicht signiert.'
        }

        $arbeitsOrdner = Join-Path $env:TEMP ('haelpmi-update-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
        New-Item -ItemType Directory -Path $arbeitsOrdner | Out-Null
        & icacls $arbeitsOrdner /inheritance:r /grant:r "$([Security.Principal.WindowsIdentity]::GetCurrent().Name):(OI)(CI)F" | Out-Null
        if ($LASTEXITCODE -ne 0) { Stop-Mit 'Die Zugriffsrechte für den Arbeitsordner ließen sich nicht setzen.' }
        $privatQuelle = Join-Path $arbeitsOrdner 'schluessel.txt'
        $privatDatei = $privatQuelle
        [IO.File]::WriteAllText($privatQuelle, $privat, [Text.Encoding]::ASCII)
        $pruefSchluessel = Join-Path $arbeitsOrdner 'oeffentlich.txt'
        [IO.File]::WriteAllText($pruefSchluessel, $eingebaut.Groups[1].Value, [Text.Encoding]::ASCII)
        Remove-Variable privat, oeffentlich
    }

    # --- Signieren und gegenprüfen ----------------------------------------------------------------------------------------------------------

    Schritt 'Signieren'
    $ergebnis = New-Item -ItemType Directory -Path $Ausgabe -Force
    $zwischen = Join-Path $Ausgabe ([guid]::NewGuid().ToString('N').Substring(0, 8) + '.tmp')
    New-Item -ItemType Directory -Path $zwischen | Out-Null
    try {
        $zwischenExe = Join-Path $zwischen "$paketName.exe"
        $zwischenManifest = Join-Path $zwischen "$paketName.manifest"
        Copy-Item -LiteralPath $paketQuelle -Destination $zwischenExe
        & dotnet run --project $signerProjekt -c Release -- sign $zwischenExe $zwischenManifest $KleinsteAusgangsversion $Kanal $privatQuelle
        if ($LASTEXITCODE -ne 0) { Stop-Mit 'Das Signieren ist fehlgeschlagen. Meldung oben ablesen; es wurde nichts abgelegt.' }

        Schritt 'Gegenprobe gegen den im Programm eingebauten Schlüssel'
        & dotnet run --project $signerProjekt -c Release --no-build -- check $zwischenManifest $zwischenExe $pruefSchluessel
        if ($LASTEXITCODE -ne 0) { Stop-Mit 'Die Gegenprobe ist fehlgeschlagen. Das Paket würde von den Geräten abgelehnt; es wurde nichts abgelegt.' }

        Move-Item -LiteralPath $zwischenExe -Destination (Join-Path $Ausgabe "$paketName.exe")
        Move-Item -LiteralPath $zwischenManifest -Destination (Join-Path $Ausgabe "$paketName.manifest")
    } finally {
        Remove-Item -LiteralPath $zwischen -Recurse -Force -ErrorAction SilentlyContinue
    }
} finally {
    if ($privatDatei -and (Test-Path -LiteralPath $privatDatei)) {
        $laengeBytes = (Get-Item -LiteralPath $privatDatei).Length
        [IO.File]::WriteAllBytes($privatDatei, (New-Object byte[] $laengeBytes))
        Remove-Item -LiteralPath $privatDatei -Force
    }
    if ($arbeitsOrdner -and (Test-Path -LiteralPath $arbeitsOrdner)) { Remove-Item -LiteralPath $arbeitsOrdner -Recurse -Force -ErrorAction SilentlyContinue }
    if (-not $istProbelauf -and (Get-Command bw -ErrorAction SilentlyContinue)) {
        # bw legt Anmeldung und eine verschlüsselte Tresor-Kopie unter %AppData% ab: nicht dort liegen lassen.
        if ($vaultwardenAngemeldet) { & bw logout 2>&1 | Out-Null } else { & bw lock 2>&1 | Out-Null }
        $env:BW_SESSION = $null
    }
}

Schritt 'Fertig'
foreach ($datei in "$paketName.exe", "$paketName.manifest") {
    $pfad = Join-Path $Ausgabe $datei
    Write-Host ("{0}  {1}  {2:N0} Byte" -f (Get-FileHash -LiteralPath $pfad -Algorithm SHA256).Hash.ToLower(), $pfad, (Get-Item -LiteralPath $pfad).Length)
}
Write-Host "Version $version, kleinste Ausgangsversion $KleinsteAusgangsversion, Kanal $Kanal. Beide Dateien zusammen im Dashboard einlesen (Reiter Updates)."
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
