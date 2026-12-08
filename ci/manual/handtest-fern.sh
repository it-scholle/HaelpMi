#!/usr/bin/env bash
# Fernsteuerung der Handtest-VMs vom Leitstand aus (Linux, eigener SSH-Schlüssel).
#
# Ablauf bei jeder neuen Entwicklungsversion:
#   1. Ein Mensch installiert bzw. aktualisiert den Admin-Installer auf 9110
#      (oder: installieren-admin <datei>, wenn HälpMi dort schon eingerichtet ist).
#   2. verteilen: holt den im Admin-Installer eingebetteten User-Installer von 9110
#      (Installationsordner\HaelpMi-User-Setup.exe, gleiche Kundengruppe) und kopiert ihn
#      auf die User-VMs.
#   3. installieren: installiert ihn dort still (Erstinstallation mit vorab geschriebener
#      settings.json, sonst Update).
#
# Voraussetzung: Auf den VMs ist der Leitstand-Schlüssel eingetragen (Handtest-Menü,
# Punkt „Leitstand-Zugang eintragen“). Werte stehen in der Konfigurationsdatei (merken).
# Läuft nichts auf Proxmox; VMs starten oder zurücksetzen gehört nicht hierher.
# PowerShell-Code steht absichtlich in einfachen Anführungszeichen und wird erst auf der VM ausgewertet.
# shellcheck disable=SC2016,SC2029
set -euo pipefail

KONFIG="${HM_FERN_KONFIG:-${XDG_CONFIG_HOME:-$HOME/.config}/haelpmi-handtest/fern.conf}"
ZWISCHENABLAGE="${HM_FERN_CACHE:-${XDG_CACHE_HOME:-$HOME/.cache}/haelpmi-handtest}"
# Ordner im Profil des SSH-Kontos auf den VMs; relativ, damit scp ihn ohne Laufwerk findet.
ENTFERNT_ORDNER='HaelpMi-Fern'
USER_SETUP='HaelpMi-User-Setup.exe'
TROCKEN=0

ADMIN_IP=''
USER_IPS=''
SSH_NUTZER=''
SSH_SCHLUESSEL="$HOME/.ssh/haelpmi-handtest_ed25519"
RAUM='Handtest'

hilfe() {
  cat <<EOF
Aufruf: $(basename "$0") [--trocken] <befehl> [argumente]

Befehle:
  merken --admin <ip> --user <ip>[,<ip>] --nutzer <konto> [--schluessel <datei>] [--raum <name>]
                        Werte in $KONFIG speichern
  pruefen [<ip>...]     SSH-Test, Rechnername, HälpMi-Version, Rolle, laufender Agent (Standard: alle)
  verteilen             User-Installer von der Admin-VM holen und auf die User-VMs kopieren
  installieren [<ip>...]
                        User-Installer still installieren bzw. aktualisieren (Standard: alle User-VMs)
                        Optionen: --raum <name> --raumnummer <nr> (nur Erstinstallation; Standard
                        Raum aus der Konfiguration, Raumnummer = Rechnername)
  installieren-admin <datei>
                        Admin-Installer (HaelpMi-Setup-Admin-*.exe) auf die Admin-VM kopieren und
                        still aktualisieren; nur, wenn HälpMi dort schon eingerichtet ist
  deinstallieren <ip>... [--auch-admin]
                        HälpMi still deinstallieren (löscht auch %ProgramData%\\HaelpMi);
                        die Admin-VM nur mit --auch-admin
  logs <ip> [<zeilen>]  Logdateien in %ProgramData%\\HaelpMi auflisten und das Ende von agent.log, config.log, crash.log
                        sowie des letzten Installer-Logs zeigen (Standard 40 Zeilen)

--trocken zeigt, was passieren würde, ohne SSH-Verbindung.
EOF
}

