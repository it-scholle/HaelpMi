#Requires -Version 5.1
#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Richtet eine Handtest-VM ein: Rechnername, RDP mit NLA aus dem Heimnetz, SSH für die
    Verteilung der Installer und eine aus der Quell-VM mitgeklonte HälpMi-Identität.

.DESCRIPTION
    Idempotent: jeder Schritt prüft zuerst, ob er schon erfüllt ist (Stil wie
    ci/e2e/vorlage-einrichten.ps1). Mit -Pruefen wird nichts geändert.

    Rolle Admin (Quell-VM, auf der die Installer gebaut werden): legt bei Bedarf einen
    SSH-Schlüssel für die Verteilung an und gibt den öffentlichen Teil samt Aufruf für die
    User-VMs aus.

    Rolle User (Klone): beschränkt die SSH-Regel OpenSSH-Server-In-TCP auf genau -Heimnetz und
    -QuellIp (ersetzt "Any" und andere Einträge), meldet weitere eingehende SSH-Freigaben und
    trägt -QuellSchluessel in administrators_authorized_keys ein. Ist HälpMi aus der Quell-VM mitgeklont, trägt der Klon deren Geräte-ID
    (%ProgramData%\HaelpMi\settings.json) und deren Rolle (deployment.json im
    Installationsordner). Beides würde sich im Netz als dasselbe Gerät ausgeben. Mit
    -HaelpMiEntfernen wird HälpMi still deinstalliert und %ProgramData%\HaelpMi gelöscht;
    danach den User-Installer neu installieren.

    Läuft mit Windows PowerShell 5.1 und PowerShell 7.

.PARAMETER Rolle
    Admin oder User.

.PARAMETER Rechnername
    Windows-Rechnername dieser VM (max. 15 Zeichen, Buchstaben, Ziffern, Bindestrich).
    Jede VM braucht einen eigenen; die Änderung wirkt erst nach einem Neustart.

.PARAMETER Heimnetz
    Netze, aus denen RDP erlaubt ist, bei Rolle User auch SSH (CIDR). Standard 10.10.0.0/16.

.PARAMETER QuellIp
    IPv4-Adresse der Admin-VM (Quelle der Installer). Pflicht bei Rolle User.

.PARAMETER QuellSchluessel
    Öffentlicher SSH-Schlüssel der Admin-VM (eine Zeile "ssh-ed25519 AAAA… kommentar"),
    nur bei Rolle User. Das Skript gibt ihn auf der Admin-VM aus.

.PARAMETER SchluesselDatei
    Privater SSH-Schlüssel auf der Admin-VM. Standard: %USERPROFILE%\.ssh\id_ed25519.

.PARAMETER HaelpMiEntfernen
    Nur Rolle User: mitgeklontes HälpMi deinstallieren und %ProgramData%\HaelpMi löschen.

.PARAMETER Pruefen
    Nur prüfen, nichts ändern. Exit-Code 1 bei Abweichungen.

.EXAMPLE
    .\handtest-vm-einrichten.ps1 -Rolle Admin -Rechnername HM-MANUAL-1

.EXAMPLE
    .\handtest-vm-einrichten.ps1 -Rolle User -Rechnername HM-MANUAL-2 -QuellIp 10.10.1.50 -HaelpMiEntfernen
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Admin', 'User')][string]$Rolle,
    [Parameter(Mandatory)][ValidatePattern('^(?![0-9]+$)[A-Za-z0-9-]{1,15}$')][string]$Rechnername,
    [string[]]$Heimnetz = @('10.10.0.0/16'),
    [ValidatePattern('^\d{1,3}(\.\d{1,3}){3}$')][string]$QuellIp = '',
    [string]$QuellSchluessel = '',
    [string]$SchluesselDatei = (Join-Path $env:USERPROFILE '.ssh\id_ed25519'),
    [switch]$HaelpMiEntfernen,
    [switch]$Pruefen
)

