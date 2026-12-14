#!/usr/bin/env bash
# Expected national HOLD exits are captured, not interpreted as qualification PASS.
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"; ev="$(realpath -m "${1:?new evidence directory required}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]] || { echo 'Evidence directory must be empty'; exit 1; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tests/IVANCALC.Eaw.H5057H5058.Validation.Tests; dotnet build "$p" -c Release -m:2 > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5057H5058.Validation.Tests.dll' -print -quit); [[ -f "$dll" ]]
env -u H5057_H5058_NUMERICAL_CLOSURE E5D5A2_PRE2025_DHW=0 E5D5A_CALENDAR_GAINS=1 E5D5A2_TRACE=1 E5D4B_EVIDENCE_DIR="$ev" dotnet "$dll" > "$ev/run.log" 2>&1
for m in default 0 1; do
  out="$ev/mode$m"; calendar=1; old="$m"; if [[ $m == default ]]; then out="$ev/default"; calendar=0; old=0; fi
  mkdir "$out"; rc=0
  env E5D5A_CALENDAR_GAINS="$calendar" E5D5A2_PRE2025_DHW="$old" E5D5A2_TRACE=0 H5057_H5058_NUMERICAL_CLOSURE=1 E5D4B_EVIDENCE_DIR="$out" dotnet "$dll" > "$out/run.log" 2>&1 || rc=$?
  echo "$rc" > "$out/exit"; [[ $rc == 1 ]]
done
python3 scripts/AUDIT_WP23_R7H6_E5D5A2.py "$root" "$ev" | tee "$ev/audit.log"
