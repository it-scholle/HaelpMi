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
    [Parameter(Mandatory)] [string] $UpdateInstaller,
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
    if ($text.Contains($passwort)) { throw "$Schritt`: Das Setup-Log enthält das Passwort." }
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

# Startet einen Installer als SYSTEM, wie es später der Update-Dienst tut (Sitzung 0, eigenes Profil). Liefert den Exit-Code.
function AlsSystem([string] $Schritt, [string] $Exe, [string[]] $Argumente) {
    $log = Join-Path $Protokolle "$Schritt.log"
    $ergebnis = Join-Path $Protokolle "$Schritt.exitcode"
    Remove-Item -LiteralPath $ergebnis -ErrorAction SilentlyContinue
    $text = (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"") + $Argumente) -join ' '
    $skript = "`$p = Start-Process -FilePath '$Exe' -ArgumentList '$text' -Wait -PassThru; Set-Content -LiteralPath '$ergebnis' -Value `$p.ExitCode"
    $kodiert = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($skript))
    $aktion = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $kodiert"
    Register-ScheduledTask -TaskName "hm-$Schritt" -Action $aktion -User 'SYSTEM' -RunLevel Highest -Force | Out-Null
    try {
        Start-ScheduledTask -TaskName "hm-$Schritt"
        $bis = (Get-Date).AddMinutes(5)
        while (-not (Test-Path -LiteralPath $ergebnis) -and (Get-Date) -lt $bis) { Start-Sleep 1 }
        if (-not (Test-Path -LiteralPath $ergebnis)) { throw "$Schritt`: als SYSTEM nach 5 min nicht fertig" }
    } finally {
        Unregister-ScheduledTask -TaskName "hm-$Schritt" -Confirm:$false -ErrorAction SilentlyContinue
    }
    [int](Get-Content -LiteralPath $ergebnis -Raw).Trim()
}
function Protokoll([string] $Schritt) { Get-Content -LiteralPath (Join-Path $Protokolle "$Schritt.log") -Raw }

# Lizenztexte Dritter (#396): im Programmordner, byteweise die Dateien aus dem Repo (Hinweispflicht von MIT/BSD/Apache).
$repoWurzel = Split-Path -Parent $PSScriptRoot
function PruefeLizenzen([string] $Wo) {
    $erwartet = @{
        'THIRD-PARTY-NOTICES.txt'            = Join-Path $repoWurzel 'THIRD-PARTY-NOTICES'
        'THIRD-PARTY-NOTICES-dotnet.txt'     = Join-Path $repoWurzel 'installer\lizenzen\THIRD-PARTY-NOTICES-dotnet.txt'
    }
    foreach ($name in $erwartet.Keys) {
        $ziel = Join-Path $app "Lizenzen\$name"
        Pruefe (Test-Path -LiteralPath $ziel) "$Wo`: $name liegt in Lizenzen"
        Pruefe ((Get-FileHash -LiteralPath $ziel).Hash -eq (Get-FileHash -LiteralPath $erwartet[$name]).Hash) "$Wo`: $name ist die Datei aus dem Repo"
    }
}

