#!/usr/bin/env bash
# Erzeugt die beiden Anbieter-Schlüsselpaare (Update, Reserve) in einem neuen, leeren Ausgabeordner außerhalb des Repos.
# Gibt nur öffentliche Werte und Kennungen aus, nie private. Ablauf und Hintergrund: docs/wissen/anbieter-schluessel.md.
# Bricht ab, wenn es als KI-Agent-Benutzer läuft oder wenn Skript, Quellcode oder .NET-Installation für andere Benutzer beschreibbar sind.
#
#   scripts/anbieter-schluessel-erzeugen.sh [ausgabeordner]
#   scripts/anbieter-schluessel-erzeugen.sh --loeschen <ausgabeordner>
set -euo pipefail

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
signer="$repo/src/HaelpMi.UpdateSigner"

abbruch() { echo "Abbruch: $1" >&2; exit 1; }

# Umgebung bereinigen: nur feste Systempfade, keine Einhängepunkte für Build, Laufzeit und Pakete von außen.
dotnet_pfad="$(command -v dotnet || true)"
PATH=/usr/bin:/bin:/usr/sbin:/sbin
export PATH
for v in $(compgen -e | grep -E '^(DOTNET_|NUGET_|MSBUILD|COMPlus_|CORECLR_|LD_|DYLD_)' || true); do unset "$v"; done
unset BASH_ENV ENV

# Fail-closed: Die privaten Schlüssel dürfen nur dort entstehen, wo kein KI-Agent mitliest oder das Skript vorher verändern konnte.
# HAELPMI_SCHLUESSEL_NUR_TEST=1 schaltet das ab und ist nur für ci/anbieter-schluessel-skripte-pruefen.sh mit Wegwerfschlüsseln gedacht.
# Gruppen, die auf Systemen mit Administratoren üblich und nicht Agenten sind: gid 0 (root/wheel), unter macOS zusätzlich admin (80) und staff (20).
erlaubte_gruppen=(! -gid 0)
[ "$(uname -s)" != Darwin ] || erlaubte_gruppen=(! -gid 0 ! -gid 80 ! -gid 20)

