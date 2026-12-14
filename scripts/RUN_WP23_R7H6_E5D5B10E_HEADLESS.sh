#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; norms="$(realpath "${2:?licensed standards directory}")"; parent="$(realpath "${3:?extracted B10D evidence root}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
unset E5D5B3_MODE E5D5B7E_EXACT_FIXTURE_NAT E5D5B7H_SHARED_PUMP E5D5B7I_MODE E5D5B8A_MODE E5D5B5_TRACE E5D5B9_MODE E5D5B10A_PERIOD E5D5B10D_ANNEX
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
for mode in target default selected; do
 (case $mode in target) export E5D5B10D_ANNEX=1;; selected) export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger;; esac
 rc=0; dotnet "$dll" "$root" "$ev/$mode" >"$ev/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$ev/$mode.exit"; [[ "$rc" == 2 ]])
done
for mode in default selected; do cmp "$ev/$mode/H5056_2_MONTHLY_1356.csv" "$parent/$mode/H5056_2_MONTHLY_1356.csv"; done
python3 scripts/AUDIT_WP23_R7H6_E5D5B10E.py "$ev" "$norms" "$parent/default" | tee "$ev/audit.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B10E_BOUNDARIES.py "$ev" "$norms" | tee "$ev/boundary_audit.log"
echo 'B10E conditional residential route reproduction PASS; statutory admission HOLD'
