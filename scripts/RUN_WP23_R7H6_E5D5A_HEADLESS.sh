#!/usr/bin/env bash
# Run paired policy experiments; nonzero national validation exits are expected HOLD evidence.
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?new evidence directory required}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]] || { echo 'Evidence directory must be empty'; exit 1; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1
build(){ local p="$1" name="${1##*/}"; dotnet build "$p" -c Release -m:2 > "$ev/$name.build.log" 2>&1; dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name "$name.dll" -print -quit); [[ -f "$dll" ]]; }
run(){ local out="$1"; shift; local rc=0; "$@" > "$out.log" 2>&1 || rc=$?; echo "$rc" > "$out.exit"; }
build tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor
run "$ev/executor" dotnet "$dll" --execution-manifest validation/B8110_6_2_2025/execution/execution-manifest.json --policy validation/B8110_6_2_2025/policies/policy-at2025-phase2-foundations.json --output "$ev/b8110.json"
[[ $(cat "$ev/executor.exit") == 0 ]]
build tests/IVANCALC.Eaw.H5057H5058.Validation.Tests
for m in 0 1; do mkdir "$ev/mode$m"; run "$ev/mode$m/run" env E5D5A_CALENDAR_GAINS=$m E5D5A_TRACE=1 H5057_H5058_NUMERICAL_CLOSURE=1 E5D4B_EVIDENCE_DIR="$ev/mode$m" dotnet "$dll"; done
build tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation
for m in 0 1; do mkdir "$ev/census$m"; run "$ev/census$m/run" env E5D5A_CALENDAR_GAINS=$m dotnet "$dll" "$root" "$ev/census$m"; done
build tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
run "$ev/recert" dotnet "$dll" "$root" "$ev/recert_default"
python3 scripts/AUDIT_WP23_R7H6_E5D5A.py "$root" "$ev" | tee "$ev/independent-audit.log"