# Update-Dienst und sein Ordner (#346). Namen wie in installer/HaelpMiKonstanten.iss.inc.
$dienstName = 'HaelpMiUpdateService'
$updateOrdner = Join-Path $env:ProgramFiles 'HaelpMi-Update'
$dienstExe = Join-Path $app 'HaelpMi.UpdateService.exe'
function DienstWmi { Get-CimInstance Win32_Service -Filter "Name='$dienstName'" }
function WarteBisDienstLaeuft {
    $bis = (Get-Date).AddSeconds(60)
    while ((Get-Date) -lt $bis) {
        if ((Get-Service $dienstName -ErrorAction SilentlyContinue).Status -eq 'Running') { return $true }
        Start-Sleep 1
    }
    # Ohne Hinweis auf die Ursache wäre ein Dienst, der nach dem Start wieder verschwindet, nur „läuft nicht“.
    Write-Host "DIAGNOSE: Zustand $((Get-Service $dienstName -ErrorAction SilentlyContinue).Status)"
    foreach ($datei in 'service.log', 'audit.log', 'crash.log') {
        $pfad = Join-Path $updateOrdner $datei
        if (Test-Path -LiteralPath $pfad) { Write-Host "DIAGNOSE $datei`:"; Get-Content -LiteralPath $pfad -Tail 25 | Write-Host }
    }
    Get-WinEvent -FilterHashtable @{ LogName = 'System', 'Application'; StartTime = (Get-Date).AddMinutes(-3) } -ErrorAction SilentlyContinue |
        Where-Object { $_.Message -match 'HaelpMi|Update-Dienst' } | Select-Object -First 8 | ForEach-Object { Write-Host "DIAGNOSE Ereignis $($_.ProviderName) $($_.Id): $($_.Message -replace '\s+', ' ')" }
    Get-ChildItem -LiteralPath $updateOrdner -Force -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "DIAGNOSE Datei $($_.Name) $($_.Length)" }
    Get-ChildItem -LiteralPath "$daten\*.log" -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "DIAGNOSE Datei im Datenordner $($_.Name)"; Get-Content -LiteralPath $_.FullName -Tail 15 | Write-Host }
    $false
}
# Wie der Helfer vor einem Update: Dienst anhalten, damit seine Datei ersetzt werden kann.
function HalteDienstAn {
    Stop-Service $dienstName -ErrorAction Stop
    (Get-Service $dienstName).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(60))
}
function PruefeDienst([string] $Wo) {
    $d = DienstWmi
    Pruefe ($null -ne $d) "$Wo`: Update-Dienst ist registriert"
    Pruefe ($d.StartName -eq 'LocalSystem') "$Wo`: Update-Dienst läuft als SYSTEM"
    Pruefe ($d.StartMode -eq 'Auto') "$Wo`: Update-Dienst startet automatisch"
    Pruefe ($d.PathName.Trim('"') -eq $dienstExe) "$Wo`: Dienst zeigt auf die Datei im Programmordner ($($d.PathName))"
    Pruefe (WarteBisDienstLaeuft) "$Wo`: Update-Dienst läuft"
    $dienstPid = (DienstWmi).ProcessId
    Pruefe ($dienstPid -gt 0) "$Wo`: Dienstprozess hat eine Prozess-ID"
    # Windows vergibt Prozess-IDs schnell wieder; erst die ID zusammen mit der Startzeit kennzeichnet einen Prozess eindeutig.
    $dienstProzess = "$dienstPid@" + (Get-Process -Id $dienstPid -ErrorAction Stop).StartTime.ToUniversalTime().ToString('o')
    # Der Dienst legt seinen Pipe-Server beim Start an; ohne sie wäre er gestartet, aber nutzlos.
    $bis = (Get-Date).AddSeconds(30)
    while (-not ([IO.Directory]::GetFiles('\\.\pipe\') -contains '\\.\pipe\HaelpMi.UpdateService.Ipc') -and (Get-Date) -lt $bis) { Start-Sleep 1 }
    Pruefe ([IO.Directory]::GetFiles('\\.\pipe\') -contains '\\.\pipe\HaelpMi.UpdateService.Ipc') "$Wo`: die Pipe des Dienstes ist da"
    $dienstProzess
}
# Im Ordner des Dienstes dürfen nur SYSTEM und Administratoren Rechte haben, auch an seinen Dateien.
function PruefeUpdateOrdner([string] $Wo) {
    Pruefe (Test-Path -LiteralPath $updateOrdner) "$Wo`: Ordner HaelpMi-Update vorhanden"
    $erlaubt = 'S-1-5-18', 'S-1-5-32-544'
    $fremde = @(@(Get-Item -LiteralPath $updateOrdner -Force) + @(Get-ChildItem -LiteralPath $updateOrdner -Recurse -Force) | ForEach-Object {
            $acl = Get-Acl -LiteralPath $_.FullName
            $systemDarf = @($acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier]) | Where-Object { $_.IdentityReference.Value -eq 'S-1-5-18' -and $_.AccessControlType -eq 'Allow' }).Count -gt 0
            if (-not $systemDarf) { "$($_.FullName): SYSTEM hat keinen Zugriff" }
            if ($erlaubt -notcontains $acl.GetOwner([Security.Principal.SecurityIdentifier]).Value) { "$($_.FullName): Besitzer" }
            foreach ($r in $acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])) {
                if ($erlaubt -notcontains $r.IdentityReference.Value) { "$($_.FullName): $($r.IdentityReference.Value)" }
            }
        })
    Pruefe ($fremde.Count -eq 0) "$Wo`: HaelpMi-Update gehört nur SYSTEM und Administratoren $($fremde -join '; ')"
    Pruefe (-not (Get-Item -LiteralPath $updateOrdner -Force).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) "$Wo`: HaelpMi-Update ist keine Umleitung"
}
function PruefeKeineFirewallRegelFuerDenDienst {
    $regeln = @(Get-NetFirewallRule -PolicyStore PersistentStore -ErrorAction SilentlyContinue | Where-Object {
            ($_ | Get-NetFirewallApplicationFilter).Program -like '*HaelpMi.UpdateService.exe'
        })
    Pruefe ($regeln.Count -eq 0) 'keine Firewall-Regel für den Update-Dienst (er spricht nie ins Netz)'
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
function BestandAnlegen {
    New-Item -ItemType Directory -Force -Path $daten | Out-Null
    Set-Content -LiteralPath "$daten\settings.json" -Encoding utf8NoBOM -Value (@{
            DeviceId = $geraeteId; ComputerName = $env:COMPUTERNAME; RoomName = 'Büro'; RoomNumber = '1'; IncomingSoundId = 'ton-1'
            Role = 0; CustomerGroupId = [guid]::NewGuid().ToString(); AppliedConfigVersion = 0; FirstRunCompleted = $true
        } | ConvertTo-Json)
    Set-Content -LiteralPath "$daten\bestand.txt" -Value 'bleibt'
}
BestandAnlegen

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

# Update-Dienst gleich nach der Neuinstallation (auch User-PCs brauchen ihn: Der Agent reicht Pakete an den lokalen Dienst).
$dienstProzess1 = PruefeDienst '01-user'
PruefeUpdateOrdner '01-user'
PruefeKeineFirewallRegelFuerDenDienst
PruefeLizenzen '01-user'
Pruefe (@((Get-Acl $daten).Access | Where-Object { $_.IdentityReference.Value -eq 'BUILTIN\Users' -and $_.FileSystemRights -match 'Modify' }).Count -gt 0) 'Datenordner bleibt für Nutzer beschreibbar (der Dienst ändert nichts daran)'
# Ein Zeichen des Bestands im Ordner des Dienstes (Zähler, Anker, Sicherung): Reparatur und Upgrade dürfen ihn nicht verwerfen.
Set-Content -LiteralPath "$updateOrdner\bestand.txt" -Value 'bleibt'
$updateBestand = (Get-FileHash "$updateOrdner\bestand.txt").Hash

# --- Admin-Installation darüber, mit bestätigtem Konto ---
$konto = "/KONTO=$env:COMPUTERNAME\hm-dashboard"
$null = Starte '02-admin' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"", $konto) 0
$admin = Schluessel $adminName
Pruefe ($null -ne $admin) 'Admin-Schlüssel angelegt'
Pruefe ((Schluessel $geraeteName) -eq $geraet) 'Geräteschlüssel bleibt beim Wechsel User → Admin'
Pruefe ((Get-Content "$app\installed-by.json" -Raw | ConvertFrom-Json).InstallingUserSid -eq $kontoSid) 'Dashboard an die SID des bestätigten Kontos gebunden'
Pruefe ((AlsNutzer 'hm-dashboard' $adminName) -eq 0) 'das bestätigte Konto kann mit dem Admin-Schlüssel signieren, ihn aber nicht exportieren'
Pruefe ((AlsNutzer 'hm-größe' $adminName) -eq 3) 'ein anderer Standardnutzer kann den Admin-Schlüssel nicht nutzen'
KeineBeitrittsschluessel
$dienstProzess2 = PruefeDienst '02-admin'
Pruefe ($dienstProzess2 -ne $dienstProzess1) 'Upgrade über die vorhandene Installation: Dienst wurde gestoppt, ersetzt und neu gestartet'
PruefeUpdateOrdner '02-admin'
PruefeLizenzen '02-admin'
Pruefe ((Get-FileHash "$updateOrdner\bestand.txt").Hash -eq $updateBestand) 'Upgrade behält den Inhalt von HaelpMi-Update'

# --- Reparatur: ohne Kontoangabe bleibt das bestätigte Konto ---
$vorher = Get-Content "$app\ausweise.json" -Raw
# Der Dienst steht, der Ordner des Dienstes ist für alle offen (Fehlerfall: von Hand verändert): Die Reparatur stellt beides her.
HalteDienstAn
& icacls.exe $updateOrdner /grant '*S-1-5-32-545:(OI)(CI)M' | Out-Null
# Block-Regeln, wie Windows sie nach einer abgebrochenen Firewall-Abfrage anlegt: für beide Programme im Programmordner. Eine Kontrollregel für ein
# fremdes Programm und eine ausgehende Regel für den Agent müssen die Reparatur überleben.
$blockAgent = 'HaelpMi CI Block Agent'; $blockKonfig = 'HaelpMi CI Block Konfig'; $fremd = 'HaelpMi CI Fremdregel'; $ausgehend = 'HaelpMi CI Ausgehend'
foreach ($n in $blockAgent, $blockKonfig, $fremd, $ausgehend) { Remove-NetFirewallRule -DisplayName $n -ErrorAction SilentlyContinue }
New-NetFirewallRule -DisplayName $blockAgent -Direction Inbound -Action Block -Profile Any -Program "$app\HaelpMi.Agent.exe" | Out-Null
New-NetFirewallRule -DisplayName $blockKonfig -Direction Inbound -Action Block -Profile Any -Program "$app\HaelpMi.Config.exe" | Out-Null
New-NetFirewallRule -DisplayName $fremd -Direction Inbound -Action Block -Profile Any -Program "$env:SystemRoot\System32\notepad.exe" | Out-Null
New-NetFirewallRule -DisplayName $ausgehend -Direction Outbound -Action Allow -Profile Any -Program "$app\HaelpMi.Agent.exe" | Out-Null
$text = Starte '03-reparatur' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"") 0
Pruefe ($null -eq (Get-NetFirewallRule -DisplayName $blockAgent -ErrorAction SilentlyContinue) -and $null -eq (Get-NetFirewallRule -DisplayName $blockKonfig -ErrorAction SilentlyContinue)) 'die Reparatur entfernt lokale Block-Regeln für Agent und Konfiguration'
Pruefe ($null -ne (Get-NetFirewallRule -DisplayName $fremd -ErrorAction SilentlyContinue)) 'die Block-Regel für ein fremdes Programm bleibt'
Pruefe ($null -ne (Get-NetFirewallRule -DisplayName $ausgehend -ErrorAction SilentlyContinue)) 'eine ausgehende Regel für den Agent bleibt'
Pruefe ($null -ne (Get-NetFirewallRule -DisplayName 'HälpMi Agent' -ErrorAction SilentlyContinue) -and $null -ne (Get-NetFirewallRule -DisplayName 'HälpMi Konfiguration' -ErrorAction SilentlyContinue)) 'die Allow-Regeln für Agent und Konfiguration sind nach der Reparatur wieder da'
Pruefe ($text.Contains('delete rule name=all dir=in program=') -and -not ($text -match '(?i)powershell.*Firewall')) 'das Setup-Log zeigt netsh nach Programmpfad, keine PowerShell für die Firewall'
foreach ($n in $fremd, $ausgehend) { Remove-NetFirewallRule -DisplayName $n -ErrorAction SilentlyContinue }
$null = PruefeDienst '03-reparatur'
PruefeUpdateOrdner '03-reparatur'
Pruefe ((Get-FileHash "$updateOrdner\bestand.txt").Hash -eq $updateBestand) 'Reparatur behält den Inhalt von HaelpMi-Update'
Pruefe ((Schluessel $geraeteName) -eq $geraet -and (Schluessel $adminName) -eq $admin) 'Reparatur behält beide Schlüssel'
Pruefe ((Get-Content "$app\ausweise.json" -Raw) -eq $vorher) 'Reparatur behält beide Ausweise'
Pruefe ((Get-Content "$app\installed-by.json" -Raw | ConvertFrom-Json).InstallingUserSid -eq $kontoSid) 'Reparatur behält das Konto'

