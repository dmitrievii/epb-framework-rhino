#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); mkdir -p "$W"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
T=tests/IVANCALC.Eaw.H5056.Phase54.Tests
 dotnet build "$T" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/boundary-build.log" 2>&1
 dotnet "$(find "$T/bin" -name "$(basename "$T").dll" -print -quit)" --ref8f2-boundary-tests > "$W/boundary-test.log" 2>&1
 grep -Fx 'REF8F2 boundary checks 47/47' "$W/boundary-test.log"
if [ "${2:-}" = --full ]; then
  bash scripts/VERIFY_REF8F.sh "$W/full" --full
  if [ -n "${3:-}" ]; then
    python validation/REF8F2/analyze.py "$W/full" "$W/full/regression/regression/ref8c/regression_runs/runs" "$3" "$W"
  fi
else
  bash scripts/VERIFY_REF8F.sh "$W/physical"
fi
