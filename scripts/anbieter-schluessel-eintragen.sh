#!/usr/bin/env bash
# Trägt die öffentlichen Anbieterschlüssel in EingebauteAnbieterSchluessel.cs ein und setzt IstPlatzhalter = false.
# Argumente: je eine Datei (update-oeffentlich.txt) oder der Wert selbst; Base64 (44 Zeichen, wie genkey) oder 64 Hex-Zeichen.
#
#   scripts/anbieter-schluessel-eintragen.sh <update-oeffentlich> <reserve-oeffentlich>
# ANBIETER_SCHLUESSEL_DATEI überschreibt die Zieldatei (nur für Tests).
set -euo pipefail

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
ziel="${ANBIETER_SCHLUESSEL_DATEI:-$repo/src/HaelpMi.Core/Updates/EingebauteAnbieterSchluessel.cs}"
platzhalter_update="Eo0g8n1C4kQY1K0d4FCn3oQR1+0VOLLsoyhIhs9xdnY="
platzhalter_reserve="xkirybVtkiaAbfjWr19AMDz0m69I2oxF+u76pY6MidI="

abbruch() { echo "Abbruch: $1" >&2; exit 1; }
[ $# -eq 2 ] || abbruch "Verwendung: $0 <update-oeffentlich> <reserve-oeffentlich>"
[ -f "$ziel" ] || abbruch "Zieldatei $ziel nicht gefunden."

# Gibt den Schlüssel als Base64 aus oder bricht ab.
normalisiere() {
  local name="$1" roh="$2" wert
  if [ -f "$roh" ]; then wert="$(tr -d ' \t\r\n' < "$roh")"; else wert="$(printf '%s' "$roh" | tr -d ' \t\r\n')"; fi
  if [[ "$wert" =~ ^[0-9a-fA-F]{64}$ ]]; then
    wert="$(printf '%s' "$wert" | sed 's/../\\x&/g' | xargs -0 printf '%b' | base64 | tr -d '\n')"
  fi
  [[ "$wert" =~ ^[A-Za-z0-9+/]{43}=$ ]] || abbruch "$name: weder Base64 (44 Zeichen) noch 64 Hex-Zeichen."
  [ "$(printf '%s' "$wert" | base64 -d 2>/dev/null | wc -c | tr -d ' ')" = "32" ] || abbruch "$name: ergibt keine 32 Byte."
  printf '%s' "$wert"
}

update="$(normalisiere Update "$1")"
reserve="$(normalisiere Reserve "$2")"

[ "$update" != "$reserve" ] || abbruch "Update und Reserve sind identisch; es müssen zwei verschiedene Schlüssel sein."
for w in "$update" "$reserve"; do
  [ "$w" != "$platzhalter_update" ] && [ "$w" != "$platzhalter_reserve" ] || abbruch "Ein Wert ist der Platzhalter."
done
grep -q 'public const bool IstPlatzhalter = true;' "$ziel" || abbruch "In $ziel steht IstPlatzhalter nicht auf true; die Schlüssel sind schon eingetragen. Ändern nur von Hand und im Schlüsselwechsel-Ablauf."
[ "$(grep -c 'public const string Update = ' "$ziel")" = 1 ] && [ "$(grep -c 'public const string Reserve = ' "$ziel")" = 1 ] || abbruch "Die Zeilen Update/Reserve in $ziel haben nicht die erwartete Form."

tmp="$(mktemp "${ziel}.XXXXXX")"
trap 'rm -f "$tmp"' EXIT
sed -e "s|public const bool IstPlatzhalter = true;|public const bool IstPlatzhalter = false;|" \
    -e "s|\(public const string Update = \)\"[^\"]*\";|\1\"$update\";|" \
    -e "s|\(public const string Reserve = \)\"[^\"]*\";|\1\"$reserve\";|" "$ziel" > "$tmp"
cat "$tmp" > "$ziel"
echo "Eingetragen in $ziel (IstPlatzhalter = false)."
echo "Nächster Schritt: Probepaket signieren und mit UpdateSigner check prüfen (docs/wissen/anbieter-schluessel.md)."
