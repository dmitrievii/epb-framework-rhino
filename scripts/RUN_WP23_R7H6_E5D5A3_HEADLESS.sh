#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"; ev="$(realpath -m "${1:?empty evidence directory required}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]] || { echo 'Evidence directory must be empty'; exit 1; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tests/IVANCALC.Eaw.H5057H5058.Validation.Tests
dotnet build "$p" -c Release -m:2 > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5057H5058.Validation.Tests.dll' -print -quit); [[ -f "$dll" ]]
env -u H5057_H5058_NUMERICAL_CLOSURE E5D5A_CALENDAR_GAINS=1 E5D5A2_PRE2025_DHW=1 E5D5A3_TRACE=1 E5D4B_EVIDENCE_DIR="$ev" dotnet "$dll" > "$ev/run.log" 2>&1
for mode in default mode1; do
  f=0; [[ $mode == mode1 ]] && f=1
  mkdir "$ev/$mode"; rc=0
  env E5D5A_CALENDAR_GAINS="$f" E5D5A2_PRE2025_DHW="$f" E5D5A3_TRACE=0 H5057_H5058_NUMERICAL_CLOSURE=1 E5D4B_EVIDENCE_DIR="$ev/$mode" dotnet "$dll" > "$ev/$mode/run.log" 2>&1 || rc=$?
  echo "$rc" > "$ev/$mode/exit"; [[ $rc == 1 ]]
done
# Optional second argument: absolute E5D5A2 evidence directory for byte-exact regression comparison.
python3 scripts/AUDIT_WP23_R7H6_E5D5A3.py "$root" "$ev" ${2:+"$2"} | tee "$ev/audit.log"
