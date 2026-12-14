#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); mkdir -p "$W/runs/targeted"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
T=tests/IVANCALC.Eaw.H5056.REF6AAuthority.Tests
for p in "$P" "$T"; do dotnet build "$p" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/$(basename "$p").build.log" 2>&1; done
dotnet "$(find "$T/bin" -name "$(basename "$T").dll" -print -quit)" "$PWD" > "$W/authority.log" 2>&1
grep -q 'REF8A source-equation component checks 625/625' "$W/authority.log"
dll=$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)
rc=0; dotnet "$dll" "$PWD" "$W/runs/targeted" --ref8a-district-evidence > "$W/targeted.log" 2>&1 || rc=$?; test "$rc" = 2
for mode in annex-c-temp shared-geometry shared-geometry-annex-c; do
  mkdir -p "$W/runs/$mode"; rc=0; E5D5B12F_MODE=$mode dotnet "$dll" "$PWD" "$W/runs/$mode" > "$W/$mode.log" 2>&1 || rc=$?; test "$rc" = 2
done
if [ $# -gt 1 ]; then python validation/REF8A/analyze.py "$W/targeted.log" "$2" "$W"; fi
mkdir -p "$W/regression_runs"
bash scripts/VERIFY_REF7Z.sh "$W/regression_runs"
