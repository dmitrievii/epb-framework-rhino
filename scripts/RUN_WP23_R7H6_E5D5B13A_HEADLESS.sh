#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD; out=$(realpath -m "${1:?new output directory}"); parent=$(realpath "${2:?B13A parent subset directory}"); sources=$(realpath "${3:?original normative PDFs}")
[[ ! -e "$out" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$out/runs"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
build(){ local p="$1" log="$2"; dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$log" 2>&1; }
getdll(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
project=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
build "$project" "$out/build.log"; dll=$(getdll "$project")
for m in gas-fan-loss gas-fan-direct gas-fan-rated-loss gas-fan-rated-direct gas-fan-reference-loss gas-fan-reference-direct printed; do
 rc=0; env E5D5B12F_MODE="$m" dotnet "$dll" "$root" "$out/runs/$m" >"$out/runs/$m.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/$m.exit"; [[ "$rc" == 2 ]];
done
for m in gas-loss gas-direct; do
 rc=0; env E5D5B12E_REFERENCE="$m" dotnet "$dll" "$root" "$out/runs/$m" >"$out/runs/$m.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/$m.exit"; [[ "$rc" == 2 ]];
done
rc=0; env E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger E5D5B12D_MODE=consolidated dotnet "$dll" "$root" "$out/runs/boiler-control" --b13a-boiler-control >"$out/runs/boiler-control.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/boiler-control.exit"; [[ "$rc" == 2 ]]
rc=0; (ulimit -c 0; E5D5B12F_MODE=gas-fan-rated-direct E5D5B3_MODE=calendar dotnet "$dll" "$root" "$out/runs/invalid-gas") >"$out/guard-gas.log" 2>&1 || rc=$?; echo "$rc" >"$out/guard-gas.exit"; [[ "$rc" != 0 ]]; grep -q 'B12F isolated validation required' "$out/guard-gas.log"
rc=0; (ulimit -c 0; dotnet "$dll" "$root" "$out/runs/invalid-control" --b13a-boiler-control) >"$out/guard-control.log" 2>&1 || rc=$?; echo "$rc" >"$out/guard-control.exit"; [[ "$rc" != 0 ]]; grep -q 'B13A control requires' "$out/guard-control.log"
for test in IVANCALC.Eaw.H5050.B12Z.Tests IVANCALC.Eaw.H5056.Phase54.Tests; do
 p="tests/$test"; build "$p" "$out/$test.build.log"; dotnet "$(getdll "$p")" >"$out/$test.log" 2>&1
done
python3 "$root/scripts/AUDIT_WP23_R7H6_E5D5B13A.py" "$out/runs" "$sources" "$out" "$parent" >"$out/audit.log" 2>&1
