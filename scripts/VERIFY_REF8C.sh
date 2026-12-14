#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); mkdir -p "$W"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tests/IVANCALC.Eaw.H5056.REF6AAuthority.Tests
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/build.log" 2>&1
dotnet "$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)" "$PWD" > "$W/test.log" 2>&1
grep -Fx 'REF8C Annex C project component checks 283/283' "$W/test.log"
python validation/REF8C/analyze.py "$W"
if [ "${2:-}" = --full ]; then
  bash scripts/VERIFY_REF7Z.sh "$W/regression_runs"
  bash scripts/VERIFY_REF8B.sh "$W/ref8b_targeted"
fi
