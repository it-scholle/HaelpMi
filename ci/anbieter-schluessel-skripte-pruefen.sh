#!/usr/bin/env bash
# Probelauf von scripts/anbieter-schluessel-erzeugen.sh und -eintragen.sh mit Wegwerfschlüsseln in einem temporären
# Ordner; die echte EingebauteAnbieterSchluessel.cs bleibt unberührt.
set -euo pipefail
repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
fehler() { echo "FEHLER: $1" >&2; exit 1; }
muss_scheitern() { local was="$1"; shift; if "$@" >"$tmp/aus.txt" 2>&1; then fehler "$was wurde nicht abgelehnt"; fi; grep -q '^Abbruch' "$tmp/aus.txt" || { cat "$tmp/aus.txt"; fehler "$was: kein erwarteter Abbruch"; }; }

erz="$repo/scripts/anbieter-schluessel-erzeugen.sh"
# Ohne Testmodus muss das Skript in der Agenten-Umgebung abbrechen und darf dabei nichts anlegen.
muss_scheitern "Agenten-Home" env -u HAELPMI_SCHLUESSEL_NUR_TEST HOME=/home/claude-pruefung "$erz" "$tmp/agent"
[ ! -e "$tmp/agent" ] || fehler "Ausgabeordner trotz Abbruch angelegt"
muss_scheitern "Agenten-Home (--loeschen)" env -u HAELPMI_SCHLUESSEL_NUR_TEST HOME=/var/lib/leitstand-pruefung "$erz" --loeschen "$tmp"
export HAELPMI_SCHLUESSEL_NUR_TEST=1
ein="$repo/scripts/anbieter-schluessel-eintragen.sh"
aus="$tmp/ausgabe"

"$erz" "$aus" >"$tmp/erzeugt.txt"
[ "$(stat -c %a "$aus" 2>/dev/null || stat -f %Lp "$aus")" = 700 ] || fehler "Ausgabeordner nicht nur für den Benutzer"
for n in update reserve; do [ -s "$aus/$n-privat.txt" ] && [ -s "$aus/$n-oeffentlich.txt" ] || fehler "$n-Dateien fehlen"; done
for n in update reserve; do grep -qF "$(cat "$aus/$n-privat.txt")" "$tmp/erzeugt.txt" && fehler "privater Wert ($n) in der Ausgabe"; done
grep -qF "$(cat "$aus/update-oeffentlich.txt")" "$tmp/erzeugt.txt" || fehler "öffentlicher Wert fehlt in der Ausgabe"

if command -v openssl >/dev/null; then
  for n in update reserve; do
    abgeleitet="$( { printf '\x30\x2e\x02\x01\x00\x30\x05\x06\x03\x2b\x65\x70\x04\x22\x04\x20'; base64 -d < "$aus/$n-privat.txt"; } | openssl pkey -inform DER -pubout -outform DER | tail -c 32 | base64 | tr -d '\n')"
    [ "$abgeleitet" = "$(tr -d ' \r\n' < "$aus/$n-oeffentlich.txt")" ] || fehler "$n: öffentlicher Wert passt nicht zum privaten (openssl-Gegenprobe)"
  done
fi

muss_scheitern "nicht leerer Ordner" "$erz" "$aus"
muss_scheitern "Ordner im Repo" "$erz" "$repo/schluessel-test"

ziel="$tmp/Schluessel.cs"
cp "$repo/src/HaelpMi.Core/Updates/EingebauteAnbieterSchluessel.cs" "$ziel"
export ANBIETER_SCHLUESSEL_DATEI="$ziel"
u="$aus/update-oeffentlich.txt"; r="$aus/reserve-oeffentlich.txt"
muss_scheitern "gleiche Werte" "$ein" "$u" "$u"
muss_scheitern "ungültiger Wert" "$ein" abc "$r"
muss_scheitern "Platzhalter" "$ein" "Eo0g8n1C4kQY1K0d4FCn3oQR1+0VOLLsoyhIhs9xdnY=" "$r"
grep -q 'IstPlatzhalter = true' "$ziel" || fehler "Datei bei Fehlern verändert"
"$ein" "$u" "$r" >/dev/null
grep -q 'IstPlatzhalter = false' "$ziel" && grep -qF "$(cat "$u")" "$ziel" && grep -qF "$(cat "$r")" "$ziel" || fehler "Eintrag unvollständig"
muss_scheitern "zweites Eintragen" "$ein" "$u" "$r"

"$erz" --loeschen "$aus" >/dev/null
[ ! -e "$aus" ] || fehler "Ordner nach --loeschen noch da"
echo "Schlüssel-Skripte geprüft."
