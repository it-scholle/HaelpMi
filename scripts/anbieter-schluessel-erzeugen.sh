#!/usr/bin/env bash
# Erzeugt die beiden Anbieter-Schlüsselpaare (Update, Reserve) in einem neuen, leeren Ausgabeordner außerhalb des Repos.
# Gibt nur öffentliche Werte und Kennungen aus, nie private. Ablauf und Hintergrund: docs/wissen/anbieter-schluessel.md.
#
#   scripts/anbieter-schluessel-erzeugen.sh [ausgabeordner]
#   scripts/anbieter-schluessel-erzeugen.sh --loeschen <ausgabeordner>
set -euo pipefail

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
signer="$repo/src/HaelpMi.UpdateSigner"

abbruch() { echo "Abbruch: $1" >&2; exit 1; }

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
command -v dotnet >/dev/null || abbruch "Das .NET SDK (dotnet) fehlt."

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
  chmod 700 "$ausgabe"
else
  mkdir -m 700 "$ausgabe"
fi

umask 077
erzeuge() {
  local name="$1" meldung kennung
  meldung="$(dotnet run --project "$signer" -c Release -- genkey "$ausgabe/$name-privat.txt" "$ausgabe/$name-oeffentlich.txt")" \
    || abbruch "Erzeugen von $name fehlgeschlagen."
  kennung="$(printf '%s\n' "$meldung" | sed -n 's/^Kennung: //p')"
  [ -n "$kennung" ] || abbruch "Keine Kennung für $name erhalten."
  echo "$kennung"
}
kennung_update="$(erzeuge update)"
kennung_reserve="$(erzeuge reserve)"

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
