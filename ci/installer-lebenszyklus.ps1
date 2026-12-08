<#
.SYNOPSIS
    Installiert, repariert und deinstalliert echte Installer mit Wegwerfschlüsseln und prüft Schlüssel, Ausweise und Rechte.

.DESCRIPTION
    Verändert das System (Programme, Schlüsselspeicher, lokale Konten): nur auf einem Wegwerf-Runner mit Administratorrechten.
    Ergänzt die E2E-Fälle, ersetzt sie nicht: Alles läuft still, der Assistent wird hier nicht bedient.
#>
param(
    [Parameter(Mandatory)] [string] $UserInstaller,
    [Parameter(Mandatory)] [string] $AdminInstaller,
    [Parameter(Mandatory)] [string] $PasswortDatei,
    [Parameter(Mandatory)] [string] $Protokolle
)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Nur in der CI: Das Skript verändert das System.' }

$app = Join-Path $env:ProgramFiles 'HaelpMi'
$daten = Join-Path $env:ProgramData 'HaelpMi'
$passwort = (Get-Content -LiteralPath $PasswortDatei -Raw).Trim()
$geraeteName = 'HaelpMi.Geraeteschluessel'
$adminName = 'HaelpMi.Adminschluessel'
$anbieter = [Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider
$maschine = [Security.Cryptography.CngKeyOpenOptions]::MachineKey
New-Item -ItemType Directory -Force -Path $Protokolle, $daten | Out-Null

function Pruefe([bool] $Bedingung, [string] $Text) {
    if (-not $Bedingung) { throw "FEHLER: $Text" }
    Write-Host "OK: $Text"
}
function Starte([string] $Schritt, [string] $Exe, [string[]] $Argumente, [int] $Erwartet) {
    $log = Join-Path $Protokolle "$Schritt.log"
    $p = Start-Process $Exe -PassThru -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $Argumente)
    if (-not $p.WaitForExit(300000)) { $p.Kill($true); throw "$Schritt`: nach 5 min nicht fertig" }
    if ($p.ExitCode -ne $Erwartet) { Get-Content -LiteralPath $log -Tail 60; throw "$Schritt`: Exit-Code $($p.ExitCode), erwartet $Erwartet" }
    $text = Get-Content -LiteralPath $log -Raw
    # Die Kommandozeile samt /PASSWORD schreibt Inno Setup selbst ins Log (docs/betrieb.md).
    $eigene = ($text -split "`n" | Where-Object { $_ -notmatch 'Setup command line: ' }) -join "`n"
    if ($eigene.Contains($passwort)) { throw "$Schritt`: Das Setup-Log enthält das Passwort." }
    Write-Host "OK: $Schritt (Exit-Code $Erwartet)"
    $text
}
function Schluessel([string] $Name) {
    if (-not [Security.Cryptography.CngKey]::Exists($Name, $anbieter, $maschine)) { return $null }
    $k = [Security.Cryptography.CngKey]::Open($Name, $anbieter, $maschine)
    try { [Convert]::ToHexString($k.Export([Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob)) } finally { $k.Dispose() }
}
function Ausweise { Get-Content -LiteralPath "$app\ausweise.json" -Raw | ConvertFrom-Json }
function KeineBeitrittsschluessel {
    $orte = $app, $daten, $env:TEMP, "$env:SystemRoot\Temp"
    $reste = @(Get-ChildItem -LiteralPath $orte -Recurse -Force -Filter '*.p8' -ErrorAction SilentlyContinue)
    Pruefe ($reste.Count -eq 0) "kein Beitrittsschlüssel auf dem PC $($reste.FullName)"
}

# Standardnutzer: einer bekommt das Dashboard, der andere nicht.
$kennwort = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(18)) + 'aA1!'
$sicher = [Security.SecureString]::new()
$kennwort.ToCharArray() | ForEach-Object { $sicher.AppendChar($_) }
foreach ($name in 'hm-dashboard', 'hm-größe') {
    New-LocalUser -Name $name -Password $sicher | Out-Null
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member $name
}
$kontoSid = (Get-LocalUser 'hm-dashboard').SID.Value

