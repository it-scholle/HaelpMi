#Requires -Version 5.1
<#
.SYNOPSIS
    Menü für die Handtest-VMs: Einrichten, Installer verteilen, Status prüfen, IP anzeigen, Leitstand-Zugang eintragen.

.DESCRIPTION
    Wird von hm.ps1 gestartet (Ein-Zeilen-Aufruf, siehe docs/betrieb.md, Abschnitt
    „Handtest-VMs“). Rolle: HM-MANUAL-2/-3 als (kommender) Rechnername = 9111/9112 User. Die
    Admin-VM 9110 behält ihren Namen; sie wird an ihrer SMBIOS-UUID erkannt, die beim ersten
    Mal in werte.json landet. Ein Klon von 9110 erbt werte.json, hat aber eine eigene UUID und
    wird deshalb gefragt statt als Admin übernommen.

    Eingegebene Werte (IP der Admin-VM, Schlüsselzeile, Ziel-IPs, Installer-Ordner) merkt es sich
    in werte.json neben diesem Skript und schlägt sie beim nächsten Mal vor.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$ordner = $PSScriptRoot
$werteDatei = Join-Path $ordner 'werte.json'
$exe = Join-Path $PSHOME $(if ($PSVersionTable.PSEdition -eq 'Core') { 'pwsh.exe' } else { 'powershell.exe' })
$ipMuster = '^\d{1,3}(\.\d{1,3}){3}$'
$schluesselMuster = '^(ssh-ed25519|ssh-rsa|ecdsa-sha2-nistp\d+) [A-Za-z0-9+/=]+( .*)?$'
$nameMuster = '^(?![0-9]+$)[A-Za-z0-9-]{1,15}$'
# Nur Vorschlag beim ersten Mal; die eingegebene IP merkt sich werte.json.
$leitstandIpVorschlag = '10.10.31.6'

$vms = @(
    [pscustomobject]@{ Nr = '1'; Vm = '9110'; Rolle = 'Admin'; Name = '' }
    [pscustomobject]@{ Nr = '2'; Vm = '9111'; Rolle = 'User'; Name = 'HM-MANUAL-2' }
    [pscustomobject]@{ Nr = '3'; Vm = '9112'; Rolle = 'User'; Name = 'HM-MANUAL-3' }
)

function Lies-Werte {
    if (-not (Test-Path $werteDatei)) { return @{} }
    try {
        $w = @{}
        (Get-Content $werteDatei -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $w[$_.Name] = $_.Value }
        $w
    } catch {
        Write-Host "werte.json ist unlesbar und wird ignoriert ($($_.Exception.Message)). Bei Bedarf löschen: $werteDatei" -ForegroundColor Yellow
        @{}
    }
}

function Merke([string]$Name, $Wert) {
    $w = Lies-Werte
    $w[$Name] = $Wert
    # Mit BOM, damit Windows PowerShell 5.1 und PowerShell 7 die Datei gleich lesen.
    [IO.File]::WriteAllText($werteDatei, ($w | ConvertTo-Json), [Text.UTF8Encoding]::new($true))
}

# Fragt mit Vorschlag; Enter übernimmt ihn. Wiederholt, bis die Eingabe zum Muster passt.
function Frage([string]$Text, [string]$Vorschlag = '', [string]$Muster = '.+', [string]$FehlerText = 'Ungültige Eingabe.') {
    while ($true) {
        $anzeige = if ($Vorschlag) { "$Text [$Vorschlag]" } else { $Text }
        $eingabe = "$(Read-Host $anzeige)".Trim()
        if (-not $eingabe) { $eingabe = $Vorschlag }
        if ($eingabe -match $Muster) { return $eingabe }
        Write-Host $FehlerText -ForegroundColor Yellow
    }
}

function JaNein([string]$Text, [bool]$Standard = $true) {
    $vorschlag = if ($Standard) { 'J/n' } else { 'j/N' }
    $eingabe = "$(Read-Host "$Text [$vorschlag]")".Trim()
    if (-not $eingabe) { return $Standard }
    $eingabe -match '^[jJyY]'
}

# Der Name nach dem nächsten Neustart zählt: Nach dem Einrichten steht der neue Name schon dort.
function Kommender-Rechnername {
    (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\ComputerName\ComputerName').ComputerName
}

# Leer, wenn WMI nicht antwortet; dann wird die Rolle nur abgefragt.
function Eigene-Uuid {
    try { "$((Get-CimInstance Win32_ComputerSystemProduct).UUID)" }
    catch { Write-Host "SMBIOS-UUID nicht lesbar ($($_.Exception.Message)); bitte die VM von Hand wählen." -ForegroundColor Yellow; '' }
}

function Eigene-Ips {
    @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
        Select-Object -ExpandProperty IPAddress)
}

