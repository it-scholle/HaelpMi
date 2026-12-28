#!/usr/bin/env bash
# Richtet die Handtest-VMs auf pve-nzxt ein: Quelle (Admin) und zwei Vollklone (User).
# Als root auf dem PVE-Host. Ablauf und Windows-Schritt: docs/betrieb.md, "Handtest-VMs".
#
#   pve-handtest-einrichten.sh [Optionen] klonen         Quelle herunterfahren, Vollklone anlegen, onboot 0
#   pve-handtest-einrichten.sh [Optionen] ips            IPv4-Adressen aller drei VMs (Gast-Agent)
#   pve-handtest-einrichten.sh [Optionen] snapshot       VMs herunterfahren, Snapshot anlegen, VMs bleiben aus
#   pve-handtest-einrichten.sh [Optionen] zuruecksetzen  auf den Snapshot zurücksetzen (bleiben aus), fragt nach
#
# Optionen:
#   --trocken            nur ausgeben, was geändert würde (Lesezugriffe laufen trotzdem)
#   --quelle <vmid>      Default 9110 (Name muss haelpmi-manual sein, siehe --quell-name)
#   --quell-name <name>  Default haelpmi-manual
#   --klon <vmid>=<name> Default 9111=haelpmi-manual-2 und 9112=haelpmi-manual-3 (mehrfach angeben)
#   --storage <name>     Ziel-Storage der Klone (Default: wie die Quelle)
#   --snapshot <name>    Default sauber
#   --nur-klone          zuruecksetzen: die Quelle (Admin-VM) nicht zurücksetzen
#   --ja                 zuruecksetzen ohne Rückfrage
#
# Idempotent: Klone, die dieses Skript angelegt hat (Tag haelpmi-handtest), werden nicht erneut
# geklont. Belegt eine andere VM oder ein Container eine Klon-ID, bricht das Skript ab.
# Exit 0 = ok, 1 = Fehler, 2 = Aufruf falsch.
set -euo pipefail

QUELLE=9110
QUELL_NAME=haelpmi-manual
KLONE=()
STORAGE=''
SNAPSHOT=sauber
TROCKEN=0
NUR_KLONE=0
JA=0
TAG=haelpmi-handtest
SHUTDOWN_TIMEOUT=300
PVE_ETC="${PVE_ETC:-/etc/pve}"

log() { printf '%s %s\n' "$(date '+%F %T')" "$*" >&2; }
abbruch() { log "FEHLER: $*"; exit 1; }
hilfe() { sed -n '2,/^set /{/^#/s/^# \{0,1\}//p}' "$0"; }

# Führt ändernde Befehle aus bzw. zeigt sie im Trockenlauf nur an.
aendere() {
    if [[ "$TROCKEN" == 1 ]]; then
        log "TROCKEN: $*"
    else
        log "> $*"
        "$@"
    fi
}

befehl=''
while [[ $# -gt 0 ]]; do
    case "$1" in
        --trocken) TROCKEN=1 ;;
        --nur-klone) NUR_KLONE=1 ;;
        --ja) JA=1 ;;
        --quelle) QUELLE="${2:?--quelle braucht eine VMID}"; shift ;;
        --quell-name) QUELL_NAME="${2:?--quell-name braucht einen Namen}"; shift ;;
        --klon) KLONE+=("${2:?--klon braucht <vmid>=<name>}"); shift ;;
        --storage) STORAGE="${2:?--storage braucht einen Namen}"; shift ;;
        --snapshot) SNAPSHOT="${2:?--snapshot braucht einen Namen}"; shift ;;
        -h|--help) hilfe; exit 0 ;;
        klonen|ips|snapshot|zuruecksetzen) befehl="$1" ;;
        *) echo "Unbekannter Parameter: $1" >&2; hilfe >&2; exit 2 ;;
    esac
    shift