fehler() { echo "FEHLER: $*" >&2; exit 1; }
wert_da() { [[ $# -ge 2 && "$2" != --* ]] || fehler "$1 braucht einen Wert."; }
hinweis() { echo "$*" >&2; }

lade_konfig() {
  if [[ -f "$KONFIG" ]]; then
    # shellcheck source=/dev/null
    source "$KONFIG"
  fi
}

ist_ip() { [[ "$1" =~ ^[0-9]{1,3}(\.[0-9]{1,3}){3}$ ]]; }

brauche_konfig() {
  [[ -n "$ADMIN_IP" && -n "$USER_IPS" && -n "$SSH_NUTZER" ]] ||
    fehler "Konfiguration unvollständig ($KONFIG). Zuerst: $(basename "$0") merken --admin <ip> --user <ip>,<ip> --nutzer <konto>"
  [[ -f "$SSH_SCHLUESSEL" ]] || fehler "SSH-Schlüssel $SSH_SCHLUESSEL fehlt."
}

# Einfache Anführungszeichen für PowerShell-Zeichenketten verdoppeln.
ps_text() { printf "'%s'" "${1//\'/\'\'}"; }

# Kleiner Starter: liest das eigentliche Skript von der Standardeingabe. Die Kommandozeile von
# cmd.exe (Standard-Shell von OpenSSH unter Windows) wäre für die Skripte zu kurz.
STARTER="$(printf '%s' '$c = [Console]::In.ReadToEnd(); & ([scriptblock]::Create($c))' | iconv -f UTF-8 -t UTF-16LE | base64 -w0)"

ssh_optionen() {
  printf '%s\n' -i "$SSH_SCHLUESSEL" -o BatchMode=yes -o StrictHostKeyChecking=accept-new \
    -o ConnectTimeout=10 -o IdentitiesOnly=yes
}

# Führt PowerShell-Code (Standardeingabe) auf der VM aus. Der Code muss ASCII sein: Umlaute kämen
# je nach Codepage der Gegenseite verstümmelt an.
ps_auf() {
  local ip="$1" titel="$2"
  if ((TROCKEN)); then
    echo "[trocken] $ip: $titel"
    cat >/dev/null
    return 0
  fi
  local -a opt
  mapfile -t opt < <(ssh_optionen)
  ssh "${opt[@]}" "$SSH_NUTZER@$ip" \
    "powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $STARTER"
}

scp_nach() {
  local ip="$1" quelle="$2"
  if ((TROCKEN)); then echo "[trocken] scp $quelle -> $ip:$ENTFERNT_ORDNER/"; return 0; fi
  local -a opt
  mapfile -t opt < <(ssh_optionen)
  scp -q "${opt[@]}" "$quelle" "$SSH_NUTZER@$ip:$ENTFERNT_ORDNER/"
}

scp_von() {
  local ip="$1" quelle="$2" ziel="$3"
  if ((TROCKEN)); then echo "[trocken] scp $ip:$quelle -> $ziel"; return 0; fi
  local -a opt
  mapfile -t opt < <(ssh_optionen)
  scp -q "${opt[@]}" "$SSH_NUTZER@$ip:$quelle" "$ziel"
}

# Gemeinsamer PowerShell-Vorspann: Installationsdaten aus dem Deinstallationsschlüssel lesen.
# AppId aus installer/HaelpMiCommon.iss.inc; Admin- und User-Installer teilen sie.
PS_VORSPANN='
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$appId = "{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1"
$schluessel = @("HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\$appId",
    "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\$appId") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
$installiert = if ($schluessel) { Get-ItemProperty $schluessel } else { $null }
$daten = Join-Path $env:ProgramData "HaelpMi"
$fern = Join-Path $env:USERPROFILE "'"$ENTFERNT_ORDNER"'"
function Rolle {
    if (-not $installiert) { return "-" }
    $d = Join-Path $installiert.InstallLocation "deployment.json"
    if (-not (Test-Path $d)) { return "unbekannt" }
    switch ("$((Get-Content $d -Raw | ConvertFrom-Json).Role)") { "0" { "User" } "1" { "Admin" } default { "$_" } }
}
function Agent-Sitzungen {
    @(Get-Process HaelpMi.Agent -ErrorAction SilentlyContinue | ForEach-Object { $_.SessionId }) -join ","
}
'

# --- Befehle ----------------------------------------------------------------------------------

befehl_merken() {
  local admin='' user='' nutzer='' schluessel="$SSH_SCHLUESSEL" raum="$RAUM"
  while (($#)); do
    case "$1" in
      --admin) wert_da "$@"; admin="$2"; shift 2 ;;
      --user) wert_da "$@"; user="$2"; shift 2 ;;
      --nutzer) wert_da "$@"; nutzer="$2"; shift 2 ;;
      --schluessel) wert_da "$@"; schluessel="$2"; shift 2 ;;
      --raum) wert_da "$@"; raum="$2"; shift 2 ;;
      *) fehler "Unbekannte Option $1" ;;
    esac
  done
  ist_ip "$admin" || fehler "--admin braucht eine IPv4-Adresse."
  local ips=() ip
  IFS=',' read -ra ips <<<"$user"
  ((${#ips[@]})) || fehler "--user braucht mindestens eine IPv4-Adresse."
  for ip in "${ips[@]}"; do
    ist_ip "$ip" || fehler "--user: '$ip' ist keine IPv4-Adresse."
    [[ "$ip" != "$admin" ]] || fehler "--user enthält die Admin-IP $admin."
  done
  [[ "$nutzer" =~ ^[A-Za-z0-9._-]{1,64}$ ]] || fehler "--nutzer: Windows-Konto (Buchstaben, Ziffern, . _ -)."
  [[ "$raum" =~ ^[A-Za-z0-9\ ._-]{1,40}$ ]] || fehler "--raum: höchstens 40 Zeichen, Buchstaben, Ziffern, Leerzeichen, . _ - (ohne Umlaute)."
  if ((TROCKEN)); then echo "[trocken] würde $KONFIG schreiben"; return 0; fi
  mkdir -p "$(dirname "$KONFIG")"
  (
    umask 077
    {
      printf 'ADMIN_IP=%q\n' "$admin"
      printf 'USER_IPS=%q\n' "${ips[*]}"
      printf 'SSH_NUTZER=%q\n' "$nutzer"
      printf 'SSH_SCHLUESSEL=%q\n' "$schluessel"
      printf 'RAUM=%q\n' "$raum"
    } >"$KONFIG"
  )
  echo "Gespeichert in $KONFIG"
}

alle_ips() {
  # shellcheck disable=SC2086 # USER_IPS ist eine Liste mit Leerzeichen
  printf '%s\n' "$ADMIN_IP" $USER_IPS
}

befehl_pruefen() {
  brauche_konfig
  local ips=("$@") ip fehlschlaege=0
  ((${#ips[@]})) || mapfile -t ips < <(alle_ips)
  for ip in "${ips[@]}"; do
    ist_ip "$ip" || fehler "'$ip' ist keine IPv4-Adresse."
    echo "== $ip"
    if ! ps_auf "$ip" "Status lesen" <<<"$PS_VORSPANN"'
"Rechnername: $env:COMPUTERNAME"
"HaelpMi:     $(if ($installiert) { $installiert.DisplayVersion } else { "nicht installiert" })"
"Rolle:       $(Rolle)"
$s = Agent-Sitzungen
"Agent:       $(if ($s) { "laeuft (Sitzung $s)" } else { "laeuft nicht" })"
'; then
      hinweis "   keine Verbindung. Läuft die VM, stimmt die IP, ist der Leitstand-Zugang eingetragen?"
      fehlschlaege=$((fehlschlaege + 1))
    fi
  done
  ((fehlschlaege == 0))
}

befehl_verteilen() {
  brauche_konfig
  echo "== Admin-VM $ADMIN_IP: eingebetteten User-Installer bereitstellen"
  local info
  info="$(ps_auf "$ADMIN_IP" "User-Installer aus dem Installationsordner kopieren" <<<"$PS_VORSPANN"'
if (-not $installiert) { throw "HaelpMi ist auf der Admin-VM nicht installiert. Zuerst den Admin-Installer dort installieren." }
if ((Rolle) -ne "Admin") { throw "Auf dieser VM ist HaelpMi mit Rolle $(Rolle) installiert, nicht Admin." }
$quelle = Join-Path $installiert.InstallLocation "'"$USER_SETUP"'"
if (-not (Test-Path $quelle)) { throw "$quelle fehlt. Admin-Installer erneut ausfuehren (Reparatur)." }
New-Item -ItemType Directory -Force -Path $fern | Out-Null
Copy-Item $quelle $fern -Force
"version=$($installiert.DisplayVersion)"
"sha256=$((Get-FileHash (Join-Path $fern "'"$USER_SETUP"'") -Algorithm SHA256).Hash)"
')" || fehler "Admin-VM $ADMIN_IP: User-Installer nicht bereitgestellt (Meldung oben)."
  if ((TROCKEN)); then
    echo "$info"
    info=$'version=TROCKEN\nsha256=0000000000000000000000000000000000000000000000000000000000000000'
  fi
  local version sha
  version="$(sed -n 's/^version=\([0-9A-Za-z.+-]*\)\r\{0,1\}$/\1/p' <<<"$info")"
  sha="$(sed -n 's/^sha256=\([0-9A-Fa-f]*\)\r\{0,1\}$/\1/p' <<<"$info" | tr 'A-F' 'a-f')"
  [[ -n "$version" ]] || fehler "Keine Version von der Admin-VM erhalten: $info"
  [[ ${#sha} -eq 64 ]] || fehler "Keine Prüfsumme von der Admin-VM erhalten: $info"
  echo "   Version $version"

  local lokal="$ZWISCHENABLAGE/$version/$USER_SETUP"
  ((TROCKEN)) || mkdir -p "$(dirname "$lokal")"
  scp_von "$ADMIN_IP" "$ENTFERNT_ORDNER/$USER_SETUP" "$lokal"
  if ! ((TROCKEN)); then
    [[ "$(sha256sum "$lokal" | cut -d' ' -f1)" == "$sha" ]] || fehler "Prüfsumme nach dem Holen stimmt nicht ($lokal)."
  fi

  local ip fehlschlaege=0
  # shellcheck disable=SC2086
  for ip in $USER_IPS; do
    echo "== User-VM $ip"
    if ps_auf "$ip" "Zielordner anlegen" <<<"$PS_VORSPANN"'New-Item -ItemType Directory -Force -Path $fern | Out-Null' &&
      scp_nach "$ip" "$lokal" &&
      ps_auf "$ip" "Prüfsumme vergleichen" <<<"$PS_VORSPANN"'
$h = (Get-FileHash (Join-Path $fern "'"$USER_SETUP"'") -Algorithm SHA256).Hash.ToLower()
if ($h -ne "'"$sha"'") { throw "Pruefsumme auf der VM stimmt nicht." }
"kopiert nach $fern"
'; then :; else
      hinweis "   Verteilen an $ip fehlgeschlagen."
      fehlschlaege=$((fehlschlaege + 1))
    fi
  done
  ((fehlschlaege == 0)) || exit 1
  echo "Fertig. Version $version liegt auf den User-VMs; weiter mit: $(basename "$0") installieren"
}

# PowerShell für eine stille Installation. Erwartet $Setup, $Raum, $Raumnummer, $NurUpdate.
# Danach: Prozesse, die der Installer in der SSH-Sitzung gestartet hat, beenden (sie hätten keinen
# sichtbaren Desktop) und den Autostart-Task anstoßen.
PS_INSTALLIEREN='
$setupPfad = Join-Path $fern $Setup
if (-not (Test-Path $setupPfad)) { throw "$setupPfad fehlt. Zuerst verteilen." }
$einstellungen = Join-Path $daten "settings.json"
if (-not (Test-Path $einstellungen)) {
    if ($NurUpdate) { throw "HaelpMi ist hier noch nicht eingerichtet; die Erstinstallation macht ein Mensch an der VM." }
    # Ohne settings.json bricht der Installer still ab (Raumangaben fehlen); Felder wie WriteSettingsJson.
    New-Item -ItemType Directory -Force -Path $daten | Out-Null
    $acl = Get-Acl $daten
    $nutzer = New-Object Security.Principal.SecurityIdentifier("S-1-5-32-545")
    $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($nutzer, "Modify", "ContainerInherit,ObjectInherit", "None", "Allow")))
    Set-Acl $daten $acl
    $werte = [ordered]@{
        DeviceId = [guid]::NewGuid().ToString(); ComputerName = $env:COMPUTERNAME
        RoomName = $Raum; RoomNumber = $(if ($Raumnummer) { $Raumnummer } else { $env:COMPUTERNAME })
        IncomingSoundId = "ton-1"; Role = 0; CustomerGroupId = [guid]::Empty.ToString()
        AppliedConfigVersion = 0; FirstRunCompleted = $true }
    [IO.File]::WriteAllText($einstellungen, ($werte | ConvertTo-Json), (New-Object Text.UTF8Encoding($false)))
    "settings.json vorab geschrieben (Raum $($werte.RoomName) / $($werte.RoomNumber))"
}
$vorher = if ($installiert) { $installiert.DisplayVersion } else { "-" }
$log = Join-Path $fern "installer.log"
# Nur auf den Installer warten: -Wait von Windows PowerShell 5.1 wartet auch auf alle Nachfahren,
# darunter der dauerhaft laufende Agent aus [Run].
$p = Start-Process $setupPfad -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=`"$log`"" -PassThru
$null = $p.Handle
if (-not $p.WaitForExit(600000)) { throw "Installer laeuft laenger als 10 Minuten; Log: $log" }
if ($p.ExitCode -ne 0) { throw "Installer endete mit $($p.ExitCode); Log: $log (logs-Befehl zeigt es)" }
Start-Sleep -Seconds 5
$eigen = (Get-Process -Id $PID).SessionId
Get-Process HaelpMi.Agent, HaelpMi.Config, HaelpMi.Notify -ErrorAction SilentlyContinue |
    Where-Object SessionId -EQ $eigen | Stop-Process -Force
$schluessel = @("HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\$appId",
    "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\$appId") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $schluessel) { throw "Installer meldete Erfolg, aber HaelpMi ist nicht registriert; Log: $log" }
$installiert = Get-ItemProperty $schluessel
"installiert: $vorher -> $($installiert.DisplayVersion), Rolle $(Rolle)"
# ANNAHME: Der Autostart-Task (Principal Gruppe Benutzer) startet auf Anforderung in der angemeldeten Sitzung.
schtasks.exe /Run /TN "HaelpMi Agent" | Out-Null
Start-Sleep -Seconds 5
$s = @(Get-Process HaelpMi.Agent -ErrorAction SilentlyContinue | Where-Object SessionId -NE $eigen | ForEach-Object { $_.SessionId })
if ($s.Count -gt 0) { "Agent laeuft in Sitzung $($s -join ",")" }
else { "WARNUNG: Agent laeuft in keiner Anmeldesitzung. Er startet bei der naechsten Windows-Anmeldung (Autostart)." }
'

befehl_installieren() {
  brauche_konfig
  local ips=() raum="$RAUM" raumnummer=''
  while (($#)); do
    case "$1" in
      --raum) wert_da "$@"; raum="$2"; shift 2 ;;
      --raumnummer) wert_da "$@"; raumnummer="$2"; shift 2 ;;
      -*) fehler "Unbekannte Option $1" ;;
      *) ips+=("$1"); shift ;;
    esac
  done
  [[ "$raum" =~ ^[A-Za-z0-9\ ._-]{1,40}$ ]] || fehler "--raum: höchstens 40 Zeichen ohne Umlaute."
  [[ -z "$raumnummer" || "$raumnummer" =~ ^[A-Za-z0-9._-]{1,20}$ ]] || fehler "--raumnummer: höchstens 20 Zeichen, Buchstaben, Ziffern, . _ -"
  # shellcheck disable=SC2206
  ((${#ips[@]})) || ips=($USER_IPS)
  local ip fehlschlaege=0
  for ip in "${ips[@]}"; do
    ist_ip "$ip" || fehler "'$ip' ist keine IPv4-Adresse."
    # Der User-Installer würde die Admin-VM zur User-VM machen.
    [[ "$ip" != "$ADMIN_IP" ]] || fehler "$ip ist die Admin-VM; dort: installieren-admin <datei>."
    echo "== $ip"
    if ! ps_auf "$ip" "User-Installer still installieren" <<<"$PS_VORSPANN
\$Setup = $(ps_text "$USER_SETUP"); \$Raum = $(ps_text "$raum"); \$Raumnummer = $(ps_text "$raumnummer"); \$NurUpdate = \$false
$PS_INSTALLIEREN"; then
      hinweis "   Installation auf $ip fehlgeschlagen; Details: $(basename "$0") logs $ip"
      fehlschlaege=$((fehlschlaege + 1))
    fi
  done
  ((fehlschlaege == 0))
}

befehl_installieren_admin() {
  brauche_konfig
  local datei="${1:-}"
  [[ -f "$datei" ]] || fehler "Admin-Installer '$datei' nicht gefunden."
  local name
  name="$(basename "$datei")"
  [[ "$name" =~ ^HaelpMi-Setup-Admin-[0-9A-Za-z.+-]+\.exe$ ]] || fehler "'$name' sieht nicht nach einem Admin-Installer aus (HaelpMi-Setup-Admin-<version>.exe)."
  echo "== Admin-VM $ADMIN_IP"
  ps_auf "$ADMIN_IP" "Zielordner anlegen" <<<"$PS_VORSPANN"'New-Item -ItemType Directory -Force -Path $fern | Out-Null' ||
    fehler "Admin-VM $ADMIN_IP nicht erreichbar; erst: $(basename "$0") pruefen $ADMIN_IP"
  scp_nach "$ADMIN_IP" "$datei" || fehler "Kopieren auf $ADMIN_IP fehlgeschlagen."
  ps_auf "$ADMIN_IP" "Admin-Installer still aktualisieren" <<<"$PS_VORSPANN
if ((Rolle) -ne 'Admin') { throw \"Auf dieser VM ist HaelpMi mit Rolle \$(Rolle) installiert, nicht Admin.\" }
\$Setup = $(ps_text "$name"); \$Raum = ''; \$Raumnummer = ''; \$NurUpdate = \$true
$PS_INSTALLIEREN" || fehler "Update auf $ADMIN_IP fehlgeschlagen; Details: $(basename "$0") logs $ADMIN_IP"
  echo "Weiter mit: $(basename "$0") verteilen && $(basename "$0") installieren"
}

befehl_deinstallieren() {
  brauche_konfig
  local ips=() auch_admin=0 ip
  while (($#)); do
    case "$1" in
      --auch-admin) auch_admin=1; shift ;;
      -*) fehler "Unbekannte Option $1" ;;
      *) ips+=("$1"); shift ;;
    esac
  done
  ((${#ips[@]})) || fehler "Bitte die IPs ausdrücklich angeben."
  for ip in "${ips[@]}"; do
    ist_ip "$ip" || fehler "'$ip' ist keine IPv4-Adresse."
    # Auf der Admin-VM gingen Gruppen, Alarm-Profile und Geräteliste verloren.
    [[ "$ip" != "$ADMIN_IP" ]] || ((auch_admin)) || fehler "$ip ist die Admin-VM; nur mit --auch-admin."
  done
  local fehlschlaege=0
  for ip in "${ips[@]}"; do
    echo "== $ip"
    if ! ps_auf "$ip" "HälpMi still deinstallieren" <<<"$PS_VORSPANN"'
if (-not $installiert) { "nicht installiert" } else {
    $p = Start-Process $installiert.UninstallString.Trim([char]34) -Wait -PassThru -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"
    if ($p.ExitCode -ne 0) { throw "Deinstallation endete mit $($p.ExitCode)" }
    # Inno Setup deinstalliert aus einer Kopie in %TEMP%; deren Ende abwarten.
    $bis = (Get-Date).AddMinutes(2)
    while (((Test-Path $schluessel) -or (Get-Process -Name "_iu*", "unins*" -ErrorAction SilentlyContinue)) -and (Get-Date) -lt $bis) { Start-Sleep -Seconds 1 }
    if (Test-Path $schluessel) { throw "Nach 2 Minuten noch installiert." }
    "deinstalliert: $($installiert.DisplayVersion)"
}
if (Test-Path $daten) { Remove-Item $daten -Recurse -Force; "$daten geloescht" }
'; then
      fehlschlaege=$((fehlschlaege + 1))
    fi
  done
  ((fehlschlaege == 0))
}

befehl_logs() {
  brauche_konfig
  local ip="${1:-}" zeilen="${2:-40}"
  ist_ip "$ip" || fehler "Aufruf: logs <ip> [<zeilen>]"
  [[ "$zeilen" =~ ^[0-9]{1,4}$ ]] || fehler "<zeilen> muss eine Zahl bis 9999 sein."
  ps_auf "$ip" "Logs lesen" <<<"$PS_VORSPANN"'
"Logdateien in ${daten}:"
Get-ChildItem $daten -Filter *.log* -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime |
    ForEach-Object { "  {0:yyyy-MM-dd HH:mm}  {1,10}  {2}" -f $_.LastWriteTime, $_.Length, $_.Name }
foreach ($d in @((Join-Path $daten "agent.log"), (Join-Path $daten "config.log"), (Join-Path $daten "crash.log"), (Join-Path $fern "installer.log"))) {
    if (Test-Path $d) { ""; "== $d (Ende)"; Get-Content $d -Tail '"$zeilen"' }
}
'
}

# --- Hauptteil --------------------------------------------------------------------------------

while [[ "${1:-}" == --* ]]; do
  case "$1" in
    --trocken) TROCKEN=1; shift ;;
    --help | --hilfe) hilfe; exit 0 ;;
    *) fehler "Unbekannte Option $1" ;;
  esac
done
lade_konfig
befehl="${1:-}"
shift || true
case "$befehl" in
  merken) befehl_merken "$@" ;;
  pruefen) befehl_pruefen "$@" ;;
  verteilen) befehl_verteilen ;;
  installieren) befehl_installieren "$@" ;;
  installieren-admin) befehl_installieren_admin "$@" ;;
  deinstallieren) befehl_deinstallieren "$@" ;;
  logs) befehl_logs "$@" ;;
  '' | hilfe) hilfe ;;
  *) hilfe >&2; exit 1 ;;
esac