# --- Reparatur bei hängender Windows-Firewall (#387) ---
# Image File Execution Options lässt Windows statt netsh.exe einen Prozess starten, der minutenlang wartet: netsh antwortet nie.
# Der Installer muss nach dem ersten Fristablauf alle weiteren Firewall-Aufrufe überspringen, mit 0 enden und darf nicht minutenlang warten;
# ein weiterer Lauf ohne Hänger legt die Regeln wieder an.
$agentRegel = 'HälpMi Agent'
Remove-NetFirewallRule -DisplayName $agentRegel -ErrorAction SilentlyContinue
$ifeo = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\netsh.exe'
New-Item -Path $ifeo -Force | Out-Null
New-ItemProperty -Path $ifeo -Name Debugger -PropertyType String -Force -Value "$env:SystemRoot\System32\cmd.exe /c ping -n 300 127.0.0.1 >nul & rem" | Out-Null
$beginn = Get-Date
try {
    $text = Starte '03b-reparatur-netsh-haengt' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"") 0
} finally {
    Remove-Item -Path $ifeo -Force -ErrorAction SilentlyContinue
    Get-Process ping -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}
Pruefe (((Get-Date) - $beginn).TotalMinutes -lt 4) 'bei hängendem netsh wartet der Installer nur eine Frist, nicht minutenlang'
Pruefe ($text.Contains('WARNUNG: Windows-Firewall antwortet nicht; Regeln wurden nicht angelegt/aufger')) 'das Setup-Log nennt die nicht antwortende Firewall und den Weg zur Reparatur'
Pruefe ([regex]::Matches($text, 'netsh .*: gestartet \(Frist').Count -eq 1) 'nach dem ersten Fristablauf startet kein weiterer netsh'
Pruefe ($text.Contains('bersprungen (Firewall antwortet nicht)')) 'weitere Firewall-Schritte stehen als übersprungen im Setup-Log'
Pruefe ($null -eq (Get-NetFirewallRule -DisplayName $agentRegel -ErrorAction SilentlyContinue)) 'bei hängender Firewall wird keine Regel angelegt'
$text = Starte '03c-reparatur-nach-haenger' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"") 0
Pruefe ($null -ne (Get-NetFirewallRule -DisplayName $agentRegel -ErrorAction SilentlyContinue) -and $null -ne (Get-NetFirewallRule -DisplayName 'HälpMi Konfiguration' -ErrorAction SilentlyContinue)) 'die Reparatur nach dem Hänger legt die Regeln an'
$null = PruefeDienst '03c-reparatur-nach-haenger'

