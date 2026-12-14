#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty output directory}")"; parent="$(realpath "${2:?B5 extracted evidence}")"; a5="$(realpath "${3:?A5 extracted evidence}")"
pdf="$(realpath "${4:?H5056-2 source PDF}")"; old="$(realpath "${5:?E5D5 evidence ZIP}")"; b8110="$(realpath "${6:?E5D5A evidence ZIP}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/default-build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll' -print -quit); [[ -f "$dll" ]]
rc=0; E5D5B3_MODE=default E5D5B5_TRACE=1 dotnet "$dll" "$root" "$ev/fresh-default" > "$ev/default-run.log" 2>&1 || rc=$?
echo "$rc" > "$ev/default.exit"; [[ $rc == 2 ]]
p=tests/IVANCALC.Eaw.H5056.E5D5B6.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.E5D5B6.Tests.dll' -print -quit); [[ -f "$dll" ]]
dotnet "$dll" "$ev/fresh-default" "$parent" "$ev" | tee "$ev/run.log"
bash scripts/RUN_WP23_R7H6_E5D5B2_HEADLESS.sh "$ev/fresh-b2" "$a5" > "$ev/fresh-b2-launcher.log" 2>&1
echo 0 > "$ev/fresh-b2.exit"
python3 scripts/AUDIT_WP23_R7H6_E5D5B6.py "$root" "$ev" "$parent" "$a5" "$pdf" "$old" "$b8110" | tee "$ev/audit.log"
