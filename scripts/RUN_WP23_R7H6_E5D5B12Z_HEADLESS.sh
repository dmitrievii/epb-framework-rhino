#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD; out=$(realpath -m "${1:?new output directory}")
baseline=$(realpath "${2:?B12Y baseline runs directory}"); sources=$(realpath "${3:?original normative PDF directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$out/runs"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
build(){ local p="$1" log="$2"; dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$log" 2>&1; }
getdll(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
project=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
build "$project" "$out/build.log"; dll=$(getdll "$project")
for m in printed central-store central-exchanger central-all z-central-store-rating z-central-hx-rating z-central-both-rating x-fan-reference; do
  rc=0; env E5D5B12F_MODE="$m" dotnet "$dll" "$root" "$out/runs/$m" >"$out/runs/$m.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/$m.exit"; [[ "$rc" == 2 ]];
done
rc=0; (ulimit -c 0; E5D5B12F_MODE=z-central-store-rating E5D5B3_MODE=calendar dotnet "$dll" "$root" "$out/runs/invalid") >"$out/guard.log" 2>&1 || rc=$?
echo "$rc" >"$out/guard.exit"; [[ "$rc" != 0 ]]; grep -q 'B12F isolated validation required' "$out/guard.log"
for test in IVANCALC.Eaw.H5050.B12Z.Tests IVANCALC.Eaw.H5056.Phase54.Tests; do
  p="tests/$test"; build "$p" "$out/$test.build.log"; dotnet "$(getdll "$p")" >"$out/$test.log" 2>&1
done
p=tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation; build "$p" "$out/h5050.build.log"
rc=0; dotnet "$(getdll "$p")" "$root" "$out/runs/h5050" >"$out/runs/h5050.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/h5050.exit"; [[ "$rc" == 1 ]]
python3 "$root/scripts/AUDIT_WP23_R7H6_E5D5B12Z.py" "$out/runs" "$baseline" "$sources" "$out" >"$out/audit.log" 2>&1