function Starte-Skript([string]$Skript, [string[]]$Argumente) {
    $pfad = Join-Path $ordner $Skript
    if (-not (Test-Path $pfad)) {
        Write-Host "$Skript fehlt in $ordner. Die Ein-Zeilen-Zeile erneut ausführen, sie lädt die Skripte nach." -ForegroundColor Red
        return
    }
    Write-Host ''
    Write-Host "> $Skript $($Argumente -join ' ')" -ForegroundColor DarkGray
    & $exe -NoProfile -ExecutionPolicy Bypass -File $pfad @Argumente
    $code = $LASTEXITCODE
    Write-Host ''
    if ($code -eq 0) { Write-Host 'Fertig, ohne offene Punkte.' -ForegroundColor Green }
    else { Write-Host "Beendet mit Code ${code}: oben stehen die offenen Punkte (gelb oder rot)." -ForegroundColor Yellow }
}

function Bestimme-Vm {
    $w = Lies-Werte
    $uuid = Eigene-Uuid
    $name = Kommender-Rechnername
    $erkannt = if ($uuid -and $w.AdminUuid -eq $uuid) { $vms[0] } else { $vms | Where-Object { $_.Name -and $_.Name -eq $name } }
    if ($erkannt -and (JaNein "Erkannt: VM $($erkannt.Vm), Rolle $($erkannt.Rolle) (Rechnername $name). Stimmt das?")) {
        return $erkannt
    }
    while ($true) {
        Write-Host ''
        Write-Host 'Welche VM ist das?'
        foreach ($v in $vms) { Write-Host ("  {0}  {1}  {2}" -f $v.Nr, $v.Vm, $v.Rolle) }
        $gewaehlt = $vms | Where-Object Nr -EQ (Frage 'Nummer' '' '^[123]$' 'Bitte 1, 2 oder 3 eingeben.')
        if ($gewaehlt.Rolle -ne 'Admin') {
            # Auf 9110 selbst würde „HälpMi entfernen“ Gruppen und Geräteliste löschen.
            if ($uuid -and $w.AdminUuid -eq $uuid -and
                -not (JaNein 'Diese VM wurde schon als Admin 9110 gewählt (gleiche UUID). Trotzdem User?' $false)) {
                continue
            }
            return $gewaehlt
        }
        # werte.json von 9110 mit fremder UUID: Diese VM ist ein Klon von 9110.
        if ($w.AdminUuid -and $uuid -and $w.AdminUuid -ne $uuid -and
            -not (JaNein 'Diese VM sieht nach einem Klon von 9110 aus (andere UUID als beim letzten Admin-Lauf). Trotzdem Admin?' $false)) {
            continue
        }
        if ($uuid) { Merke 'AdminUuid' $uuid }
        return $gewaehlt
    }
}

function Frage-Schluessel([string]$Bisher) {
    Write-Host 'Schlüsselzeile der Admin-VM (dort Menüpunkt „Schlüsselzeile anzeigen“, beginnt mit ssh-ed25519).'
    $hinweis = if ($Bisher) { 'Einfügen, Enter = bisherige behalten' } else { 'Einfügen, Enter = später nachtragen' }
    while ($true) {
        $eingabe = "$(Read-Host $hinweis)".Trim()
        if (-not $eingabe) { return $Bisher }
        if ($eingabe -match $schluesselMuster) { Merke 'QuellSchluessel' $eingabe; return $eingabe }
        Write-Host 'Das ist keine öffentliche SSH-Schlüsselzeile (erwartet "ssh-ed25519 AAAA… kommentar"). Bitte die ganze Zeile von 9110 kopieren.' -ForegroundColor Yellow
    }
}

