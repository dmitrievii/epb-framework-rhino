#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); PRIOR=$(realpath "${2:?REF8F5_Audit.zip}"); mkdir -p "$W"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/build.log" 2>&1
dll=$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)
dotnet "$dll" "$PWD" --ref8f6-rating-tests > "$W/test.log" 2>&1
grep -Fx 'REF8F6 checks 784/784' "$W/test.log"
dotnet "$dll" "$PWD" --ref8f5-stored-tests --require-storage-guard > "$W/stored-regression.log" 2>&1
grep -Fx 'REF8F5 checks 6020/6020' "$W/stored-regression.log"
dotnet "$dll" "$PWD" --ref8f4-boundary-tests > "$W/t6-regression.log" 2>&1
grep -Fx 'REF8F3 topology checks 2376/2376' "$W/t6-regression.log"
python validation/REF8F6/analyze.py "$W" "$PRIOR" "$PWD"
