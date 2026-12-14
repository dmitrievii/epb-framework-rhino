#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; parent="$(realpath "${2:?extracted B9A evidence root with off and b9a-category}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
for mode in off b9a-category b9a-nwg-real b9a-pellet-age b9a-stop-001 b9a-stop-01 b9a-stop-relative b9a-stop-01-modern b9a-stop-01-real b9a-stop-01-ledger b9a-stop-01-light; do
 rc=0; E5D5B9_MODE="$mode" dotnet "$dll" "$root" "$ev/$mode" >"$ev/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$ev/$mode.exit"; [[ "$rc" == 2 ]];
done
python3 scripts/AUDIT_WP23_R7H6_E5D5B9B.py "$ev" "$parent" | tee "$ev/audit_b9b.log"
