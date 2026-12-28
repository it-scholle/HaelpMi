#!/bin/bash
# CI auf services (Ersatz für GitHub Actions auf Linux, Vorlage: deploy/ci/vorlage-ci.sh im Repo leitstand).
# Jeder Schritt gibt "==> STEP/OK/FAIL <name>" aus, bei Fehler Exit 1.
#
# ACHTUNG: GRÜN HEISST HIER NICHT "ALLES GETESTET". Auf services läuft nur, was unter Linux ohne .NET geht:
# Secrets, Shell-Skripte, Ausführbar-Bits, Auswertungs-Selbsttest. Build, Unit-Tests, Installer-Tests, Lizenzprüfung
# der NuGet-Pakete und Release-Gate brauchen .NET bzw. Windows und laufen in GitHub Actions (ci.yml) und im E2E.
# Ist dotnet zufällig vorhanden, laufen Lizenzprüfung und Release-Gate mit; sonst werden sie sichtbar übersprungen
# ("==> SKIP"), nie still. Kein .nvmrc: im Projekt gibt es kein Node. Die Schritte mit ci.yml synchron halten.
set -uo pipefail
cd "$(dirname "$0")/.." || exit 2

FAILED=()
SKIPPED=0
step() { # name command...
  local name=$1; shift
  echo "==> STEP $name"
  if "$@"; then echo "==> OK $name"; else echo "==> FAIL $name"; FAILED+=("$name"); fi
}

shellcheck_skripte() {
  local datei dateien=()
  while IFS= read -r datei; do dateien+=("$datei"); done < <(git ls-files -- 'scripts/*.sh' ':(glob).githooks/*')
  shellcheck -x -S warning "${dateien[@]}" || return 1
  # lib/ wird per "." eingelesen und hat deshalb keine Shebang.
  shellcheck -x -S warning -s bash .githooks/lib/*.sh
}

# Ohne Mode 100755 ignoriert Git die Hooks still, und scripts/*.sh brechen mit "Permission denied" ab.
# lib/ fehlt absichtlich: wird per "." eingelesen, nicht ausgeführt.
ausfuehrbar_bits() {
  local bad
  bad=$(git ls-files -s -- 'scripts/*.sh' ':(glob).githooks/*' | awk '$1 != "100755" {print $4}')
  if [ -n "$bad" ]; then
    echo "Nicht als ausführbar markiert (Mode 100755 fehlt):"
    echo "$bad"
    echo "Beheben mit: git update-index --chmod=+x <datei>"
    return 1
  fi
}

lizenzen_dritter() {
  local projekt
  for projekt in src/*/*.csproj tests/*/*.csproj; do
    dotnet restore "$projekt" -p:EnableWindowsTargeting=true || return 1
  done
  python3 -I ci/drittsoftware-lizenzen-pruefen.py
}

# Nur mit .NET: ohne dotnet wird sichtbar übersprungen (läuft dann nur in GitHub Actions).
step_mit_dotnet() { # name command...
  if command -v dotnet >/dev/null 2>&1; then
    step "$@"
  else
    SKIPPED=$((SKIPPED + 1))
    echo "==> SKIP $1 (dotnet fehlt auf diesem Runner; läuft in GitHub Actions)"
  fi
}

step "gitleaks (whole history)" gitleaks git --redact --verbose --no-banner .
step "shellcheck hooks und scripts" shellcheck_skripte
step "exec-bits hooks und scripts" ausfuehrbar_bits
step "lizenztexte im installer" python3 -I ci/installer-lizenzdateien-pruefen.py
step "e2e-auswertung selbsttest" python3 -m unittest discover -s ci/e2e/tests -v
step_mit_dotnet "lizenzen dritter (NuGet)" lizenzen_dritter
step_mit_dotnet "release-gate platzhalterschluessel" ci/release-gate-pruefen.sh
step_mit_dotnet "anbieter-schluessel-skripte" ci/anbieter-schluessel-skripte-pruefen.sh

if (( ${#FAILED[@]} )); then
  echo "==> RESULT failed: $(IFS=,; echo "${FAILED[*]}")"
  exit 1
fi
echo "==> RESULT all run steps passed, $SKIPPED skipped (ohne Build und Tests, siehe Kopfkommentar)"
