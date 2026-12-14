#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
ev="$(realpath -m "${1:?empty evidence directory}")"; norms="$(realpath "${2:?licensed standards directory}")"; parent="$(realpath "${3:?extracted B10F evidence directory}")"
bash scripts/RUN_WP23_R7H6_E5D5B10F_HEADLESS.sh "$ev" "$norms" "$parent"
python3 scripts/AUDIT_WP23_R7H6_E5D5B10G.py "$ev" "$norms" "$parent" | tee "$ev/B10G_audit.log"
echo 'B10G Annex D audit PASS; no new normative admission'