# Versucht als Standardnutzer zu signieren und den Schlüssel zu exportieren: 0 = signiert, kein Export; 2 = exportiert; 3 = kein Zugriff.
$probe = Join-Path $env:PUBLIC 'hm-probe.ps1'
Set-Content -LiteralPath $probe -Encoding utf8 -Value @'
param([string] $Name)
try {
    $k = [Security.Cryptography.CngKey]::Open($Name, [Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider, [Security.Cryptography.CngKeyOpenOptions]::MachineKey)
    [void] [Security.Cryptography.ECDsaCng]::new($k).SignData([byte[]](1, 2, 3))
} catch { exit 3 }
try { [void] $k.Export([Security.Cryptography.CngKeyBlobFormat]::EccPrivateBlob); exit 2 } catch { exit 0 }
'@
function AlsNutzer([string] $Nutzer, [string] $Name) {
    $p = Start-Process "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -PassThru -Credential ([pscredential]::new("$env:COMPUTERNAME\$Nutzer", $sicher)) `
        -WorkingDirectory $env:PUBLIC -ArgumentList '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $probe, $Name
    if (-not $p.WaitForExit(60000)) { throw "Probe als $Nutzer hängt" }
    $p.ExitCode
}

# Bestand: Geräte-ID, Lizenz und Konfiguration wie nach einer älteren Version, ohne Programmordner.
$geraeteId = [guid]::NewGuid().ToString()
Set-Content -LiteralPath "$daten\settings.json" -Encoding utf8NoBOM -Value (@{
        DeviceId = $geraeteId; ComputerName = $env:COMPUTERNAME; RoomName = 'Büro'; RoomNumber = '1'; IncomingSoundId = 'ton-1'
        Role = 0; CustomerGroupId = [guid]::NewGuid().ToString(); AppliedConfigVersion = 0; FirstRunCompleted = $true
    } | ConvertTo-Json)
Set-Content -LiteralPath "$daten\bestand.txt" -Value 'bleibt'

# --- User-Installation ---
$text = Starte '01-user' $UserInstaller @() 0
# Steht nur im Log, wenn die Dateien schon vor dem Ende des Installers fehlen.
Pruefe ($text.Contains('Beitrittsschlüssel entfernt.')) 'Beitrittsschlüssel gleich nach Gebrauch gelöscht'
$geraet = Schluessel $geraeteName
Pruefe ($null -ne $geraet) 'Geräteschlüssel angelegt'
Pruefe ($null -eq (Schluessel $adminName)) 'kein Admin-Schlüssel auf einem User-PC'
Pruefe ($null -eq (Ausweise).Admin) 'kein Admin-Ausweis auf einem User-PC'
Pruefe ((Get-Content "$app\deployment.json" -Raw | ConvertFrom-Json).KundenwurzelHex -match '^30[0-9A-Fa-f]+$') 'Kundenwurzel in deployment.json'
Pruefe ((Get-Content "$daten\settings.json" -Raw | ConvertFrom-Json).DeviceId -eq $geraeteId) 'Geräte-ID unverändert'
KeineBeitrittsschluessel
foreach ($nutzer in 'hm-dashboard', 'hm-größe') { Pruefe ((AlsNutzer $nutzer $geraeteName) -eq 0) "$nutzer kann mit dem Geräteschlüssel signieren, ihn aber nicht exportieren" }

# --- Admin-Installation darüber, mit bestätigtem Konto ---
$konto = "/KONTO=$env:COMPUTERNAME\hm-dashboard"
$null = Starte '02-admin' $AdminInstaller @("/PASSWORD=$passwort", $konto) 0
$admin = Schluessel $adminName
Pruefe ($null -ne $admin) 'Admin-Schlüssel angelegt'
Pruefe ((Schluessel $geraeteName) -eq $geraet) 'Geräteschlüssel bleibt beim Wechsel User → Admin'
Pruefe ((Get-Content "$app\installed-by.json" -Raw | ConvertFrom-Json).InstallingUserSid -eq $kontoSid) 'Dashboard an die SID des bestätigten Kontos gebunden'
Pruefe ((AlsNutzer 'hm-dashboard' $adminName) -eq 0) 'das bestätigte Konto kann mit dem Admin-Schlüssel signieren, ihn aber nicht exportieren'
Pruefe ((AlsNutzer 'hm-größe' $adminName) -eq 3) 'ein anderer Standardnutzer kann den Admin-Schlüssel nicht nutzen'
KeineBeitrittsschluessel

# --- Reparatur: ohne Kontoangabe bleibt das bestätigte Konto ---
$vorher = Get-Content "$app\ausweise.json" -Raw
$null = Starte '03-reparatur' $AdminInstaller @("/PASSWORD=$passwort") 0
Pruefe ((Schluessel $geraeteName) -eq $geraet -and (Schluessel $adminName) -eq $admin) 'Reparatur behält beide Schlüssel'
Pruefe ((Get-Content "$app\ausweise.json" -Raw) -eq $vorher) 'Reparatur behält beide Ausweise'
Pruefe ((Get-Content "$app\installed-by.json" -Raw | ConvertFrom-Json).InstallingUserSid -eq $kontoSid) 'Reparatur behält das Konto'

# --- Kontowechsel ---
$null = Starte '04-kontowechsel' $AdminInstaller @("/PASSWORD=$passwort", "/KONTO=$env:COMPUTERNAME\hm-größe") 0
Pruefe ((AlsNutzer 'hm-größe' $adminName) -eq 0 -and (AlsNutzer 'hm-dashboard' $adminName) -eq 3) 'nach dem Kontowechsel zählt nur das neue Konto'

# --- Beschädigte settings.json darf den Entzug nicht verhindern ---
$gut = [IO.File]::ReadAllBytes("$daten\settings.json")
Get-Process HaelpMi.* -ErrorAction SilentlyContinue | Stop-Process -Force
Set-Content -LiteralPath "$daten\settings.json" -Value '{ kaputt'
$text = Starte '04b-settings-kaputt' $AdminInstaller @("/PASSWORD=$passwort", $konto) 20
Pruefe ($text.Contains('Bitte diese Datei löschen')) 'Meldung nennt den Lösungsweg'
Pruefe ((AlsNutzer 'hm-größe' $adminName) -eq 3 -and (AlsNutzer 'hm-dashboard' $adminName) -eq 0) 'Kontowechsel wirkt trotz beschädigter settings.json'
Get-Process HaelpMi.* -ErrorAction SilentlyContinue | Stop-Process -Force
[IO.File]::WriteAllBytes("$daten\settings.json", $gut)

# --- Abbrüche mit Lösungsweg ---
$text = Starte '05-falscher-ordner' $AdminInstaller @("/PASSWORD=$passwort", '/DIR="C:\HaelpMi"') 1
Pruefe ($text.Contains('ist nicht erlaubt')) '/DIR außerhalb des festen Ordners wird abgelehnt'
$uninstall = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1'
$pfad = (Get-ItemProperty $uninstall).'Inno Setup: App Path'
Pruefe ($pfad -eq $app) "installiert in $app"
$alt = (New-Item -ItemType Directory -Force 'C:\HaelpMi-alt').FullName
Set-ItemProperty $uninstall 'Inno Setup: App Path' $alt
$text = Starte '06-anderer-ort' $UserInstaller @() 1
Pruefe ($text.Contains("ist in $alt installiert")) 'Bestand an anderem Ort bricht ab'
Set-ItemProperty $uninstall 'Inno Setup: App Path' $pfad
$text = Starte '07-unbekanntes-konto' $AdminInstaller @("/PASSWORD=$passwort", '/KONTO=gibt-es-nicht') 1
Pruefe ($text.Contains('wurde nicht gefunden')) 'ein unbekanntes Konto wird abgelehnt'
& icacls.exe $app /grant '*S-1-5-32-545:(OI)(CI)M' | Out-Null
# 7 = Abbruch in PrepareToInstall, vor dem Kopieren.
$text = Starte '08-offener-ordner' $UserInstaller @() 7
Pruefe ($text.Contains('prüfen -> Rückgabecode 3')) 'ein für Nutzer beschreibbarer Programmordner wird erkannt'
KeineBeitrittsschluessel

# Ein gesperrter Unterordner lässt die Prüfung scheitern; auch dann darf nichts installiert werden.
$gesperrt = (New-Item -ItemType Directory "$app\gesperrt").FullName
& icacls.exe $app /reset | Out-Null
& icacls.exe $gesperrt /deny '*S-1-1-0:(RD)' | Out-Null
$text = Starte '08-gesperrter-unterordner' $UserInstaller @() 7
Pruefe ($text -match 'prüfen -> Rückgabecode [^0]') 'eine gescheiterte Ordnerprüfung bricht ab'
& icacls.exe $gesperrt /reset | Out-Null
Remove-Item $gesperrt

# --- Gehört der Ordner dem installierenden Administrator persönlich, stellt der Installer den Standard her ---
& icacls.exe $app /setowner "$env:USERDOMAIN\$env:USERNAME" /T /Q | Out-Null
$null = Starte '08a-besitzer' $AdminInstaller @("/PASSWORD=$passwort", $konto) 0
Pruefe (@('HaelpMi.Agent.exe', 'ausweise.json', 'unins000.dat' | Where-Object { (Get-Acl "$app\$_").GetOwner([Security.Principal.SecurityIdentifier]).Value -ne 'S-1-5-32-544' }).Count -eq 0) 'Besitzer ist wieder die Gruppe Administratoren'

# --- Migration: Admin-Installation im Format von 0.46.1 (nur der Name, keine Ausweise), still ohne Kontoangabe ---
Remove-Item "$app\ausweise.json", "$app\vertrauensliste.bin"
foreach ($name in $geraeteName, $adminName) { [Security.Cryptography.CngKey]::Open($name, $anbieter, $maschine).Delete() }
$alteAngaben = Get-Content "$app\deployment.json" -Raw | ConvertFrom-Json
$alteAngaben.Role = 1
Set-Content "$app\deployment.json" -Encoding utf8NoBOM -Value ($alteAngaben | Select-Object CustomerGroupId, CustomerNumber, Role, IsTestInstaller, LicensePublicKeyHex | ConvertTo-Json)
Set-Content "$app\installed-by.json" -Encoding utf8NoBOM -Value "{`r`n  `"InstallingUserName`": `"hm-größe`"`r`n}"
$bestand = (Get-FileHash "$daten\bestand.txt").Hash
$null = Starte '08b-migration' $AdminInstaller @("/PASSWORD=$passwort") 0
$geraet = Schluessel $geraeteName
Pruefe ($null -ne $geraet -and $null -ne (Schluessel $adminName) -and $null -ne (Ausweise).Admin) 'Migration legt Schlüssel und Ausweise an'
Pruefe ((Get-Content "$app\installed-by.json" -Raw | ConvertFrom-Json).InstallingUserSid -eq (Get-LocalUser 'hm-größe').SID.Value) 'Migration behält die bisherige Person, jetzt mit SID'
Pruefe ((Get-Content "$daten\settings.json" -Raw | ConvertFrom-Json).DeviceId -eq $geraeteId -and (Get-FileHash "$daten\bestand.txt").Hash -eq $bestand) 'Migration behält Geräte-ID und Daten'

