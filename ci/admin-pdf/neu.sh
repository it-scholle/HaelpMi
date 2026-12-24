#!/usr/bin/env bash
# Textfassung der Admin-Kurzanleitung vom Stand des Branches docs/admin-pdf bauen und herunterladen.
# Aufruf aus einem beliebigen Ordner im Repo:
#   git fetch -q origin && git show origin/docs/admin-pdf:ci/admin-pdf/neu.sh | bash -s -- <neuer-zielordner>
set -euo pipefail
ziel=${1:?Zielordner angeben, z. B. ~/admin-pdf-neu}
url=$(gh workflow run admin-pdf.yml --ref docs/admin-pdf | grep -o 'https://[^ ]*/actions/runs/[0-9]*') \
  || { echo "Kein Run-Link von gh erhalten; Lauf unter 'gh run list --workflow admin-pdf.yml' suchen." >&2; exit 1; }
lauf=${url##*/}
gh run watch "$lauf" --exit-status --interval 10 >/dev/null \
  || { echo "Lauf rot: gh run view $lauf --log-failed" >&2; exit 1; }
gh run download "$lauf" -n admin-kurzanleitung-pdf -D "$ziel"
echo "Fertig: $ziel/haelpmi-admin-kurzanleitung.pdf (Run $lauf)"