$ErrorActionPreference = 'Stop'
# Über SSH gibt die Konsole sonst in der OEM-Codepage aus, Umlaute kämen verstümmelt an.
[Console]::OutputEncoding = [Text.Encoding]::UTF8

if ($Rolle -eq 'User' -and -not $QuellIp) { throw 'Rolle User braucht -QuellIp (IPv4 der Admin-VM).' }
if ($Rolle -eq 'Admin' -and ($QuellIp -or $QuellSchluessel -or $HaelpMiEntfernen)) {
    throw '-QuellIp, -QuellSchluessel und -HaelpMiEntfernen gibt es nur bei Rolle User.'
}
$QuellSchluessel = $QuellSchluessel.Trim()
# Schutz vor dem Aufruf auf der Admin-VM selbst: -HaelpMiEntfernen löscht dort sonst Gruppen und Geräteliste.
if ($Rolle -eq 'User' -and @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue).IPAddress -contains $QuellIp) {
    throw "Diese VM hat selbst die Adresse $QuellIp - das ist die Admin-VM. Hier mit -Rolle Admin aufrufen."
}
if ($QuellSchluessel -and $QuellSchluessel -notmatch '^(ssh-ed25519|ssh-rsa|ecdsa-sha2-nistp\d+) [A-Za-z0-9+/=]+( .*)?$') {
    throw '-QuellSchluessel ist keine öffentliche SSH-Schlüsselzeile (erwartet "ssh-ed25519 AAAA… kommentar").'
}

$schritte = [System.Collections.Generic.List[object]]::new()

# Ist: liefert $true, wenn erfüllt. Setze: $null = nur von Hand möglich, dann steht im Hinweis wie.
function Schritt([string]$Name, [scriptblock]$Ist, [scriptblock]$Setze, [string]$Hinweis = '') {
    $schritte.Add([pscustomobject]@{ Name = $Name; Ist = $Ist; Setze = $Setze; Hinweis = $Hinweis })
}

function Reg([string]$Pfad, [string]$Name, $Wert, [string]$Typ = 'DWord') {
    $ist = {
        $v = Get-ItemProperty -Path $Pfad -Name $Name -ErrorAction SilentlyContinue
        $null -ne $v -and "$($v.$Name)" -eq "$Wert"
    }.GetNewClosure()
    $setze = {
        if (-not (Test-Path $Pfad)) { New-Item -Path $Pfad -Force | Out-Null }
        New-ItemProperty -Path $Pfad -Name $Name -Value $Wert -PropertyType $Typ -Force | Out-Null
    }.GetNewClosure()
    Schritt "$Pfad : $Name = $Wert" $ist $setze
}

# Closures per GetNewClosure sehen keine Skript-Funktionen, deshalb Hilfen als Skriptblock-Variable.
# Windows gibt Adressfilter als "10.10.0.0/255.255.0.0" zurück; zum Vergleich alles in diese Form.
$normalisiere = {
    param([string]$Adresse)
    if ($Adresse -notmatch '^(\d{1,3}(?:\.\d{1,3}){3})/(\d{1,2})$') { return $Adresse }
    $ip = $Matches[1]
    $bits = [int]$Matches[2]
    if ($bits -eq 32) { return $ip }
    $maske = foreach ($i in 0..3) { 256 - [Math]::Pow(2, 8 - [Math]::Max(0, [Math]::Min(8, $bits - 8 * $i))) }
    "$ip/$($maske -join '.')"
}
$fernadressen = {
    param([string]$RegelName)
    @((Get-NetFirewallRule -Name $RegelName | Get-NetFirewallAddressFilter).RemoteAddress)
}

# --- Rechnername -----------------------------------------------------------------------------

$nameSchluessel = 'HKLM:\SYSTEM\CurrentControlSet\Control\ComputerName'
Schritt "Rechnername $Rechnername (wirkt nach Neustart)" `
    { (Get-ItemProperty "$nameSchluessel\ComputerName").ComputerName -eq $Rechnername }.GetNewClosure() `
    { Rename-Computer -NewName $Rechnername -Force -WarningAction SilentlyContinue }.GetNewClosure()