# --- Kontowechsel ---
$null = Starte '04-kontowechsel' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"", "/KONTO=$env:COMPUTERNAME\hm-größe") 0
Pruefe ((AlsNutzer 'hm-größe' $adminName) -eq 0 -and (AlsNutzer 'hm-dashboard' $adminName) -eq 3) 'nach dem Kontowechsel zählt nur das neue Konto'

# --- Beschädigte settings.json darf den Entzug nicht verhindern ---
$gut = [IO.File]::ReadAllBytes("$daten\settings.json")
Get-Process HaelpMi.* -ErrorAction SilentlyContinue | Stop-Process -Force
Set-Content -LiteralPath "$daten\settings.json" -Value '{ kaputt'
$text = Starte '04b-settings-kaputt' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"", $konto) 20
Pruefe ($text.Contains('Bitte diese Datei löschen')) 'Meldung nennt den Lösungsweg'
Pruefe ((AlsNutzer 'hm-größe' $adminName) -eq 3 -and (AlsNutzer 'hm-dashboard' $adminName) -eq 0) 'Kontowechsel wirkt trotz beschädigter settings.json'
Get-Process HaelpMi.* -ErrorAction SilentlyContinue | Stop-Process -Force
[IO.File]::WriteAllBytes("$daten\settings.json", $gut)

