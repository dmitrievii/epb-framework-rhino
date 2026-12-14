#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty output directory}")"; parent="$(realpath "${2:?extracted B4 evidence}")"; a5="$(realpath "${3:?extracted A5 frozen calculation receipts}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
unset E5D5B3_MODE E5D5B5_TRACE
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/final-build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll' -print -quit)
for mode in b5-local-heating b5-local-dhw b5-local-both; do
  rc=0; E5D5B3_MODE="$mode" dotnet "$dll" "$root" "$ev/$mode" > "$ev/$mode.log" 2>&1 || rc=$?
  echo "$rc" > "$ev/$mode.exit"; [[ $rc == 2 ]]
done
for mode in default b5-local-heating b5-local-dhw b5-local-both b4-hp-double-both calendar-fw-both-pipes-full-fraction; do
  rc=0; E5D5B5_TRACE=1 E5D5B3_MODE="$mode" dotnet "$dll" "$root" "$ev/final-$mode" > "$ev/final-$mode.log" 2>&1 || rc=$?
  echo "$rc" > "$ev/final-$mode.exit"; [[ $rc == 2 ]]
done
p=tests/IVANCALC.Eaw.H5056.E5D5B5.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/test-build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.E5D5B5.Tests.dll' -print -quit)
dotnet "$dll" "$ev" | tee "$ev/test-run.log"
bash scripts/RUN_WP23_R7H6_E5D5B2_HEADLESS.sh "$ev/fresh-b2" "$a5" > "$ev/fresh-b2-launcher.log" 2>&1
echo 0 > "$ev/fresh-b2.exit"
python3 scripts/AUDIT_WP23_R7H6_E5D5B5.py "$ev" "$parent" | tee "$ev/audit.log"
