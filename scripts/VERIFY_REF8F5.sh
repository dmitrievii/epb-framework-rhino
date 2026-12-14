#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); mkdir -p "$W"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/build-after.log" 2>&1
dll=$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)
dotnet "$dll" "$PWD" --ref8f5-stored-tests --require-storage-guard > "$W/test-after.log" 2>&1
grep -Fx 'REF8F5 checks 6020/6020' "$W/test-after.log"
dotnet "$dll" "$PWD" --ref8f4-boundary-tests > "$W/t6-after.log" 2>&1
grep -Fx 'REF8F3 topology checks 2376/2376' "$W/t6-after.log"
python validation/REF8F5/analyze.py "$W" "$PWD"
if [ "${2:-}" = --full ]; then bash scripts/VERIFY_REF7Z.sh "$W/full"; fi
