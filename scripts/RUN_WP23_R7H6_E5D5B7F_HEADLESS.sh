#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"
sources="$(realpath "${2:?normative PDF directory}")"
parent="$(realpath "${3:?B7E canonical evidence directory}")"
parentd="$(realpath "${4:?B7D canonical evidence directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
bash scripts/RUN_WP23_R7H6_E5D5B7E_HEADLESS.sh "$ev/fresh_b7e" "$sources" "$parentd" > "$ev/compiled-replay.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B7F.py "$ev/component_audit" "$sources" "$ev/fresh_b7e" "$parent" | tee "$ev/component-audit.log"
