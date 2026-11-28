#Requires -Version 5.1
<#
.SYNOPSIS
    Verteilt die auf der Admin-Handtest-VM gebauten Installer per scp an die User-VMs.

.DESCRIPTION
    Voraussetzung: handtest-vm-einrichten.ps1 ist auf der Admin-VM (-Rolle Admin) und auf den
    User-VMs (-Rolle User mit -QuellSchluessel) gelaufen. Läuft unter dem Konto, dem der
    Schlüssel gehört, ohne Administratorrechte.

.PARAMETER ZielIps
    IPv4-Adressen der User-VMs (pve-handtest-einrichten.sh ips auf dem PVE-Host zeigt sie).

.PARAMETER InstallerOrdner
    Ordner mit den zu verteilenden Dateien.

.PARAMETER Muster
    Welche Dateien aus dem Ordner. Standard HaelpMi-*Setup*.exe (der User-Installer heißt
    HaelpMi-User-Setup.exe); Admin-Installer (HaelpMi-Setup-Admin-*.exe) werden immer ausgelassen.

.PARAMETER ZielNutzer
    Konto auf den User-VMs (muss Administrator sein). Standard: das eigene Konto.

.PARAMETER ZielOrdner
    Zielordner relativ zum Profil des Zielkontos. Standard Downloads.

.PARAMETER SchluesselDatei
    Privater SSH-Schlüssel. Standard: %USERPROFILE%\.ssh\id_ed25519.

.EXAMPLE
    .\verteilen.ps1 -ZielIps 10.10.1.61,10.10.1.62 -InstallerOrdner $env:USERPROFILE\Downloads
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d{1,3}(\.\d{1,3}){3}$')][string[]]$ZielIps,
    [Parameter(Mandatory)][string]$InstallerOrdner,
    [string]$Muster = 'HaelpMi-*Setup*.exe',
    [string]$ZielNutzer = $env:USERNAME,
    [string]$ZielOrdner = 'Downloads',
    [string]$SchluesselDatei = (Join-Path $env:USERPROFILE '.ssh\id_ed25519')
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $SchluesselDatei)) {
    throw "SSH-Schlüssel $SchluesselDatei fehlt. Zuerst handtest-vm-einrichten.ps1 -Rolle Admin ausführen."
}
$dateien = @(Get-ChildItem -Path $InstallerOrdner -Filter $Muster -File | Where-Object Name -NotLike 'HaelpMi-Setup-Admin-*')
if ($dateien.Count -eq 0) { throw "Keine Dateien '$Muster' in $InstallerOrdner." }

# BatchMode: ohne funktionierenden Schlüssel sofort abbrechen statt nach einem Kennwort zu fragen.
$sshOptionen = @('-i', $SchluesselDatei, '-o', 'BatchMode=yes', '-o', 'StrictHostKeyChecking=accept-new', '-o', 'ConnectTimeout=10')
$fehler = 0
foreach ($ip in $ZielIps) {
    Write-Output "→ $ip : $($dateien.Name -join ', ')"
    & scp.exe @sshOptionen @($dateien.FullName) "${ZielNutzer}@${ip}:$ZielOrdner/"
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "scp an $ip endete mit $LASTEXITCODE. Läuft die VM, stimmt die IP, ist der Schlüssel dort eingetragen?"
        $fehler++
    }
}
if ($fehler -gt 0) { exit 1 }
Write-Output "Fertig. Die Dateien liegen auf den User-VMs in %USERPROFILE%\$ZielOrdner von $ZielNutzer."