# --- Wechsel Admin → User entfernt den Admin-Schlüssel ---
$null = Starte '09-admin-zu-user' $UserInstaller @() 0
Pruefe ($null -eq (Schluessel $adminName) -and $null -eq (Ausweise).Admin) 'Admin-Schlüssel und Admin-Ausweis nach dem Wechsel zu User entfernt'
Pruefe ((Schluessel $geraeteName) -eq $geraet) 'Geräteschlüssel bleibt beim Wechsel Admin → User'
Pruefe (-not (Test-Path "$app\HaelpMi-User-Setup.exe")) 'eingebetteter User-Installer beim Wechsel zu User entfernt'
Pruefe (Test-Path "$daten\bestand.txt") 'Datenordner unverändert'

# --- Deinstallation (still entfernt immer auch die Daten) ---
$null = Starte '10-admin' $AdminInstaller @("/PASSWORD=$passwort", $konto) 0
$null = Starte '11-deinstallation' "$app\unins000.exe" @() 0
# Der Deinstaller arbeitet in einer Kopie weiter, nachdem der gestartete Prozess beendet ist.
$bis = (Get-Date).AddMinutes(2)
while (((Test-Path $app) -or (Test-Path $daten)) -and (Get-Date) -lt $bis) { Start-Sleep 1 }
Pruefe ($null -eq (Schluessel $geraeteName) -and $null -eq (Schluessel $adminName)) 'beide Schlüssel nach der Deinstallation entfernt'
Pruefe (-not (Test-Path $app) -and -not (Test-Path $daten)) 'Programm- und Datenordner entfernt'
exit 0
