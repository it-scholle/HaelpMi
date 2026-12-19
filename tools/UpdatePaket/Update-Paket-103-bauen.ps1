# Handtest-Hilfe: baut und signiert das Update-Paket 1.0.3 in einem Zug.
# Nur der Tresor-Zugang braucht einen Menschen: Adresse (einmalig), E-Mail, Kennwort und ggf. Code fragt bw selbst ab.
# Kennwörter und Schlüssel werden nie ausgegeben oder gespeichert; bw wird am Ende gesperrt bzw. abgemeldet.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ziel = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Update-Paket-1.0.3'
$bauSkript = Join-Path $PSScriptRoot 'update-paket-bauen.ps1'
$angemeldet = $false
try {
    if (-not (Get-Command bw -ErrorAction SilentlyContinue)) { throw 'Die Bitwarden-CLI (bw.exe) fehlt. Installieren: winget install Bitwarden.CLI, danach neu starten.' }
    $status = (& bw status | ConvertFrom-Json)
    if (-not $status.serverUrl -or $status.serverUrl -match 'bitwarden\.com') {
        $adresse = Read-Host 'Adresse Ihres Vaultwarden-Tresors (https://...)'
        if ($adresse -notmatch '^https://\S+$') { throw 'Die Adresse muss mit https:// beginnen.' }
        if ($status.status -ne 'unauthenticated') { & bw logout 2>&1 | Out-Null }
        & bw config server $adresse | Out-Null
        $status = (& bw status | ConvertFrom-Json)
    }
    Write-Host ''
    Write-Host 'Jetzt kommt die Anmeldung am Tresor. Bitte E-Mail, Kennwort (und ggf. Code) eingeben.' -ForegroundColor Cyan
    if ($status.status -eq 'unauthenticated') {
        $env:BW_SESSION = (& bw login --raw)
        $angemeldet = $true
    } else {
        $env:BW_SESSION = (& bw unlock --raw)
    }
    if (-not $env:BW_SESSION) { throw 'Die Anmeldung am Tresor hat nicht geklappt. Noch einmal starten und Kennwort prüfen.' }
    & $bauSkript -ErwarteteVersion 1.0.3 -Ausgabe $ziel
    Write-Host ''
    Write-Host "Fertig. Das Paket liegt auf dem Desktop im Ordner: $ziel" -ForegroundColor Green
    Write-Host 'Dort liegen zwei Dateien (.exe und .manifest). Beide zusammen im Dashboard einlesen.'
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
} finally {
    if (Get-Command bw -ErrorAction SilentlyContinue) {
        if ($angemeldet) { & bw logout 2>&1 | Out-Null } else { & bw lock 2>&1 | Out-Null }
    }
    $env:BW_SESSION = $null
}