# --- RDP mit NLA, nur aus dem Heimnetz -------------------------------------------------------

Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server' 'fDenyTSConnections' 0
Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp' 'UserAuthentication' 1

$heimSoll = @($Heimnetz | ForEach-Object { & $normalisiere $_ } | Sort-Object)
foreach ($regel in 'RemoteDesktop-UserMode-In-TCP', 'RemoteDesktop-UserMode-In-UDP') {
    Schritt "Firewall $regel aktiv, nur von $($Heimnetz -join ', ')" `
        { $r = Get-NetFirewallRule -Name $regel
          $ist = @(& $fernadressen $regel | ForEach-Object { & $normalisiere $_ } | Sort-Object)
          $r.Enabled -eq 'True' -and ($ist -join ',') -eq ($heimSoll -join ',') }.GetNewClosure() `
        { Set-NetFirewallRule -Name $regel -RemoteAddress $Heimnetz -Enabled True }.GetNewClosure()
}
Schritt 'Dienst TermService läuft' `
    { (Get-Service TermService).Status -eq 'Running' } `
    { Start-Service TermService }

# --- SSH -------------------------------------------------------------------------------------

if ($Rolle -eq 'Admin') {
    $oeffentlich = "$SchluesselDatei.pub"
    Schritt "SSH-Schlüssel für die Verteilung ($SchluesselDatei)" `
        { (Test-Path $SchluesselDatei) -and (Test-Path $oeffentlich) }.GetNewClosure() `
        { $ordner = Split-Path $SchluesselDatei
          if (-not (Test-Path $ordner)) { New-Item -ItemType Directory -Path $ordner | Out-Null }
          # Als Argument-Zeichenkette, weil Windows PowerShell 5.1 ein leeres -N '' nicht weiterreicht.
          $p = Start-Process ssh-keygen.exe -Wait -NoNewWindow -PassThru `
              -ArgumentList "-q -t ed25519 -N `"`" -C haelpmi-handtest -f `"$SchluesselDatei`""
          if ($p.ExitCode -ne 0) { throw "ssh-keygen endete mit $($p.ExitCode)" } }.GetNewClosure()
} else {
    Schritt 'OpenSSH-Server installiert' `
        { $null -ne (Get-Service sshd -ErrorAction SilentlyContinue) } `
        { Get-WindowsCapability -Online -Name 'OpenSSH.Server*' | Add-WindowsCapability -Online | Out-Null }
    Schritt 'SSH-Dienst automatisch und gestartet' `
        { $s = Get-Service sshd -ErrorAction SilentlyContinue
          $null -ne $s -and $s.StartType -eq 'Automatic' -and $s.Status -eq 'Running' } `
        { Set-Service sshd -StartupType Automatic; Start-Service sshd }

    # Erlaubt sind genau Heimnetz (Zugang vom Mac) und Admin-VM; alles andere, auch "Any", wird ersetzt.
    $sshErlaubt = @(@($Heimnetz) + $QuellIp | Select-Object -Unique)
    $sshSoll = @($sshErlaubt | ForEach-Object { & $normalisiere $_ } | Sort-Object -Unique)
    Schritt "Firewall OpenSSH-Server-In-TCP aktiv, nur von $($sshErlaubt -join ', ')" `
        { $r = Get-NetFirewallRule -Name 'OpenSSH-Server-In-TCP' -ErrorAction SilentlyContinue
          if (-not $r -or $r.Enabled -ne 'True') { return $false }
          $ist = @(& $fernadressen 'OpenSSH-Server-In-TCP' | ForEach-Object { & $normalisiere $_ } | Sort-Object -Unique)
          ($ist -join ',') -eq ($sshSoll -join ',') }.GetNewClosure() `
        { if (Get-NetFirewallRule -Name 'OpenSSH-Server-In-TCP' -ErrorAction SilentlyContinue) {
              Set-NetFirewallRule -Name 'OpenSSH-Server-In-TCP' -RemoteAddress $sshErlaubt -Enabled True
          } else {
              New-NetFirewallRule -Name 'OpenSSH-Server-In-TCP' -DisplayName 'OpenSSH SSH Server (sshd)' `
                  -Direction Inbound -Protocol TCP -LocalPort 22 -Action Allow -RemoteAddress $sshErlaubt | Out-Null
          } }.GetNewClosure()

    # Andere aktive Freigaben für SSH würden die Einschränkung aushebeln. Ob sie dieselbe Aufgabe
    # haben, lässt sich nicht sicher erkennen; deshalb nur melden, nicht ändern. Treffer: Programm
    # sshd.exe bzw. Dienst sshd, oder TCP-Port 22 (auch als Bereich oder "Any") ohne Bindung an Programm, Dienst oder
    # App-Paket. Eine Regel, die nur Adressen aus der Erlaubtliste zulässt, stört nicht. Ausgenommen ist
    # HaelpMi-Leitstand-SSH-In von leitstand-zugang.ps1; sie erlaubt nur den Leitstand.
    $weitereSshRegeln = {
        $regeln = @(Get-NetFirewallRule -Direction Inbound -Action Allow -Enabled True -ErrorAction SilentlyContinue |
            Where-Object Name -NotIn 'OpenSSH-Server-In-TCP', 'HaelpMi-Leitstand-SSH-In')
        if ($regeln.Count -eq 0) { return }
        # Filter einmal gesammelt holen; einzeln je Regel dauert das bei über hundert Regeln zu lange.
        $ports = @{}; Get-NetFirewallPortFilter -All | ForEach-Object { $ports[$_.InstanceID] = $_ }
        $programme = @{}; Get-NetFirewallApplicationFilter -All | ForEach-Object { $programme[$_.InstanceID] = $_ }
        $dienste = @{}; Get-NetFirewallServiceFilter -All | ForEach-Object { $dienste[$_.InstanceID] = $_ }
        foreach ($r in $regeln) {
            $port = $ports[$r.InstanceID]
            $programm = $programme[$r.InstanceID]
            $istSshd = "$($programm.Program)" -like '*\sshd.exe' -or "$($dienste[$r.InstanceID].Service)" -eq 'sshd'
            $ungebunden = "$($programm.Program)" -eq 'Any' -and [string]::IsNullOrEmpty($programm.Package) -and
                "$($dienste[$r.InstanceID].Service)" -eq 'Any'
            $port22 = "$($port.Protocol)" -in 'TCP', 'Any' -and @(@($port.LocalPort) | Where-Object {
                $_ -in '22', 'Any' -or ($_ -match '^(\d+)-(\d+)$' -and [int]$Matches[1] -le 22 -and [int]$Matches[2] -ge 22)
            }).Count -gt 0
            if (-not ($istSshd -or ($ungebunden -and $port22))) { continue }
            $adressen = @(($r | Get-NetFirewallAddressFilter).RemoteAddress | ForEach-Object { & $normalisiere $_ })
            if (@($adressen | Where-Object { $_ -notin $sshSoll }).Count -gt 0) { $r }
        }
    }.GetNewClosure()
    Schritt 'Keine weitere eingehende SSH-Freigabe (Port 22 oder sshd.exe) über die Erlaubtliste hinaus' `
        { $gefunden = @(& $weitereSshRegeln)
          foreach ($g in $gefunden) { Write-Host "               gefunden: $($g.Name) ($($g.DisplayName))" -ForegroundColor Yellow }
          $gefunden.Count -eq 0 }.GetNewClosure() `
        $null `
        'Die genannten Regeln prüfen und, wenn sie nur SSH freigeben, mit Disable-NetFirewallRule -Name <Name> abschalten.'

    $schluesselDatei = 'C:\ProgramData\ssh\administrators_authorized_keys'
    if ($QuellSchluessel) {
        Schritt 'SSH-Schlüssel der Admin-VM eingetragen, Rechte nur Administratoren und SYSTEM' `
            { if (-not (Test-Path $schluesselDatei)) { return $false }
              $zeilen = @(Get-Content $schluesselDatei)
              $acl = Get-Acl $schluesselDatei
              $sids = @($acl.Access | ForEach-Object {
                  $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value })
              $zeilen -contains $QuellSchluessel -and $acl.AreAccessRulesProtected -and
              @($sids | Where-Object { $_ -notin 'S-1-5-32-544', 'S-1-5-18' }).Count -eq 0 }.GetNewClosure() `
            { $zeilen = if (Test-Path $schluesselDatei) { @(Get-Content $schluesselDatei) } else { @() }
              $neu = @($zeilen) + @($QuellSchluessel | Where-Object { $zeilen -notcontains $_ })
              Set-Content $schluesselDatei ($neu | Where-Object { $_ }) -Encoding ascii
              icacls $schluesselDatei /inheritance:r /grant '*S-1-5-32-544:F' /grant '*S-1-5-18:F' | Out-Null
              if ($LASTEXITCODE -ne 0) { throw "icacls endete mit $LASTEXITCODE" } }.GetNewClosure()
    } else {
        Schritt 'SSH-Schlüssel der Admin-VM eingetragen' { $false } $null `
            'Auf der Admin-VM das Skript mit -Rolle Admin ausführen; es gibt den Aufruf mit -QuellSchluessel für diese VM aus.'
    }

    # --- Mitgeklonte HälpMi-Identität ----------------------------------------------------------

    # AppId aus installer/HaelpMiCommon.iss.inc; Admin- und User-Installer teilen sie.
    $deinstallSchluessel = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1'
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1'
        'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1')
    $haelpMiDaten = Join-Path $env:ProgramData 'HaelpMi'
    # Mitgeklont heißt: settings.json oder deployment.json tragen die Rolle Admin (Models.Role:
    # User = 0, Admin = 1), oder settings.json nennt einen anderen Rechnernamen (der Installer
    # schreibt ihn einmalig). Eine frisch auf diesem Klon installierte User-Version bleibt unberührt.
    $istFrei = {
        $einstellungen = Join-Path $haelpMiDaten 'settings.json'
        if (Test-Path $einstellungen) {
            $e = Get-Content $einstellungen -Raw | ConvertFrom-Json
            if ("$($e.Role)" -ne '0' -or $e.ComputerName -ne $Rechnername) { return $false }
        }
        $k = $deinstallSchluessel | Where-Object { Test-Path $_ } | Select-Object -First 1
        if ($k) {
            $ordner = (Get-ItemProperty $k).InstallLocation
            $deployment = if ($ordner) { Join-Path $ordner 'deployment.json' } else { '' }
            if ($deployment -and (Test-Path $deployment) -and
                "$((Get-Content $deployment -Raw | ConvertFrom-Json).Role)" -ne '0') { return $false }
        }
        $true
    }.GetNewClosure()
    $setzeFrei = if ($HaelpMiEntfernen) {
        { $k = $deinstallSchluessel | Where-Object { Test-Path $_ } | Select-Object -First 1
          if ($k) {
              $deinstaller = (Get-ItemProperty $k).UninstallString.Trim('"')
              # Still deinstalliert entfernt der HälpMi-Uninstaller auch %ProgramData%\HaelpMi.
              $p = Start-Process $deinstaller -Wait -PassThru -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
              if ($p.ExitCode -ne 0) { throw "Deinstallation endete mit $($p.ExitCode)" }
              # Inno Setup startet für die eigentliche Deinstallation eine Kopie aus %TEMP%.
              $bis = (Get-Date).AddMinutes(2)
              while ((Test-Path $k) -and (Get-Date) -lt $bis) { Start-Sleep -Seconds 1 }
              if (Test-Path $k) { throw 'HälpMi ist nach 2 Minuten noch installiert. Über Einstellungen > Apps deinstallieren.' }
              # Der Schlüssel verschwindet vor dem Aufräumen von ProgramData; erst das Ende der Kopie abwarten.
              while ((Get-Process -Name '_iu*', 'unins*' -ErrorAction SilentlyContinue) -and (Get-Date) -lt $bis) { Start-Sleep -Seconds 1 }
              if (Get-Process -Name '_iu*', 'unins*' -ErrorAction SilentlyContinue) {
                  throw 'Ein Deinstallationsprogramm läuft nach 2 Minuten noch. Abwarten und das Skript erneut starten.'
              }
          }
          if (Test-Path $haelpMiDaten) { Remove-Item $haelpMiDaten -Recurse -Force } }.GetNewClosure()
    } else { $null }
    Schritt 'Keine mitgeklonte HälpMi-Identität (Geräte-ID, Rechnername oder Admin-Rolle der Admin-VM)' $istFrei $setzeFrei `
        'Erneut mit -HaelpMiEntfernen aufrufen (deinstalliert HälpMi still und löscht %ProgramData%\HaelpMi), danach neu starten und erst dann den User-Installer installieren.'
}

# --- Ausführen -------------------------------------------------------------------------------

# Die Closures laufen im globalen Gültigkeitsbereich und sähen sonst nur dessen
# ErrorActionPreference; Fehler würden nicht abgefangen, sondern erst am Ende ausgegeben.
$globalAlt = $global:ErrorActionPreference
$global:ErrorActionPreference = 'Stop'
$ergebnis = foreach ($s in $schritte) {
    $status = try {
        if (& $s.Ist) { 'ok' }
        elseif ($Pruefen) { 'ABWEICHUNG' }
        elseif ($null -eq $s.Setze) { 'VON HAND' }
        else {
            & $s.Setze
            if (& $s.Ist) { 'gesetzt' } else { 'FEHLER' }
        }
    } catch { "FEHLER: $($_.Exception.Message)" }

    $farbe = switch -Wildcard ($status) {
        'ok' { 'DarkGray' } 'gesetzt' { 'Green' } 'FEHLER*' { 'Red' } default { 'Yellow' }
    }
    $text = if ($status -eq 'ok') { 'war schon so' } else { $status }
    Write-Host ("{0,-14} {1}" -f $text, $s.Name) -ForegroundColor $farbe
    if ($status -in 'VON HAND', 'ABWEICHUNG' -and $s.Hinweis) { Write-Host "               → $($s.Hinweis)" -ForegroundColor Yellow }
    [pscustomobject]@{ Name = $s.Name; Status = $status }
}
$global:ErrorActionPreference = $globalAlt

$offen = @($ergebnis | Where-Object Status -NotIn 'ok', 'gesetzt')
Write-Host ''
Write-Host ("{0} Schritte: {1} schon erfüllt, {2} gesetzt, {3} offen" -f $ergebnis.Count,
    @($ergebnis | Where-Object Status -EQ 'ok').Count,
    @($ergebnis | Where-Object Status -EQ 'gesetzt').Count, $offen.Count)

$aktiverName = (Get-ItemProperty "$nameSchluessel\ActiveComputerName").ComputerName
if ($aktiverName -ne $Rechnername -and -not $Pruefen) {
    Write-Host "Neustart nötig, damit der Rechnername $Rechnername gilt: Restart-Computer" -ForegroundColor Yellow
}

if ($Rolle -eq 'Admin' -and (Test-Path "$SchluesselDatei.pub")) {
    $pub = (Get-Content "$SchluesselDatei.pub" -TotalCount 1).Trim()
    $ip = @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
        Select-Object -ExpandProperty IPAddress)
    Write-Host ''
    Write-Host "IPv4 dieser VM: $($ip -join ', ')"
    Write-Host 'Auf jeder User-VM im Handtest-Menü „Einrichten“ wählen und diese Schlüsselzeile einfügen:'
    Write-Host $pub
    Write-Host 'Oder ohne Menü als Administrator (Rechnername und IP anpassen):'
    Write-Host "powershell -ExecutionPolicy Bypass -File .\handtest-vm-einrichten.ps1 -Rolle User -Rechnername <NAME> -QuellIp <IP dieser VM> -QuellSchluessel '$pub'"
}

if ($offen.Count -gt 0) { exit 1 }