# Beim Prüfen nur fragen, was noch nie eingegeben wurde; sonst die gemerkten Werte nehmen.
function Argumente-Einrichten($Vm, [bool]$NurPruefen) {
    $w = Lies-Werte
    if ($Vm.Rolle -eq 'Admin') {
        # Die Admin-VM behält ihren Namen, sofern er nicht ausdrücklich geändert wird.
        $name = if ($NurPruefen) { Kommender-Rechnername } else {
            Frage 'Rechnername dieser VM' (Kommender-Rechnername) $nameMuster 'Höchstens 15 Zeichen: Buchstaben, Ziffern, Bindestrich.' }
        $argumente = @('-Rolle', 'Admin', '-Rechnername', $name)
        if ($NurPruefen) { $argumente += '-Pruefen' }
        return , $argumente
    }
    $quellIp = "$($w.QuellIp)"
    if (-not $NurPruefen -or $quellIp -notmatch $ipMuster) {
        $quellIp = Frage 'IPv4 der Admin-VM 9110 (dort Menüpunkt „IP anzeigen“)' $quellIp $ipMuster 'Bitte eine IPv4-Adresse wie 10.10.1.50 eingeben.'
        Merke 'QuellIp' $quellIp
    }
    $argumente = @('-Rolle', 'User', '-Rechnername', $Vm.Name, '-QuellIp', $quellIp)
    $schluessel = "$($w.QuellSchluessel)"
    if (-not $NurPruefen) { $schluessel = Frage-Schluessel $schluessel }
    if ($schluessel) { $argumente += @('-QuellSchluessel', $schluessel) }
    if ($NurPruefen) {
        $argumente += '-Pruefen'
    } elseif (JaNein 'Mitgeklontes HälpMi von 9110 entfernen, falls vorhanden? (Eine hier nach dem Umbenennen installierte User-Version bleibt.)') {
        $argumente += '-HaelpMiEntfernen'
    }
    , $argumente
}

function Zeige-Schluessel {
    $pub = Join-Path $env:USERPROFILE '.ssh\id_ed25519.pub'
    if (-not (Test-Path $pub)) {
        Write-Host 'Noch kein Schlüssel. Zuerst „Einrichten“ ausführen, das legt ihn an.' -ForegroundColor Yellow
        return
    }
    Write-Host ''
    Write-Host 'Diese Zeile auf 9111 und 9112 bei „Einrichten“ einfügen (markieren, Rechtsklick kopiert):'
    Write-Host (Get-Content $pub -TotalCount 1).Trim() -ForegroundColor Cyan
}

# -File reicht Arrays nicht weiter; Skripte mit IP-Listen laufen deshalb über -Command.
function Starte-MitListe([string]$Skript, [string]$Argumente, [string]$Anzeige) {
    $pfad = Join-Path $ordner $Skript
    if (-not (Test-Path $pfad)) {
        Write-Host "$Skript fehlt in $ordner. Die Ein-Zeilen-Zeile erneut ausführen, sie lädt die Skripte nach." -ForegroundColor Red
        return
    }
    Write-Host ''
    Write-Host "> $Skript $Anzeige" -ForegroundColor DarkGray
    & $exe -NoProfile -ExecutionPolicy Bypass -Command "try { & '$($pfad -replace "'", "''")' $Argumente; exit `$LASTEXITCODE } catch { Write-Host `$_.Exception.Message -ForegroundColor Red; exit 1 }"
    if ($LASTEXITCODE -eq 0) { Write-Host 'Fertig.' -ForegroundColor Green }
    else { Write-Host "Beendet mit Code $LASTEXITCODE; Hinweise stehen oben." -ForegroundColor Yellow }
}

function Frage-ZielIps {
    $w = Lies-Werte
    $vorschlag = if ($w.ZielIps) { @($w.ZielIps) -join ',' } else { '' }
    $zielIps = Frage 'IPv4 von 9111 und 9112, mit Komma getrennt' $vorschlag '^\s*\d{1,3}(\.\d{1,3}){3}(\s*,\s*\d{1,3}(\.\d{1,3}){3})*\s*$' `
        'Bitte z. B. 10.10.1.61,10.10.1.62 eingeben.'
    $ips = @($zielIps -split ',' | ForEach-Object { $_.Trim() })
    Merke 'ZielIps' $ips
    , $ips
}

function Verteilen {
    $ips = Frage-ZielIps
    $w = Lies-Werte
    $standardOrdner = if ($w.InstallerOrdner) { "$($w.InstallerOrdner)" } else { Join-Path $env:USERPROFILE 'Downloads' }
    $installerOrdner = Frage 'Ordner mit HaelpMi-User-Setup.exe' $standardOrdner
    Merke 'InstallerOrdner' $installerOrdner
    $ipListe = ($ips | ForEach-Object { "'$_'" }) -join ','
    Starte-MitListe 'verteilen.ps1' "-ZielIps $ipListe -InstallerOrdner '$($installerOrdner -replace "'", "''")'" `
        "-ZielIps $($ips -join ',') -InstallerOrdner $installerOrdner"
}