# --- Abbrüche mit Lösungsweg ---
$text = Starte '05-falscher-ordner' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"", '/DIR="C:\HaelpMi"') 1
Pruefe ($text.Contains('ist nicht erlaubt')) '/DIR außerhalb des festen Ordners wird abgelehnt'
$uninstall = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1'
$pfad = (Get-ItemProperty $uninstall).'Inno Setup: App Path'
Pruefe ($pfad -eq $app) "installiert in $app"
$alt = (New-Item -ItemType Directory -Force 'C:\HaelpMi-alt').FullName
Set-ItemProperty $uninstall 'Inno Setup: App Path' $alt
$text = Starte '06-anderer-ort' $UserInstaller @() 1
Pruefe ($text.Contains("ist in $alt installiert")) 'Bestand an anderem Ort bricht ab'
Set-ItemProperty $uninstall 'Inno Setup: App Path' $pfad
$text = Starte '07-unbekanntes-konto' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"", '/KONTO=gibt-es-nicht') 1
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
$null = Starte '08a-besitzer' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"", $konto) 0
Pruefe (@('HaelpMi.Agent.exe', 'ausweise.json', 'unins000.dat' | Where-Object { (Get-Acl "$app\$_").GetOwner([Security.Principal.SecurityIdentifier]).Value -ne 'S-1-5-32-544' }).Count -eq 0) 'Besitzer ist wieder die Gruppe Administratoren'

