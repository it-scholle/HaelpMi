#Requires -Version 5.1
#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Trägt den SSH-Schlüssel des Leitstands auf einer Handtest-VM ein und gibt SSH vom Leitstand frei.

.DESCRIPTION
    Was es auf jeder VM tut (idempotent, ändert nur, was fehlt):
      - OpenSSH-Server installieren (falls nötig), Dienst automatisch und gestartet.
      - Den Schlüssel aus -SchluesselDatei in C:\ProgramData\ssh\administrators_authorized_keys
        anhängen; Rechte nur Administratoren und SYSTEM (wie ci/e2e/vorlage-einrichten.ps1).
      - Eine eigene Firewall-Regel HaelpMi-Leitstand-SSH-In (TCP 22 nur von -LeitstandIp)
        anlegen bzw. die IP an deren Adressliste anhängen. Andere Regeln bleiben unverändert;
        nur wenn dieser Lauf den OpenSSH-Server erst installiert, wird die dabei von Windows
        für alle Adressen angelegte Regel OpenSSH-Server-In-TCP abgeschaltet.

    Mit -ZielIps (auf der Admin-VM 9110) danach dasselbe per SSH auf den User-VMs, mit dem
    vorhandenen Verteil-Schlüssel der Admin-VM (Menüpunkt 'Einrichten' hat ihn dort eingetragen).

    Der eingetragene Schlüssel ist nur der öffentliche Teil; der geheime liegt allein auf dem Leitstand.

.PARAMETER LeitstandIp
    IPv4-Adresse des Leitstand-Rechners, von dem aus SSH erlaubt wird.

.PARAMETER SchluesselDatei
    Datei mit der öffentlichen Schlüsselzeile. Standard: leitstand-handtest.pub neben diesem Skript.

.PARAMETER ZielIps
    Nur auf der Admin-VM: IPv4 der User-VMs, auf denen der Schlüssel zusätzlich eingetragen wird.

.PARAMETER ZielNutzer
    Konto auf den User-VMs (Administrator). Standard: das eigene Konto.

.PARAMETER VerteilSchluessel
    Privater SSH-Schlüssel der Admin-VM für die User-VMs. Standard: %USERPROFILE%\.ssh\id_ed25519.

.EXAMPLE
    .\leitstand-zugang.ps1 -LeitstandIp 10.10.31.6 -ZielIps 10.10.1.61,10.10.1.62
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d{1,3}(\.\d{1,3}){3}$')][string]$LeitstandIp,
    [string]$SchluesselDatei = (Join-Path $PSScriptRoot 'leitstand-handtest.pub'),
    [ValidatePattern('^\d{1,3}(\.\d{1,3}){3}$')][string[]]$ZielIps = @(),
    [string]$ZielNutzer = $env:USERNAME,
    [string]$VerteilSchluessel = (Join-Path $env:USERPROFILE '.ssh\id_ed25519')
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

if (-not (Test-Path $SchluesselDatei)) {
    throw "$SchluesselDatei fehlt. Die Ein-Zeilen-Zeile erneut ausführen, sie lädt die Datei nach."
}
$schluessel = "$(Get-Content $SchluesselDatei -TotalCount 1)".Trim()
if ($schluessel -notmatch '^ssh-ed25519 [A-Za-z0-9+/=]+ leitstand-handtest$') {
    throw "$SchluesselDatei enthält keine Schlüsselzeile 'ssh-ed25519 … leitstand-handtest'. Datei löschen und die Ein-Zeilen-Zeile erneut ausführen."
}

