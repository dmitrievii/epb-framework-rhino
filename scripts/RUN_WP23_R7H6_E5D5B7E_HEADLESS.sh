#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; sources="$(realpath "${2:?source PDF directory}")"; parent="$(realpath "${3:?B7D canonical evidence directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
rc=0; dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1 || rc=$?; echo "$rc" > "$ev/build.exit"; [[ "$rc" == 0 ]]
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
run(){ local mode="$1" folder="$2" flag="$3" rc=0; E5D5B3_MODE="$mode" E5D5B7E_EXACT_FIXTURE_NAT="$flag" E5D5B5_TRACE=1 dotnet "$dll" "$root" "$ev/$folder" > "$ev/$folder.log" 2>&1 || rc=$?; echo "$rc" > "$ev/$folder.exit"; [[ "$rc" == 2 ]]; }
# Default must remain fail-closed; exact NAT cannot be enabled on default.
rc=0; E5D5B3_MODE=default E5D5B7E_EXACT_FIXTURE_NAT=1 dotnet "$dll" "$root" "$ev/forbidden" > "$ev/guard.log" 2>&1 || rc=$?; echo "$rc" > "$ev/guard.exit"; [[ "$rc" != 0 && ! -d "$ev/forbidden" ]]; grep -q 'B7E exact fixture NAT requires' "$ev/guard.log"
run b7d-cross-pre2025-full-runtime exact-full 1 & a=$!; run b7d-cross-pre2025-runtime exact-fraction 1 & b=$!; wait "$a"; wait "$b"
run default default 0
python3 scripts/AUDIT_WP23_R7H6_E5D5B7E.py "$ev" "$parent" "$sources" | tee "$ev/audit.log"
