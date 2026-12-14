#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD; parent=$(realpath "${1:?B12S runs directory}"); out=$(realpath -m "${2:?new evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$out/runs"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
project=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
 dotnet build "$project" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/build.log" 2>&1
dll=$(find "$project/bin" -name "$(basename "$project").dll" -path '*/Release/net8.0/*' -print -quit)
[[ -f "$dll" ]]
run(){ local n="$1" rc=0; shift; env "$@" dotnet "$dll" "$root" "$out/runs/$n" >"$out/runs/$n.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/$n.exit"; [[ "$rc" == 2 ]]; }
common=(E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger)
run mixed "${common[@]}" E5D5B12K_MODE=mixed
run hp-default-rating E5D5B12E_REFERENCE=hp-default-rating
run gas-loss E5D5B12E_REFERENCE=gas-loss
run gas-direct E5D5B12E_REFERENCE=gas-direct
python3 scripts/AUDIT_WP23_R7H6_E5D5B12T.py "$out/runs" "$parent" "$out" >"$out/audit.log"
