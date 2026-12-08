<#
.SYNOPSIS
    Prüft mit echtem Inno Setup, dass Schlüssel und Passwort nur verschlüsselt und nur als Datei in die Installer kommen
    (installer/HaelpMiBaudaten.iss.inc).

.DESCRIPTION
    Kompiliert beide Installer-Skripte vollständig, aber mit leerer Nutzlast: erlaubte Aufrufe müssen gelingen, verbotene
    mit der passenden Meldung abbrechen. Danach packt ein kleiner Prüf-Installer mit derselben Einbindung die Dateien aus:
    mit dem richtigen Passwort unverändert, mit einem falschen gar nicht. Alle Schlüssel sind Zufallsbytes.

.PARAMETER Iscc
    Pfad zu ISCC.exe.
#>
param([Parameter(Mandatory)] [string] $Iscc)
$ErrorActionPreference = 'Stop'

$installer = Join-Path (Split-Path $PSScriptRoot) 'installer'
$arbeit = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) "baudaten-pruefung-$([guid]::NewGuid().ToString('N'))")
$baudaten = New-Item -ItemType Directory -Path (Join-Path $arbeit 'bau daten')
$ausgabe = Join-Path $arbeit 'ausgabe'
$passwort = -join (1..20 | ForEach-Object { [char](Get-Random -Minimum 97 -Maximum 123) })
$dateien = 'kundenwurzel.cer', 'vertrauensliste.bin', 'beitritt-user.cer', 'beitritt-user.p8', 'beitritt-admin.cer', 'beitritt-admin.p8'
foreach ($datei in $dateien) { [IO.File]::WriteAllBytes((Join-Path $baudaten $datei), [Security.Cryptography.RandomNumberGenerator]::GetBytes(200)) }
$passwortDatei = Join-Path $baudaten 'passwort.txt'
[IO.File]::WriteAllText($passwortDatei, $passwort)

foreach ($platzhalter in 'payload\HaelpMi.Agent.exe', 'UserInstallerPayload\HaelpMi-User-Setup.exe') {
    $pfad = Join-Path $installer $platzhalter
    if (Test-Path -LiteralPath $pfad) { throw "$pfad gibt es schon. Die Prüfung braucht eine saubere Arbeitskopie." }
    New-Item -ItemType Directory -Force -Path (Split-Path $pfad) | Out-Null
    Set-Content -LiteralPath $pfad -Value 'Platzhalter'
}

function Kompilieren([string] $Skript, [string[]] $Argumente) {
    $text = & $Iscc @Argumente "/O$ausgabe" (Join-Path $installer $Skript) 2>&1 | Out-String
    if ($text.Contains($passwort)) { throw "$Skript $Argumente`: ISCC gibt das Passwort aus." }
    [pscustomobject]@{ Ok = $LASTEXITCODE -eq 0; Text = $text }
}

function Gelingt([string] $Skript, [string[]] $Argumente) {
    $ergebnis = Kompilieren $Skript $Argumente
    if (-not $ergebnis.Ok) { throw "$Skript $Argumente sollte gelingen:`n$($ergebnis.Text)" }
    Write-Host "OK: $Skript $Argumente"
}

function BrichtAb([string] $Skript, [string[]] $Argumente, [string] $Meldung) {
    $ergebnis = Kompilieren $Skript $Argumente
    if ($ergebnis.Ok) { throw "$Skript $Argumente wurde gebaut statt abgebrochen." }
    if (-not $ergebnis.Text.Contains($Meldung)) { throw "$Skript $Argumente brach aus einem anderen Grund ab:`n$($ergebnis.Text)" }
    Write-Host "OK (abgebrochen): $Skript $Argumente"
}

$kunde = "/DCustomerGroupId=$([guid]::NewGuid())", '/DIsTestInstaller=false'
$mitDaten = "/DBaudaten=$baudaten"

