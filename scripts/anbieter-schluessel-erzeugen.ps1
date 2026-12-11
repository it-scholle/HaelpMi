<#
.SYNOPSIS
    Erzeugt die beiden Anbieter-Schlüsselpaare (Update, Reserve) in einem neuen, leeren Ausgabeordner außerhalb des Repos.
.DESCRIPTION
    Gibt nur öffentliche Werte und Kennungen aus, nie private. Ablauf und Hintergrund: docs/wissen/anbieter-schluessel.md.
    Windows hat kein Arbeitsspeicher-Dateisystem: Der Ausgabeordner sollte auf einem verschlüsselten Volumen liegen
    (BitLocker oder VeraCrypt), denn Löschen auf einer SSD ist nicht sicher.
.EXAMPLE
    scripts\anbieter-schluessel-erzeugen.ps1 -Ausgabe D:\Tresor\schluessel
.EXAMPLE
    scripts\anbieter-schluessel-erzeugen.ps1 -Loeschen D:\Tresor\schluessel
#>
[CmdletBinding()]
param(
    [string]$Ausgabe,
    [string]$Loeschen
)
$ErrorActionPreference = 'Stop'

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path.TrimEnd('\')
$signer = Join-Path $repo 'src\HaelpMi.UpdateSigner'

function Stop-Mit([string]$Text) { Write-Error "Abbruch: $Text"; exit 1 }
function Test-ImRepo([string]$Pfad) {
    $voll = [IO.Path]::GetFullPath($Pfad).TrimEnd('\')
    return ($voll + '\').StartsWith($repo + '\', [StringComparison]::OrdinalIgnoreCase)
}

# Fail-closed: Private Schlüssel nie in der Umgebung von KI-Agenten erzeugen (sie könnten sie lesen).
if ($env:HAELPMI_SCHLUESSEL_NUR_TEST -ne '1') {
    $agentenPfade = '/home/claude', '/var/lib/leitstand', '/opt/HaelpMi'
    $orte = @($HOME, $env:USERPROFILE, $env:HOME, (Get-Location).Path, $repo) | Where-Object { $_ }
    foreach ($ort in $orte) {
        foreach ($muster in $agentenPfade) {
            if (([string]$ort).Replace('\', '/').StartsWith($muster)) { Stop-Mit "$ort gehört zur Agenten-Umgebung. Nur aus einem frischen Checkout im eigenen Benutzerprofil ausführen (docs/wissen/anbieter-schluessel.md)." }
        }
    }
    $benutzer = [Environment]::UserName
    if ($benutzer -match '^(claude|leitstand)') { Stop-Mit "Läuft als KI-Agent-Benutzer ($benutzer). Private Schlüssel nie hier erzeugen." }
}

if ($Loeschen) {
    $ordner = [IO.Path]::GetFullPath($Loeschen)
    if (-not (Test-Path -LiteralPath $ordner -PathType Container)) { Stop-Mit "$ordner ist kein Ordner." }
    if (Test-ImRepo $ordner) { Stop-Mit 'Der Ordner liegt im Repo.' }
    if (Get-ChildItem -LiteralPath $ordner -Force | Where-Object { $_.PSIsContainer }) { Stop-Mit 'Im Ordner liegt ein Unterordner; bitte von Hand prüfen.' }
    Remove-Item -LiteralPath $ordner -Recurse -Force
    Write-Host "Gelöscht: $ordner (auf einer SSD nicht sicher; deshalb gehört der Ordner auf ein verschlüsseltes Volumen, das danach entfernt wird.)"
    exit 0
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { Stop-Mit 'Das .NET SDK (dotnet) fehlt.' }
if (-not $Ausgabe) {
    $Ausgabe = Join-Path ([IO.Path]::GetTempPath()) ('haelpmi-schluessel-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
    Write-Warning 'Standardordner unter %TEMP%: nicht verschlüsselt. Besser -Ausgabe auf einem verschlüsselten Volumen angeben.'
}
$Ausgabe = [IO.Path]::GetFullPath($Ausgabe)
if (Test-ImRepo $Ausgabe) { Stop-Mit "Der Ausgabeordner liegt im Repo ($repo). Private Schlüssel gehören nie dorthin." }
if (Test-Path -LiteralPath $Ausgabe) {
    if (-not (Test-Path -LiteralPath $Ausgabe -PathType Container)) { Stop-Mit "$Ausgabe existiert und ist kein Ordner." }
    if (Get-ChildItem -LiteralPath $Ausgabe -Force) { Stop-Mit "$Ausgabe ist nicht leer. Bitte einen neuen, leeren Ordner angeben." }
} else {
    New-Item -ItemType Directory -Path $Ausgabe | Out-Null
}

# Nur der aktuelle Benutzer darf den Ordner lesen (Vererbung abschalten, andere Einträge entfernen).
$acl = New-Object Security.AccessControl.DirectorySecurity
$acl.SetAccessRuleProtection($true, $false)
$ich = [Security.Principal.WindowsIdentity]::GetCurrent().User
$acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($ich, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')))
Set-Acl -LiteralPath $Ausgabe -AclObject $acl

function New-Paar([string]$Name) {
    $meldung = & dotnet run --project $signer -c Release -- genkey (Join-Path $Ausgabe "$Name-privat.txt") (Join-Path $Ausgabe "$Name-oeffentlich.txt")
    if ($LASTEXITCODE -ne 0) { Stop-Mit "Erzeugen von $Name fehlgeschlagen." }
    $zeile = $meldung | Where-Object { $_ -like 'Kennung: *' } | Select-Object -First 1
    if (-not $zeile) { Stop-Mit "Keine Kennung für $Name erhalten." }
    return $zeile.Substring('Kennung: '.Length)
}
$kennungUpdate = New-Paar 'update'
$kennungReserve = New-Paar 'reserve'

$oeffUpdate = (Get-Content -LiteralPath (Join-Path $Ausgabe 'update-oeffentlich.txt') -Raw).Trim()
$oeffReserve = (Get-Content -LiteralPath (Join-Path $Ausgabe 'reserve-oeffentlich.txt') -Raw).Trim()

@"

Zwei Schlüsselpaare erzeugt in: $Ausgabe
Die privaten Dateien (update-privat.txt, reserve-privat.txt) werden nie ausgegeben.

Öffentliche Werte und Kennungen (diese an die Entwicklung zurückmelden):
  Update  öffentlich: $oeffUpdate
  Update  Kennung:    $kennungUpdate
  Reserve öffentlich: $oeffReserve
  Reserve Kennung:    $kennungReserve

Jetzt, in dieser Reihenfolge:
  1. Update-Schlüssel: In Vaultwarden eine sichere Notiz „HälpMi InstallCreator – Update-Schlüssel“ anlegen mit den Feldern
     privat (Inhalt von update-privat.txt, in einem Editor öffnen und kopieren) und oeffentlich (Inhalt von update-oeffentlich.txt).
  2. Reserveschlüssel: reserve-privat.txt auf zwei verschlüsselte Datenträger an getrennten Orten kopieren, nicht in Vaultwarden.
     Auf jedem Datenträger prüfen, dass die Datei lesbar ist (gleiche Größe wie das Original).
  3. Erst danach löschen:
       scripts\anbieter-schluessel-erzeugen.ps1 -Loeschen $Ausgabe
     Löschen auf einer SSD ist nicht sicher: Der Ordner gehört auf ein verschlüsseltes Volumen, das danach entfernt wird.
  4. Öffentliche Werte an die Entwicklung melden. Die öffentlichen Dateien sind unkritisch.
"@ | Write-Host
