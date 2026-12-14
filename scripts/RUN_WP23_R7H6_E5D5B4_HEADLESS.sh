#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty output directory}")"; parent="$(realpath "${2:?extracted B3 evidence directory}")"
b2parent="$(realpath "${3:?extracted B2 evidence directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
unset E5D5B3_MODE E5D5B3_AIR_TRACE
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/census-build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll' -print -quit)
for mode in default scoped diagnostic b4-hp-double-dhw b4-hp-double-heating b4-hp-double-both b4-hp-double-both-2017 b4-hp-double-both-2023 b4-hp-double-both-2025 final-default; do
  policy="$mode"; extra=(); case "$mode" in scoped) policy=default;extra=(--scoped-reference-boilers);; diagnostic) policy=default;extra=(--diagnostic-reference-boilers);; final-default) policy=default;; esac
  rc=0; E5D5B3_MODE="$policy" dotnet "$dll" "$root" "$ev/$mode" "${extra[@]}" > "$ev/$mode.log" 2>&1 || rc=$?
  echo "$rc" > "$ev/$mode.exit"; [[ $rc == 2 ]]
done
p=tests/IVANCALC.Eaw.H5056.E5D5B4.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/diagnostic-build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.E5D5B4.Tests.dll' -print -quit)
dotnet "$dll" "$parent/replay-calendar-fw-both-pipes-full-fraction/service-balance-trace.json" "$ev/default/gas-equation-trace.json" "$ev/generator-boundary.json" > "$ev/diagnostic-run.log" 2>&1; echo 0 > "$ev/generator-boundary.exit"
bash scripts/RUN_WP23_R7H6_E5D5B2_HEADLESS.sh "$ev/fresh-b2" "$b2parent/frozen_parent" > "$ev/fresh-b2-launcher.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B4.py "$root" "$ev" "$parent" | tee "$ev/audit.log"
