#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD; out=$(realpath -m "${1:?new output directory}")
baseline=$(realpath "${2:?B12X baseline runs directory}"); sources=$(realpath "${3:?original normative PDF directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$out/runs"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
project=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$project" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/build.log" 2>&1
dll=$(find "$project/bin" -name "$(basename "$project").dll" -path '*/Release/net8.0/*' -print -quit)
run(){ local n="$1" rc=0; env E5D5B12F_MODE="$n" dotnet "$dll" "$root" "$out/runs/$n" >"$out/runs/$n.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/$n.exit"; [[ "$rc" == 2 ]]; }
for mode in printed local-store central-store central-exchanger central-circ-retain central-hx-retain shared-runtime gross-runtime x-fan-reference x-fan-reference-feedback y-runtime-retain y-runtime-local-store y-runtime-gross-retain; do run "$mode"; done
rc=0; (ulimit -c 0; E5D5B12F_MODE=y-runtime-retain E5D5B3_MODE=calendar dotnet "$dll" "$root" "$out/runs/invalid") >"$out/guard.log" 2>&1 || rc=$?
echo "$rc" >"$out/guard.exit"; [[ "$rc" != 0 ]]; grep -q 'B12F isolated validation required' "$out/guard.log"
phase54=tests/IVANCALC.Eaw.H5056.Phase54.Tests
dotnet build "$phase54" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/phase54-build.log" 2>&1
phase54dll=$(find "$phase54/bin" -name "$(basename "$phase54").dll" -path '*/Release/net8.0/*' -print -quit)
dotnet "$phase54dll" >"$out/phase54.log" 2>&1
python3 "$root/scripts/AUDIT_WP23_R7H6_E5D5B12Y.py" "$out/runs" "$baseline" "$sources" "$out" >"$out/audit.log" 2>&1