pruefe_umgebung() {
  if [ "${HAELPMI_SCHLUESSEL_NUR_TEST:-}" = 1 ]; then
    echo "Warnung: Testmodus ohne Umgebungsprüfung; nur mit Wegwerfschlüsseln verwenden." >&2
    return 0
  fi
  local ich gruppen pfad meins
  ich="$(id -un 2>/dev/null)" || abbruch "Der Benutzername ist nicht bestimmbar."
  gruppen="$(id -Gn 2>/dev/null)" || abbruch "Die Gruppen des Benutzers sind nicht bestimmbar."
  [ -n "$ich" ] && [ -n "${HOME:-}" ] || abbruch "Benutzername oder HOME ist leer."
  case "$ich" in
    claude|claude-*|leitstand|leitstand-*) abbruch "Läuft als KI-Agent-Benutzer ($ich). Private Schlüssel nie hier erzeugen: Agenten könnten sie lesen. Siehe docs/wissen/anbieter-schluessel.md (Wo ausführen)." ;;
  esac
  for pfad in "$HOME" "$PWD" "$repo"; do
    case "$pfad/" in
      /home/claude*|/var/lib/leitstand*|/opt/HaelpMi/*) abbruch "$pfad gehört zur Agenten-Umgebung. Skript nur aus einem frischen Checkout im eigenen Home ausführen (docs/wissen/anbieter-schluessel.md)." ;;
    esac
  done
  case " $gruppen " in
    *" optdev "*|*" claude "*|*" claude-"*|*" leitstand"*|*" mona "*) abbruch "Der Benutzer $ich gehört zu einer Agenten-Gruppe ($gruppen)." ;;
  esac
  # Skript und Quellcode: Alles im Checkout gehört dem ausführenden Benutzer und ist für andere nicht beschreibbar.
  meins="$(find "$repo" \( ! -user "$(id -u)" -o -perm -020 -o -perm -002 \) ! -type l -print)" || abbruch "Die Rechteprüfung von $repo ist fehlgeschlagen."
  meins="${meins%%$'\n'*}"
  [ -z "$meins" ] || abbruch "$meins gehört nicht $ich oder ist für andere beschreibbar. Frisch klonen (git clone) und nicht aus einem geteilten Ordner arbeiten."
  # .NET-Installation: Wer sie ändern kann, kann den Schlüsselcode ändern.
  local d l droot a
  [ -n "$dotnet_pfad" ] || abbruch "Das .NET SDK (dotnet) fehlt."
  d="$dotnet_pfad"
  while [ -L "$d" ]; do
    l="$(readlink "$d")"
    case "$l" in /*) d="$l" ;; *) d="$(dirname "$d")/$l" ;; esac
  done
  droot="$(cd "$(dirname "$d")" && pwd -P)"
  meins="$(find "$droot" \( -perm -002 -o \( -perm -020 "${erlaubte_gruppen[@]}" \) \) ! -type l -print)" || abbruch "Die Rechteprüfung von $droot ist fehlgeschlagen."
  meins="${meins%%$'\n'*}"
  [ -z "$meins" ] || abbruch ".NET in $droot ist für andere Benutzer beschreibbar (zuerst $meins). Ein eigenes SDK im eigenen Home verwenden (docs/wissen/anbieter-schluessel.md)."
  # Übergeordnete Ordner: Wer dort schreiben darf, tauscht den Ordner nach der Prüfung aus oder legt eine Build-Konfiguration ab, die von oben mitgelesen wird.
  for a in "$repo" "$droot"; do
    while [ "$a" != / ]; do
      a="$(dirname "$a")"
      meins="$(find "$a" -maxdepth 0 \( -perm -002 -o \( -perm -020 "${erlaubte_gruppen[@]}" \) \) -print)" || abbruch "Die Rechteprüfung von $a ist fehlgeschlagen."
      [ -z "$meins" ] || abbruch "Der übergeordnete Ordner $a ist für andere Benutzer beschreibbar. Checkout und SDK direkt im eigenen Home ablegen (z. B. /root)."
    done
  done
}
pruefe_umgebung

# Pfad ohne Existenzpflicht auflösen (realpath -m gibt es unter macOS nicht überall).
aufloesen() {
  local p="$1" d
  case "$p" in /*) ;; *) p="$PWD/$p" ;; esac
  d="$(dirname "$p")"
  [ -d "$d" ] || abbruch "Der übergeordnete Ordner $d existiert nicht."
  echo "$(cd "$d" && pwd -P)/$(basename "$p")"
}

liegt_im_repo() {
  case "$1/" in "$repo"/*) return 0 ;; *) return 1 ;; esac
}

if [ "${1:-}" = "--loeschen" ]; then
  [ $# -eq 2 ] || abbruch "Verwendung: $0 --loeschen <ausgabeordner>"
  ordner="$(aufloesen "$2")"
  [ -d "$ordner" ] || abbruch "$ordner ist kein Ordner."
  liegt_im_repo "$ordner" && abbruch "Der Ordner liegt im Repo."
  [ -z "$(find "$ordner" -mindepth 1 ! -type f)" ] || abbruch "Im Ordner liegt etwas anderes als Dateien; bitte von Hand prüfen."
  command -v shred >/dev/null || abbruch "shred fehlt (unter macOS: Ordner liegt auf der RAM-Disk, danach 'hdiutil detach' genügt)."
  find "$ordner" -mindepth 1 -type f -exec shred -u {} +
  rmdir "$ordner"
  echo "Gelöscht: $ordner"
  exit 0
fi

[ $# -le 1 ] || abbruch "Verwendung: $0 [ausgabeordner]"
[ -n "$dotnet_pfad" ] || abbruch "Das .NET SDK (dotnet) fehlt."

if [ $# -eq 1 ]; then
  ausgabe="$(aufloesen "$1")"
elif [ -d /dev/shm ] && [ -w /dev/shm ]; then
  # Arbeitsspeicher-Dateisystem: Der geheime Teil berührt nie eine Platte (bei SSDs ist Löschen nicht sicher).
  ausgabe="/dev/shm/haelpmi-schluessel-$(od -An -N6 -tx1 /dev/urandom | tr -d ' \n')"
else
  abbruch "Kein /dev/shm (macOS): Zuerst eine RAM-Disk anlegen und den Ordner angeben:
  diskutil erasevolume HFS+ HaelpMiRam \$(hdiutil attach -nomount ram://2048)
  $0 /Volumes/HaelpMiRam/schluessel
  Danach: hdiutil detach /Volumes/HaelpMiRam"
fi

liegt_im_repo "$ausgabe" && abbruch "Der Ausgabeordner liegt im Repo ($repo). Private Schlüssel gehören nie dorthin."
if [ -e "$ausgabe" ]; then
  [ -d "$ausgabe" ] || abbruch "$ausgabe existiert und ist kein Ordner."
  [ -z "$(ls -A "$ausgabe")" ] || abbruch "$ausgabe ist nicht leer. Bitte einen neuen, leeren Ordner angeben."
  [ -z "$(find "$ausgabe" -maxdepth 0 ! -user "$(id -u)" -print)" ] || abbruch "$ausgabe gehört einem anderen Benutzer."
  chmod 700 "$ausgabe"
else
  mkdir -m 700 "$ausgabe"
fi

umask 077
erzeuge() {
  local name="$1" meldung kennung
  meldung="$("$dotnet_pfad" run --project "$signer" -c Release -p:UseSharedCompilation=false -- genkey "$ausgabe/$name-privat.txt" "$ausgabe/$name-oeffentlich.txt")" \
    || abbruch "Erzeugen von $name fehlgeschlagen. Schon angelegte Dateien in $ausgabe mit --loeschen entfernen."
  kennung="$(printf '%s\n' "$meldung" | sed -n 's/^Kennung: //p')"
  [ -n "$kennung" ] || abbruch "Keine Kennung für $name erhalten."
  echo "$kennung"
}
kennung_update="$(erzeuge update)"
kennung_reserve="$(erzeuge reserve)"

# shellcheck disable=SC1111  # typografische Anführungszeichen im Hilfetext
cat <<TEXT

Zwei Schlüsselpaare erzeugt in: $ausgabe
Die privaten Dateien (update-privat.txt, reserve-privat.txt) werden nie ausgegeben.

Öffentliche Werte und Kennungen (diese an die Entwicklung zurückmelden):
  Update  öffentlich: $(cat "$ausgabe/update-oeffentlich.txt")
  Update  Kennung:    $kennung_update
  Reserve öffentlich: $(cat "$ausgabe/reserve-oeffentlich.txt")
  Reserve Kennung:    $kennung_reserve

Jetzt, in dieser Reihenfolge:
  1. Update-Schlüssel: In Vaultwarden eine sichere Notiz „HälpMi InstallCreator – Update-Schlüssel“ anlegen mit den Feldern
     privat (Inhalt von update-privat.txt, in einem Editor öffnen und kopieren) und oeffentlich (Inhalt von update-oeffentlich.txt).
  2. Reserveschlüssel: reserve-privat.txt auf zwei verschlüsselte Datenträger an getrennten Orten kopieren, nicht in Vaultwarden.
     Auf jedem Datenträger prüfen, dass die Datei lesbar ist (gleiche Größe wie das Original).
  3. Erst danach löschen:
       scripts/anbieter-schluessel-erzeugen.sh --loeschen $ausgabe
     (shred auf dem Arbeitsspeicher-Dateisystem; auf einer SSD ist Löschen nicht sicher, deshalb nie auf einen normalen Ordner ausweichen.)
  4. Öffentliche Werte an die Entwicklung melden. Die öffentlichen Dateien sind unkritisch.
TEXT