# Läuft lokal und, als Text übertragen, auf den User-VMs. Deshalb eigenständig und nur ASCII:
# Über die SSH-Standardeingabe kämen Umlaute je nach Codepage verstümmelt an.
$eintragen = {
    param([string]$Schluessel, [string]$LeitstandIp)
    $ErrorActionPreference = 'Stop'
    function Meldung([string]$Status, [string]$Text) { Write-Output ('{0,-14} {1}' -f $Status, $Text) }

    if (Get-Service sshd -ErrorAction SilentlyContinue) {
        Meldung 'war schon so' 'OpenSSH-Server installiert'
    } else {
        Get-WindowsCapability -Online -Name 'OpenSSH.Server*' | Add-WindowsCapability -Online | Out-Null
        # Windows legt dabei eine Regel fuer alle Adressen an. Sofort abschalten, bevor ein spaeterer
        # Schritt scheitern kann; eine schon vorher vorhandene Regel bleibt, wie sie ist.
        if (Get-NetFirewallRule -Name 'OpenSSH-Server-In-TCP' -ErrorAction SilentlyContinue) {
            Disable-NetFirewallRule -Name 'OpenSSH-Server-In-TCP'
            Meldung 'gesetzt' 'Neu entstandene Regel OpenSSH-Server-In-TCP (alle Adressen) abgeschaltet'
        }
        if (-not (Get-Service sshd -ErrorAction SilentlyContinue)) { throw 'OpenSSH-Server liess sich nicht installieren (Windows-Update erreichbar?).' }
        Meldung 'gesetzt' 'OpenSSH-Server installiert'
    }
    $dienst = Get-Service sshd
    if ($dienst.StartType -eq 'Automatic' -and $dienst.Status -eq 'Running') {
        Meldung 'war schon so' 'SSH-Dienst automatisch und gestartet'
    } else {
        Set-Service sshd -StartupType Automatic
        Start-Service sshd
        Meldung 'gesetzt' 'SSH-Dienst automatisch und gestartet'
    }

    # Nur melden, nicht aendern: eine vorhandene offene Regel hat jemand bewusst so gelassen.
    $offen = Get-NetFirewallRule -Name 'OpenSSH-Server-In-TCP' -ErrorAction SilentlyContinue
    if ($offen -and $offen.Enabled -eq 'True' -and @(($offen | Get-NetFirewallAddressFilter).RemoteAddress) -contains 'Any') {
        Meldung 'HINWEIS' 'Regel OpenSSH-Server-In-TCP erlaubt SSH von ALLEN Adressen (unveraendert gelassen).'
        Meldung '' 'Abschalten, falls nicht gewollt: Disable-NetFirewallRule -Name OpenSSH-Server-In-TCP'
    }

    $regelName = 'HaelpMi-Leitstand-SSH-In'
    $regel = Get-NetFirewallRule -Name $regelName -ErrorAction SilentlyContinue
    if (-not $regel) {
        New-NetFirewallRule -Name $regelName -DisplayName 'HaelpMi Leitstand SSH' -Direction Inbound -Protocol TCP `
            -LocalPort 22 -Action Allow -Profile Any -RemoteAddress $LeitstandIp | Out-Null
        Meldung 'gesetzt' "Firewall-Regel $regelName neu: SSH nur von $LeitstandIp"
    } else {
        $adressen = @(($regel | Get-NetFirewallAddressFilter).RemoteAddress)
        if ($adressen -contains $LeitstandIp) {
            Meldung 'war schon so' "Firewall-Regel $regelName erlaubt $LeitstandIp"
        } else {
            $neu = @($adressen | Where-Object { $_ -ne 'Any' }) + $LeitstandIp
            Set-NetFirewallRule -Name $regelName -RemoteAddress $neu
            Meldung 'gesetzt' "Firewall-Regel ${regelName}: $LeitstandIp angehaengt (jetzt $($neu -join ', '))"
        }
        if ($regel.Enabled -ne 'True') {
            Enable-NetFirewallRule -Name $regelName
            Meldung 'gesetzt' "Firewall-Regel $regelName eingeschaltet"
        }
    }

    $datei = 'C:\ProgramData\ssh\administrators_authorized_keys'
    $zeilen = if (Test-Path $datei) { @(Get-Content $datei) } else { @() }
    if ($zeilen -contains $Schluessel) {
        Meldung 'war schon so' 'Leitstand-Schluessel in administrators_authorized_keys'
    } else {
        Set-Content $datei (@($zeilen | Where-Object { $_ }) + $Schluessel) -Encoding ascii
        Meldung 'gesetzt' 'Leitstand-Schluessel in administrators_authorized_keys angehaengt'
    }
    # sshd ignoriert die Datei, wenn andere Konten sie lesen oder aendern duerfen.
    icacls $datei /inheritance:r /grant '*S-1-5-32-544:F' /grant '*S-1-5-18:F' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "icacls endete mit $LASTEXITCODE" }
    Meldung 'ok' 'Rechte der Schluesseldatei: nur Administratoren und SYSTEM'
}

function Eigene-Ips {
    @(Get-NetIPAddress -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '127.*' -and $_.IPAddress -notlike '169.254.*' } |
        Select-Object -ExpandProperty IPAddress)
}

Write-Host "Diese VM ($env:COMPUTERNAME):" -ForegroundColor Cyan
& $eintragen -Schluessel $schluessel -LeitstandIp $LeitstandIp | Out-Host

$fehler = @()
$ohneSchluessel = $ZielIps.Count -gt 0 -and -not (Test-Path $VerteilSchluessel)
if ($ohneSchluessel) {
    Write-Host ''
    Write-Host "Diese VM ist eingetragen. User-VMs übersprungen ($($ZielIps -join ', ')): Verteil-Schlüssel $VerteilSchluessel fehlt." -ForegroundColor Yellow
    Write-Host "Auf jeder User-VM im Menü denselben Punkt lokal wählen. Oder hier 'Einrichten' ausführen (legt den Schlüssel an), die Schlüsselzeile auf den User-VMs bei 'Einrichten' einfügen und diesen Punkt wiederholen." -ForegroundColor Yellow
} elseif ($ZielIps.Count -gt 0) {
    # Der Block geht über die Standardeingabe; die Kommandozeile von cmd.exe auf der Gegenseite
    # wäre für ihn zu kurz (8191 Zeichen). Der kleine Starter liest ihn und führt ihn aus.
    $starter = '$c = [Console]::In.ReadToEnd(); & ([scriptblock]::Create($c))'
    $starterKodiert = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($starter))
    $code = "& { $eintragen } -Schluessel '$schluessel' -LeitstandIp '$LeitstandIp'"
    $sshOptionen = @('-i', $VerteilSchluessel, '-o', 'BatchMode=yes', '-o', 'StrictHostKeyChecking=accept-new', '-o', 'ConnectTimeout=10')
    $OutputEncoding = [Text.UTF8Encoding]::new($false)
    foreach ($ip in $ZielIps) {
        Write-Host ''
        Write-Host "User-VM $ip (Konto $ZielNutzer):" -ForegroundColor Cyan
        $code | & ssh.exe @sshOptionen "${ZielNutzer}@${ip}" "powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $starterKodiert" | Out-Host
        if ($LASTEXITCODE -ne 0) {
            Write-Host "SSH zu $ip endete mit $LASTEXITCODE. Läuft die VM, stimmt die IP, wurde dort 'Einrichten' mit der Schlüsselzeile dieser VM ausgeführt? Sonst auf $ip im Menü denselben Punkt lokal wählen." -ForegroundColor Yellow
            $fehler += $ip
        }
    }
}

Write-Host ''
Write-Host 'Diese Angaben an den Leitstand schicken:' -ForegroundColor Cyan
Write-Host "  SSH-Konto: $env:USERNAME$(if ($ZielIps.Count -gt 0) { " (User-VMs: $ZielNutzer)" })"
Write-Host "  Diese VM ($env:COMPUTERNAME): $((Eigene-Ips) -join ', ')"
foreach ($ip in $ZielIps) {
    $status = if ($ohneSchluessel) { 'übersprungen, siehe oben' } elseif ($fehler -contains $ip) { 'FEHLER, siehe oben' } else { 'eingetragen' }
    Write-Host "  User-VM: $ip ($status)"
}
if ($ohneSchluessel -or $fehler.Count -gt 0) { exit 1 }
