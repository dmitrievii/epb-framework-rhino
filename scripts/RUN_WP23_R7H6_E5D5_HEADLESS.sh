#!/usr/bin/env bash
# Deliberately retain failed normative gates and continue to collect evidence.
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
parent="$(realpath "${1:?E5D4C4 parent zip required}")"; work="$(realpath -m "${2:?new evidence directory required}")"
mkdir -p "$work"; [[ -z "$(ls -A "$work")" ]] || { echo 'Evidence directory must be empty'; exit 1; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1
capture(){ local name="$1"; shift; local rc=0; "$@" >"$work/$name.log" 2>&1 || rc=$?; printf '%s\n' "$rc" >"$work/$name.exit"; }
capture oracle python3 scripts/verify_phase0_immutable_oracle.py
build(){ local p="$1" n="${1##*/}"; capture "$n.build" dotnet build "$p" -c Release -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" -m:4; [[ $(cat "$work/$n.build.exit") == 0 ]]; dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name "$n.dll" -print -quit); [[ -f "$dll" ]]; }
build tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation
capture census2026 dotnet "$dll" "$root" "$work/census2026"
capture census2025 dotnet "$dll" "$root" "$work/census2025" --oracle-2025
capture edition-audit python3 scripts/AUDIT_WP23_R7H6_E5D3_EDITIONS.py "$work/census2025/h5050-phase3.33-execution-census.json" "$work/census2026/h5050-phase3.33-execution-census.json"
build tests/IVANCALC.Eaw.H5050.Validation.Tests; capture IVANCALC.Eaw.H5050.Validation.Tests dotnet "$dll"
build tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; capture IVANCALC.Eaw.H5056.Phase510FinalRecertification dotnet "$dll" "$root" "$work/recert_default"
build tests/IVANCALC.Eaw.H5057H5058.Validation.Tests; capture IVANCALC.Eaw.H5057H5058.Validation.Tests env H5057_H5058_NUMERICAL_CLOSURE=1 E5D4B_TARGETED=1 E5D4B2_TARGETED=1 E5D4B3_TARGETED=1 E5D4B_EVIDENCE_DIR="$work/ventcool" dotnet "$dll"
build tests/IVANCALC.Eaw.H5059.Validation.Tests; capture IVANCALC.Eaw.H5059.Validation.Tests dotnet "$dll"
capture physical-run bash scripts/RUN_WP23_R7H6_E5C4_HEADLESS.sh "$work/physical"
python3 scripts/AUDIT_WP23_R7H6_E5D5.py "$root" "$work" "$parent" --out "$work/consolidated.json"
