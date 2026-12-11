#!/usr/bin/env bash
# Beweist das Release-Gate (#123, #362) mit Vorlagen aus ci/release-gate/ statt der echten Datei:
# Platzhalter brechen ab, ein umgeschaltetes Flag mit Platzhalterwerten bricht ab, eingetragene Werte laufen durch.
# Zusätzlich die echte Datei: Steht dort IstPlatzhalter = false, muss der Release-Build durchlaufen.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
log="${RUNNER_TEMP:-${TMPDIR:-/tmp}}/release-gate.txt"
bau() { dotnet build src/HaelpMi.Core -p:EnableWindowsTargeting=true -p:HaelpMiRelease=true "$@" >"$log" 2>&1; }

for vorlage in platzhalter flag-umgeschaltet-werte-platzhalter; do
  if bau "-p:HaelpMiSchluesselDatei=$PWD/ci/release-gate/$vorlage.cs.txt"; then
    cat "$log"; echo "Das Gate ließ die Vorlage $vorlage durch."; exit 1
  fi
  grep -q "Platzhalter-Anbieterschluesseln" "$log" || { cat "$log"; echo "Der Build mit $vorlage brach aus einem anderen Grund ab."; exit 1; }
done

bau "-p:HaelpMiSchluesselDatei=$PWD/ci/release-gate/wegwerf-eingetragen.cs.txt" || { cat "$log"; echo "Das Gate bricht trotz eingetragener Werte ab."; exit 1; }

if grep -q 'public const bool IstPlatzhalter = false;' src/HaelpMi.Core/Updates/EingebauteAnbieterSchluessel.cs; then
  bau || { cat "$log"; echo "Der Release-Build mit den echten Schlüsseln bricht ab."; exit 1; }
  echo "Echte Datei: Release-Build läuft durch."
else
  echo "Echte Datei: noch Platzhalter (erwartet bis zur Eintragung der echten Schlüssel, #362)."
fi
echo "Release-Gate geprüft."