done
[[ -n "$befehl" ]] || { hilfe >&2; exit 2; }
[[ ${#KLONE[@]} -gt 0 ]] || KLONE=("9111=haelpmi-manual-2" "9112=haelpmi-manual-3")

[[ "$QUELLE" =~ ^[0-9]+$ ]] || { echo "Ungültige VMID: $QUELLE" >&2; exit 2; }
klon_ids=()
declare -A klon_name=()
for k in "${KLONE[@]}"; do
    [[ "$k" =~ ^([0-9]+)=([A-Za-z0-9.-]+)$ ]] || { echo "Ungültig: --klon $k (erwartet <vmid>=<name>)" >&2; exit 2; }
    [[ "${BASH_REMATCH[1]}" != "$QUELLE" ]] || { echo "Klon-ID gleich Quelle: $k" >&2; exit 2; }
    klon_ids+=("${BASH_REMATCH[1]}")
    klon_name[${BASH_REMATCH[1]}]="${BASH_REMATCH[2]}"
done
alle_ids=("$QUELLE" "${klon_ids[@]}")

command -v qm >/dev/null || abbruch "qm nicht gefunden - das Skript läuft nur auf dem PVE-Host."
[[ "$(id -u)" == 0 ]] || abbruch "bitte als root ausführen."

# --- Abfragen (ändern nichts) ---------------------------------------------------------------

# Clusterweit, auch Container: eine belegte ID darf nie überschrieben werden.
id_belegt() { compgen -G "$PVE_ETC/nodes/*/qemu-server/$1.conf" >/dev/null || compgen -G "$PVE_ETC/nodes/*/lxc/$1.conf" >/dev/null; }
ist_qemu_lokal() { [[ -f "$PVE_ETC/qemu-server/$1.conf" ]]; }
conf_wert() { qm config "$1" | sed -n "s/^$2: //p"; }
vm_status() { qm status "$1" | awk '{print $2}'; }
hat_tag() { conf_wert "$1" tags | tr -s ';,' '\n' | grep -qx "$TAG"; }
# listsnapshot: je Zeile "`-> <name> <datum> <beschreibung>"; nur der Name zählt.
hat_snapshot() {
    local liste
    liste="$(qm listsnapshot "$1")"
    awk -v s="$SNAPSHOT" '{ sub(/^[^-]*-> /, "") } $1 == s { gefunden = 1 } END { exit !gefunden }' <<<"$liste"
}
macs() { qm config "$1" | grep -E '^net[0-9]+:' | grep -oE '([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}' | tr '[:lower:]' '[:upper:]' || true; }
smbios_uuid() { conf_wert "$1" smbios1 | grep -oE 'uuid=[0-9a-fA-F-]+' | cut -d= -f2 || true; }

pruefe_quelle() {
    ist_qemu_lokal "$QUELLE" || abbruch "VM $QUELLE gibt es auf diesem Node nicht."
    local name
    name="$(conf_wert "$QUELLE" name)"
    [[ "$name" == "$QUELL_NAME" ]] || abbruch "VM $QUELLE heißt '$name', erwartet '$QUELL_NAME' - falsche VM?"
}

# Ein Klon gilt als "von diesem Skript", wenn er lokal liegt, richtig heißt und den Tag trägt.
pruefe_klon_eigen() { # <vmid>
    ist_qemu_lokal "$1" && [[ "$(conf_wert "$1" name)" == "${klon_name[$1]}" ]] && hat_tag "$1"
}

# --- Ändernde Schritte ----------------------------------------------------------------------

herunterfahren() { # <vmid>
    local id="$1"
    if [[ "$(vm_status "$id")" == stopped ]]; then
        log "VM $id ist schon aus."
        return 0
    fi
    aendere qm shutdown "$id" --timeout "$SHUTDOWN_TIMEOUT" || true
    [[ "$TROCKEN" == 1 || "$(vm_status "$id")" == stopped ]] \
        || abbruch "VM $id ist nach ${SHUTDOWN_TIMEOUT}s nicht aus. In Windows nachsehen (offene Dialoge?), dann erneut starten."
}

onboot_aus() { # <vmid>
    if [[ "$(conf_wert "$1" onboot)" == 1 ]]; then
        aendere qm set "$1" --onboot 0
    else
        log "VM $1: kein Autostart (onboot 0) - war schon so."
    fi
}

tag_setzen() { # <vmid>
    hat_tag "$1" && return 0
    local tags
    tags="$(conf_wert "$1" tags)"
    aendere qm set "$1" --tags "${tags:+$tags;}$TAG"
}

# PVE vergibt beim Klonen neue MACs und eine neue SMBIOS-UUID; hier wird das nur geprüft und
# bei Bedarf nachgeholt, weil doppelte MACs im selben Netz DHCP und ARP durcheinanderbringen.
macs_eindeutig() { # <vmid>
    local id="$1" andere zeile schluessel wert neu
    andere="$(for o in "${alle_ids[@]}"; do [[ "$o" == "$id" ]] || ! ist_qemu_lokal "$o" || macs "$o"; done)"
    while IFS= read -r zeile; do
        schluessel="${zeile%%:*}"
        wert="${zeile#*: }"
        local mac
        mac="$(grep -oE '([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}' <<<"$wert" | tr '[:lower:]' '[:upper:]' || true)"
        [[ -n "$mac" ]] || continue
        if grep -qx "$mac" <<<"$andere"; then
            # Ohne MAC im Wert würfelt PVE eine neue.
            neu="$(sed -E 's/^([a-z0-9]+)=([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}/\1/; s/,macaddr=([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}//' <<<"$wert")"
            log "VM $id: $schluessel hat dieselbe MAC wie eine andere Handtest-VM, wird neu vergeben."
            aendere qm set "$id" "--$schluessel" "$neu"
        else
            log "VM $id: $schluessel MAC $mac eindeutig."
        fi
    done < <(qm config "$id" | grep -E '^net[0-9]+:')

    local u q
    u="$(smbios_uuid "$id")"
    q="$(smbios_uuid "$QUELLE")"
    if [[ -n "$u" && "$u" == "$q" ]]; then
        local smbios
        smbios="$(conf_wert "$id" smbios1)"
        aendere qm set "$id" --smbios1 "${smbios/uuid=$u/uuid=$(cat /proc/sys/kernel/random/uuid)}"
    fi
}

klonen() {
    pruefe_quelle
    local id
    for id in "${klon_ids[@]}"; do
        if id_belegt "$id" && ! pruefe_klon_eigen "$id"; then
            local hinweis=''
            # Abbruch zwischen "qm clone" und dem Tag: dann passt nur der Name.
            ist_qemu_lokal "$id" && [[ "$(conf_wert "$id" name)" == "${klon_name[$id]}" ]] \
                && hinweis=" Ist es ein abgebrochener Klon dieses Skripts: qm set $id --tags $TAG, dann erneut."
            abbruch "ID $id ist schon belegt (nicht als '${klon_name[$id]}' mit Tag $TAG). Nichts geändert.$hinweis"
        fi
    done

    local fehlt=0
    for id in "${klon_ids[@]}"; do pruefe_klon_eigen "$id" || fehlt=1; done
    # Läuft die Admin-VM und sind alle Klone schon da, wird sie nicht unnötig heruntergefahren.
    [[ "$fehlt" == 0 ]] || herunterfahren "$QUELLE"
    onboot_aus "$QUELLE"
    for id in "${klon_ids[@]}"; do
        if pruefe_klon_eigen "$id"; then
            log "VM $id (${klon_name[$id]}) gibt es schon - nicht erneut geklont."
        else
            aendere qm clone "$QUELLE" "$id" --name "${klon_name[$id]}" --full 1 ${STORAGE:+--storage "$STORAGE"}
            [[ "$TROCKEN" == 1 ]] && continue
        fi
        tag_setzen "$id"
        onboot_aus "$id"
        macs_eindeutig "$id"
    done
    log "Fertig. Weiter mit dem Windows-Schritt (docs/betrieb.md, Handtest-VMs)."
}

ips() {
    local id
    for id in "${alle_ids[@]}"; do
        ist_qemu_lokal "$id" || { printf '%s\t(gibt es nicht)\n' "$id"; continue; }
        if [[ "$(vm_status "$id")" != running ]]; then
            printf '%s\t%s\t(aus)\n' "$id" "$(conf_wert "$id" name)"
            continue
        fi
        local json adressen
        if ! json="$(qm guest cmd "$id" network-get-interfaces 2>/dev/null)"; then
            printf '%s\t%s\t(Gast-Agent antwortet nicht)\n' "$id" "$(conf_wert "$id" name)"
            continue
        fi
        adressen="$(python3 -I -c '
import json, sys
for nic in json.load(sys.stdin):
    for a in nic.get("ip-addresses", []):
        ip = a.get("ip-address", "")
        if a.get("ip-address-type") == "ipv4" and not ip.startswith(("127.", "169.254.")):
            print(ip)
' <<<"$json" | paste -sd ' ')"
        printf '%s\t%s\t%s\n' "$id" "$(conf_wert "$id" name)" "${adressen:-(noch keine IPv4)}"
    done
}

snapshot() {
    pruefe_quelle
    local id
    for id in "${klon_ids[@]}"; do
        pruefe_klon_eigen "$id" || abbruch "VM $id ist kein Handtest-Klon dieses Skripts - erst 'klonen' ausführen."
    done
    for id in "${alle_ids[@]}"; do
        if hat_snapshot "$id"; then
            log "VM $id: Snapshot $SNAPSHOT gibt es schon - nicht überschrieben."
        else
            herunterfahren "$id"
            aendere qm snapshot "$id" "$SNAPSHOT" --description "Handtest-Grundstand nach handtest-vm-einrichten.ps1"
        fi
        herunterfahren "$id"
        onboot_aus "$id"
    done
}

zuruecksetzen() {
    pruefe_quelle
    local id ziele=("${alle_ids[@]}")
    [[ "$NUR_KLONE" == 0 ]] || ziele=("${klon_ids[@]}")
    for id in "${ziele[@]}"; do
        [[ "$id" == "$QUELLE" ]] || pruefe_klon_eigen "$id" || abbruch "VM $id ist kein Handtest-Klon dieses Skripts."
        hat_snapshot "$id" || abbruch "VM $id hat keinen Snapshot $SNAPSHOT."
    done
    if [[ "$JA" == 0 && "$TROCKEN" == 0 ]]; then
        echo "Zurücksetzen auf '$SNAPSHOT': ${ziele[*]}. Alles, was auf diesen VMs seit dem Snapshot" >&2
        echo "entstanden ist, geht verloren (auf der Admin-VM auch ungepushte Arbeit und gebaute Installer;" >&2
        echo "mit --nur-klone bleibt sie unberührt). Fortfahren? Zum Bestätigen 'ja' eingeben:" >&2
        local antwort
        read -r antwort || abbruch "keine Eingabe, nichts geändert. Ohne Rückfrage: --ja."
        [[ "$antwort" == ja ]] || abbruch "abgebrochen, nichts geändert."
    fi
    for id in "${ziele[@]}"; do
        herunterfahren "$id"
        aendere qm rollback "$id" "$SNAPSHOT"
    done
}

"$befehl"