Gelingt 'HaelpMi.iss' ($kunde + $mitDaten)
Gelingt 'HaelpMi-Admin.iss' ($kunde + $mitDaten)
Gelingt 'HaelpMi.iss' @()
Gelingt 'HaelpMi-Admin.iss' @('/DTestOhnePasswort')

BrichtAb 'HaelpMi-Admin.iss' @() 'Admin-Installer ohne Passwort'
BrichtAb 'HaelpMi-Admin.iss' ($kunde + '/DTestOhnePasswort') 'ohne /DBaudaten'
BrichtAb 'HaelpMi.iss' $kunde 'ohne /DBaudaten'
BrichtAb 'HaelpMi-Admin.iss' @($mitDaten, '/DTestOhnePasswort') 'schließen sich aus'
BrichtAb 'HaelpMi-Admin.iss' @($mitDaten, '/DInstallerPassword=beliebig') 'gibt es nicht mehr'
[IO.File]::WriteAllText($passwortDatei, 'zu kurz')
BrichtAb 'HaelpMi-Admin.iss' @($mitDaten) 'zu kurz'
Remove-Item -LiteralPath $passwortDatei
BrichtAb 'HaelpMi-Admin.iss' @($mitDaten) 'passwort.txt fehlt'
[IO.File]::WriteAllText($passwortDatei, $passwort)

# Neben den echten Skripten, damit #include wie dort auflöst.
$pruefSkript = Join-Path $installer 'ci-baudaten.iss'
Set-Content -LiteralPath $pruefSkript -Encoding utf8 -Value (@'
#define IsTestInstaller "true"
#define HaelpMiAdminInstall
#include "HaelpMiBaudaten.iss.inc"
[Setup]
AppName=Baudatenpruefung
AppVersion=1
CreateAppDir=no
Uninstallable=no
PrivilegesRequired=lowest
OutputBaseFilename=ci-baudaten
Password={#AdminPasswort}
Encryption=yes
[Code]
procedure Auspacken(Name: String);
begin
  ExtractTemporaryFile(Name);
  if not CopyFile(ExpandConstant('{tmp}\') + Name, ExpandConstant('{param:Ziel}\') + Name, True) then
    RaiseException('Nicht kopiert: ' + Name);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
  begin
'@ + "`n" + (($dateien | ForEach-Object { "    Auspacken('$_');" }) -join "`n") + "`n  end;`nend;`n")
Gelingt 'ci-baudaten.iss' @($mitDaten)

function Ausfuehren([string] $MitPasswort) {
    $ziel = New-Item -ItemType Directory -Path (Join-Path $arbeit ([guid]::NewGuid().ToString('N')))
    $p = Start-Process (Join-Path $ausgabe 'ci-baudaten.exe') -PassThru -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', "/PASSWORD=$MitPasswort", "/Ziel=`"$ziel`""
    if (-not $p.WaitForExit(60000)) { $p.Kill($true); throw 'Der Prüf-Installer beendet sich nicht.' }
    [pscustomobject]@{ ExitCode = $p.ExitCode; Ziel = $ziel; Dateien = @(Get-ChildItem -LiteralPath $ziel) }
}

$richtig = Ausfuehren $passwort
if ($richtig.ExitCode) { throw "Mit richtigem Passwort endete der Prüf-Installer mit $($richtig.ExitCode)." }
foreach ($datei in $dateien) {
    if ((Get-FileHash (Join-Path $richtig.Ziel $datei)).Hash -ne (Get-FileHash (Join-Path $baudaten $datei)).Hash) { throw "$datei kam verändert an." }
}
$falsch = Ausfuehren 'falsch'
if (-not $falsch.ExitCode -or $falsch.Dateien.Count) { throw "Mit falschem Passwort: Exit-Code $($falsch.ExitCode), $($falsch.Dateien.Count) Dateien ausgepackt." }
Write-Host 'OK: Schlüssel nur mit richtigem Passwort lesbar'

# Ein erwarteter Abbruch hinterlässt einen Exit-Code ungleich 0, den der Runner sonst übernimmt.
exit 0