# --- Migration: Admin-Installation im Format von 0.46.1 (nur der Name, keine Ausweise), still ohne Kontoangabe ---
Remove-Item "$app\ausweise.json", "$app\vertrauensliste.bin"
foreach ($name in $geraeteName, $adminName) { [Security.Cryptography.CngKey]::Open($name, $anbieter, $maschine).Delete() }
$alteAngaben = Get-Content "$app\deployment.json" -Raw | ConvertFrom-Json
$alteAngaben.Role = 1
Set-Content "$app\deployment.json" -Encoding utf8NoBOM -Value ($alteAngaben | Select-Object CustomerGroupId, CustomerNumber, Role, IsTestInstaller, LicensePublicKeyHex | ConvertTo-Json)
Set-Content "$app\installed-by.json" -Encoding utf8NoBOM -Value "{`r`n  `"InstallingUserName`": `"hm-größe`"`r`n}"
$bestand = (Get-FileHash "$daten\bestand.txt").Hash
# 0.46.1 kennt weder Dienst noch Ordner des Dienstes: Beides verschwindet, danach muss die Migration es neu anlegen.
HalteDienstAn
& sc.exe delete $dienstName | Out-Null
$bis = (Get-Date).AddSeconds(30)
while (($null -ne (DienstWmi)) -and (Get-Date) -lt $bis) { Start-Sleep 1 }
Remove-Item -LiteralPath $updateOrdner -Recurse -Force
Pruefe ($null -eq (DienstWmi) -and -not (Test-Path $updateOrdner)) 'Stand wie 0.46.1: kein Update-Dienst, kein Ordner'
$null = Starte '08b-migration' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"") 0
$null = PruefeDienst '08b-migration (von 0.46.1)'
PruefeUpdateOrdner '08b-migration (von 0.46.1)'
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
$null = PruefeDienst '09-admin-zu-user'
PruefeUpdateOrdner '09-admin-zu-user'

