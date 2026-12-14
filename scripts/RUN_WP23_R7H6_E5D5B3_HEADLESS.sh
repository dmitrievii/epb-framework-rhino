#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty output directory required}")"; parent="$(realpath "${2:?extracted E5D5B2 evidence directory required}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]] || { echo 'Evidence directory must be empty'; exit 1; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1
unset E5D5B3_AIR_TRACE E5D5B3_MODE
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll' -print -quit); [[ -f "$dll" ]]
for mode in default calendar calendar-fw-pre2025 calendar-fw-both-pipes calendar-fw-full-fraction calendar-fw-both-pipes-full-fraction; do
  rc=0; env E5D5B3_MODE="$mode" dotnet "$dll" "$root" "$ev/replay-$mode" > "$ev/replay-$mode.log" 2>&1 || rc=$?
  echo "$rc" > "$ev/replay-$mode.exit"; [[ $rc == 2 ]]
done
rc=0; env E5D5B3_MODE=default dotnet "$dll" "$root" "$ev/gas-legacy-count" --legacy-gas-count > "$ev/gas-legacy-count.log" 2>&1 || rc=$?
echo "$rc" > "$ev/gas-legacy-count.exit"; [[ $rc == 2 ]]
for n in C2 C3; do
  p=tests/IVANCALC.Eaw.H5056.E5D4${n}.Tests
  dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/$n-build.log" 2>&1
  dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name "IVANCALC.Eaw.H5056.E5D4${n}.Tests.dll" -print -quit)
  dotnet "$dll" "$ev/$n.json" > "$ev/$n-run.log" 2>&1; echo 0 > "$ev/$n.exit"
done
bash scripts/RUN_WP23_R7H6_E5D5B2_HEADLESS.sh "$ev/fresh-b2" "$parent/frozen_parent" > "$ev/fresh-b2-launcher.log" 2>&1
p=tests/IVANCALC.Eaw.H5057H5058.Validation.Tests
mkdir "$ev/air"
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5057H5058.Validation.Tests.dll' -print -quit)
for v in E5D4B_TARGETED E5D4B2_TARGETED E5D4B3_TARGETED E5D5A_TRACE E5D5A2_TRACE E5D5A3_TRACE E5D5A4_TRACE E5D5A5_TRACE H5057_H5058_NUMERICAL_CLOSURE; do unset "$v"; done
env E5D5A_CALENDAR_GAINS=1 E5D5A2_PRE2025_DHW=1 E5D5B_TRACE=1 E5D5B2_TRACE=1 E5D5B3_AIR_TRACE=1 E5D5B_PARENT_EVIDENCE="$parent/frozen_parent" E5D4B_EVIDENCE_DIR="$ev/air" dotnet "$dll" > "$ev/air/run.log" 2>&1; echo 0 > "$ev/air/exit"
python3 scripts/AUDIT_WP23_R7H6_E5D5B3.py "$root" "$ev" "$parent" | tee "$ev/audit.log"
