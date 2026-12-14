#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); mkdir -p "$W"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/target-build.log" 2>&1
dotnet "$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)" "$PWD" --ref8e-project-tests > "$W/test.log" 2>&1
python validation/REF8E/analyze.py "$W"
if [ "${2:-}" = --full ]; then bash scripts/VERIFY_REF8D.sh "$W/regression" --full; fi