# --- Update als SYSTEM über die Admin-Installation: nur die Programmdateien ändern sich ---
$null = Starte '10-admin' $AdminInstaller @("/PASSWORTDATEI=`"$PasswortDatei`"", $konto) 0
$anzeigename = (Get-ItemProperty $uninstall).DisplayName
$unveraendert = @{
    Deployment = (Get-FileHash "$app\deployment.json").Hash; InstalledBy = (Get-FileHash "$app\installed-by.json").Hash
    Ausweise = (Get-FileHash "$app\ausweise.json").Hash; Vertrauensliste = (Get-FileHash "$app\vertrauensliste.bin").Hash
    Settings = (Get-FileHash "$daten\settings.json").Hash; Bestand = (Get-FileHash "$daten\bestand.txt").Hash
}
$geraetVor = Schluessel $geraeteName
$adminVor = Schluessel $adminName
# Der Helfer des Dienstes hält ihn vor dem Update an, weil der Installer auch dessen Datei ersetzt; der Update-Installer selbst fasst den Dienst nicht an.
HalteDienstAn
$code = AlsSystem '10a-update' $UpdateInstaller @()
Pruefe ($code -eq 0) "Update als SYSTEM beendet mit Exit-Code $code"
Pruefe ($null -ne (DienstWmi) -and (Get-Service $dienstName).Status -eq 'Stopped') 'das Update lässt die Registrierung des Dienstes stehen und startet ihn nicht selbst (das tut der Helfer)'
Start-Service $dienstName
$null = PruefeDienst '10a-update'
PruefeUpdateOrdner '10a-update'
PruefeLizenzen '10a-update'
Pruefe ((Get-ItemProperty $uninstall).DisplayVersion -eq '99.0.0') 'Version unter „Installierte Apps“ ist die des Updates'
Pruefe ((Get-ItemProperty $uninstall).DisplayName -eq $anzeigename) "Name unter „Installierte Apps“ unverändert (vorher '$anzeigename', jetzt '$((Get-ItemProperty $uninstall).DisplayName)')"
Pruefe ((Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1' -ErrorAction SilentlyContinue).DisplayVersion -eq '99.0.0') 'Version auch unter dem Schlüssel für 0.46.1'
Pruefe ((Get-FileHash "$app\deployment.json").Hash -eq $unveraendert.Deployment) 'deployment.json (Rolle, Kundengruppe, Kundenwurzel) unverändert'
Pruefe ((Get-FileHash "$app\installed-by.json").Hash -eq $unveraendert.InstalledBy) 'installed-by.json (Konto) unverändert'
Pruefe ((Get-FileHash "$app\ausweise.json").Hash -eq $unveraendert.Ausweise -and (Get-FileHash "$app\vertrauensliste.bin").Hash -eq $unveraendert.Vertrauensliste) 'Ausweise und Vertrauensliste unverändert'
Pruefe ((Get-FileHash "$daten\settings.json").Hash -eq $unveraendert.Settings -and (Get-FileHash "$daten\bestand.txt").Hash -eq $unveraendert.Bestand) 'Geräte-ID und Datenordner unverändert'
Pruefe ((Schluessel $geraeteName) -eq $geraetVor -and (Schluessel $adminName) -eq $adminVor) 'Geräte- und Admin-Schlüssel unverändert'
Pruefe ((AlsNutzer 'hm-dashboard' $adminName) -eq 0 -and (AlsNutzer 'hm-größe' $adminName) -eq 3) 'Rechte am Admin-Schlüssel unverändert'
Pruefe ($null -eq (Get-Process 'HaelpMi.Agent' -ErrorAction SilentlyContinue)) 'das Update startet den Agent nicht (das tut der Helfer des Dienstes)'
Pruefe (-not (Test-Path "$env:SystemRoot\System32\config\systemprofile\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\HälpMi")) 'keine persönlichen Verknüpfungen im Profil von SYSTEM'
Pruefe ($null -ne (Get-NetFirewallRule -DisplayName 'HälpMi Agent' -ErrorAction SilentlyContinue)) 'Firewall-Regel des Agents vorhanden'
Pruefe ((Get-Acl "$app\HaelpMi.Agent.exe").GetOwner([Security.Principal.SecurityIdentifier]).Value -eq 'S-1-5-32-544') 'Programmdateien gehören wieder der Gruppe Administratoren'
KeineBeitrittsschluessel
$code = AlsSystem '10b-update-erneut' $UpdateInstaller @()
Pruefe ($code -eq 1 -and (Protokoll '10b-update-erneut').Contains('nicht neuer')) 'dasselbe Update noch einmal wird abgelehnt'

# --- Deinstallation (still entfernt immer auch die Daten) ---
# Aufgabe „beim Hochfahren fortsetzen“, wie sie ein laufendes Update hinterlässt: Die Deinstallation muss sie entfernen.
Register-ScheduledTask -TaskName 'HaelpMiUpdateResume' -Action (New-ScheduledTaskAction -Execute 'cmd.exe' -Argument '/c exit 0') -User 'SYSTEM' -RunLevel Highest -Force | Out-Null
Pruefe ($null -ne (Get-ScheduledTask -TaskName 'HaelpMiUpdateResume' -ErrorAction SilentlyContinue)) 'Fortsetzungs-Aufgabe des Updates vor der Deinstallation angelegt'
Pruefe (Test-Path -LiteralPath "$app\Lizenzen") 'Lizenzen vor der Deinstallation vorhanden'
$null = Starte '11-deinstallation' "$app\unins000.exe" @() 0
# Der Deinstaller arbeitet in einer Kopie weiter, nachdem der gestartete Prozess beendet ist.
$bis = (Get-Date).AddMinutes(2)
while (((Test-Path $app) -or (Test-Path $daten)) -and (Get-Date) -lt $bis) { Start-Sleep 1 }
Pruefe ($null -eq (Schluessel $geraeteName) -and $null -eq (Schluessel $adminName)) 'beide Schlüssel nach der Deinstallation entfernt'
Pruefe (-not (Test-Path $app) -and -not (Test-Path $daten)) 'Programm- und Datenordner entfernt (damit auch Lizenzen)'
Pruefe ($null -eq (DienstWmi)) 'Update-Dienst nach der Deinstallation entfernt'
Pruefe (-not (Test-Path $updateOrdner)) 'Ordner HaelpMi-Update nach der Deinstallation entfernt'
Pruefe ($null -eq (Get-ScheduledTask -TaskName 'HaelpMiUpdateResume' -ErrorAction SilentlyContinue)) 'Fortsetzungs-Aufgabe des Updates nach der Deinstallation entfernt'
Pruefe ($null -eq (Get-Process 'HaelpMi.UpdateService' -ErrorAction SilentlyContinue)) 'kein Prozess des Update-Dienstes nach der Deinstallation'

# --- Update ohne Installation wird abgelehnt ---
$code = AlsSystem '12-update-ohne-installation' $UpdateInstaller @()
Pruefe ($code -eq 1 -and (Protokoll '12-update-ohne-installation').Contains('auf diesem PC nicht installiert')) 'ein Update ohne vorhandene Installation wird abgelehnt'
Pruefe (-not (Test-Path $app) -and -not (Test-Path $daten)) 'das abgelehnte Update hat nichts angelegt'

# --- Deinstallation als SYSTEM (z. B. durch eine Softwareverteilung) bei einer Umleitung im Datenordner ---
# Ein Standardnutzer darf im Datenordner Ordner anlegen. Legt er dort eine Junction auf einen anderen Ordner, darf der Deinstaller als
# SYSTEM weder deren Inhalt löschen noch hindurchschreiben (RedirectionGuard).
BestandAnlegen
$null = Starte '13-user-neu' $UserInstaller @() 0
$waechter = (New-Item -ItemType Directory -Force 'C:\hm-waechter').FullName
Set-Content -LiteralPath "$waechter\datei.txt" -Value 'bleibt'
$p = Start-Process "$env:SystemRoot\System32\cmd.exe" -PassThru -WindowStyle Hidden -Credential ([pscredential]::new("$env:COMPUTERNAME\hm-größe", $sicher)) `
    -WorkingDirectory $env:PUBLIC -ArgumentList '/c', "mklink /J `"$daten\falle`" `"$waechter`""
if (-not $p.WaitForExit(60000)) { throw 'Junction als Standardnutzer: hängt' }
Pruefe ($p.ExitCode -eq 0 -and (Get-Item "$daten\falle").LinkType -eq 'Junction') 'Standardnutzer legt eine Junction im Datenordner an'
$code = AlsSystem '14-deinstallation-system' "$app\unins000.exe" @()
$bis = (Get-Date).AddMinutes(2)
while ((Test-Path $app) -and (Get-Date) -lt $bis) { Start-Sleep 1 }
Pruefe ($code -eq 0 -and -not (Test-Path $app)) 'Deinstallation als SYSTEM entfernt den Programmordner'
Pruefe ($null -eq (DienstWmi) -and -not (Test-Path $updateOrdner)) 'Deinstallation als SYSTEM entfernt auch Update-Dienst und HaelpMi-Update'
Pruefe ((Get-Content -LiteralPath "$waechter\datei.txt" -Raw).Trim() -eq 'bleibt') 'der Deinstaller folgt der Junction nicht und löscht nichts außerhalb des Datenordners'
Write-Host "INFO: Datenordner nach der SYSTEM-Deinstallation vorhanden: $(Test-Path $daten)"
Remove-Item $waechter -Recurse -Force
exit 0