# Auf 9110 zusätzlich für 9111/9112 über den vorhandenen Verteil-Schlüssel, auf User-VMs nur lokal.
function Leitstand-Zugang($Vm) {
    $w = Lies-Werte
    $vorschlag = if ($w.LeitstandIp) { "$($w.LeitstandIp)" } else { $leitstandIpVorschlag }
    $leitstandIp = Frage 'IPv4 des Leitstands' $vorschlag $ipMuster 'Bitte eine IPv4-Adresse wie 10.10.31.6 eingeben.'
    Merke 'LeitstandIp' $leitstandIp
    Write-Host ''
    Write-Host "Das ändert die Firewall dieser VM: Regel HaelpMi-Leitstand-SSH-In erlaubt SSH (TCP 22) von $leitstandIp." -ForegroundColor Yellow
    Write-Host 'Es wird nur angehängt, keine andere Regel und kein vorhandener Schlüssel wird entfernt.' -ForegroundColor Yellow
    $argumente = "-LeitstandIp '$leitstandIp'"
    $anzeige = "-LeitstandIp $leitstandIp"
    if ($Vm.Rolle -eq 'Admin') {
        Write-Host 'Danach dasselbe auf 9111 und 9112 (per SSH mit dem Schlüssel dieser VM).' -ForegroundColor Yellow
        $ips = Frage-ZielIps
        $argumente += " -ZielIps $(($ips | ForEach-Object { "'$_'" }) -join ',')"
        $anzeige += " -ZielIps $($ips -join ',')"
    }
    if (-not (JaNein 'Jetzt eintragen?')) { return }
    Starte-MitListe 'leitstand-zugang.ps1' $argumente $anzeige
}

function Zeige-Ip {
    Write-Host ''
    Write-Host "Rechnername: $env:COMPUTERNAME (nach Neustart: $(Kommender-Rechnername))"
    Write-Host "IPv4 dieser VM: $((Eigene-Ips) -join ', ')" -ForegroundColor Cyan
}

# --- Hauptschleife ----------------------------------------------------------------------------

$vm = Bestimme-Vm
# Menüpunkte als Liste, damit ein weiterer Punkt nur ein Eintrag ist.
$punkte = @(
    [pscustomobject]@{ Taste = '1'; Text = 'Einrichten'; Rollen = 'Admin', 'User'
        Aktion = { Starte-Skript 'handtest-vm-einrichten.ps1' (Argumente-Einrichten $vm $false) } }
    [pscustomobject]@{ Taste = '2'; Text = 'Status prüfen (ändert nichts)'; Rollen = 'Admin', 'User'
        Aktion = { Starte-Skript 'handtest-vm-einrichten.ps1' (Argumente-Einrichten $vm $true) } }
    [pscustomobject]@{ Taste = '3'; Text = 'Installer an 9111/9112 verteilen'; Rollen = 'Admin'
        Aktion = { Verteilen } }
    [pscustomobject]@{ Taste = '4'; Text = 'Schlüsselzeile für die User-VMs anzeigen'; Rollen = 'Admin'
        Aktion = { Zeige-Schluessel } }
    [pscustomobject]@{ Taste = '5'; Text = 'IP dieser VM anzeigen'; Rollen = 'Admin', 'User'
        Aktion = { Zeige-Ip } }
    [pscustomobject]@{ Taste = '6'; Text = 'Leitstand-Zugang eintragen (SSH-Schlüssel und Firewall-Regel)'; Rollen = 'Admin', 'User'
        Aktion = { Leitstand-Zugang $vm } }
)
$sichtbar = @($punkte | Where-Object { $_.Rollen -contains $vm.Rolle })

while ($true) {
    Write-Host ''
    Write-Host "HälpMi-Handtest – VM $($vm.Vm), Rolle $($vm.Rolle), Skripte in $ordner" -ForegroundColor Cyan
    foreach ($p in $sichtbar) { Write-Host "  $($p.Taste)  $($p.Text)" }
    Write-Host '  0  Beenden'
    $wahl = "$(Read-Host 'Nummer')".Trim()
    if ($wahl -eq '0') { break }
    $punkt = $sichtbar | Where-Object Taste -EQ $wahl
    if (-not $punkt) { Write-Host "Bitte eine der angezeigten Nummern eingeben." -ForegroundColor Yellow; continue }
    try { & $punkt.Aktion }
    catch { Write-Host "Fehler: $($_.Exception.Message)" -ForegroundColor Red }
}
