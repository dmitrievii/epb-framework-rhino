#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; sources="$(realpath "${2:?normative PDF directory}")"; baseline="$(realpath "${3:?B7B frozen monthly CSV}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll' -print -quit)
# Run the five matched cases in two batches to bound concurrent memory.
runmode(){ local mode="$1" rc=0; E5D5B3_MODE="$mode" E5D5B5_TRACE=1 dotnet "$dll" "$root" "$ev/$mode" > "$ev/$mode.log" 2>&1 || rc=$?; echo "$rc" > "$ev/$mode.exit"; [[ $rc == 2 ]]; }
runmode default & a=$!; runmode b7d-runtime & b=$!; wait "$a"; wait "$b"
runmode b7d-pre2025-runtime & a=$!; runmode b7d-pre2025-full-runtime & b=$!; wait "$a"; wait "$b"
runmode b7d-cross-pre2025-full-runtime
p=tests/IVANCALC.Eaw.H5056.E5D5B7D.Tests
dotnet build "$p" -c Release -m:2 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/guard-build.log" 2>&1
dotnet "$(find "$p/bin" -name 'IVANCALC.Eaw.H5056.E5D5B7D.Tests.dll' -print -quit)" | tee "$ev/guard.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B7D.py "$ev" "$sources" "$baseline" | tee "$ev/audit.log"
