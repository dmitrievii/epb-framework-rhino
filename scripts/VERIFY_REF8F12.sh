#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); AP=$(realpath "${2:?ArchiPHYSIK installation ZIP}"); ARCHIVES=$(realpath "${3:?directory with archive candidates}"); mkdir -p "$W"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1 REF8F12_TRACE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/build-new.log" 2>&1
D=$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)
dotnet "$D" "$PWD" --ref8f11-control-tests > "$W/control-new.log" 2>&1
grep -Fx 'REF8F11 checks 392/392' "$W/control-new.log"
dotnet "$D" "$PWD" --ref8f3-topology-tests > "$W/topology-new.log" 2>&1
grep -Fx 'REF8F3 topology checks 1212/1212' "$W/topology-new.log"
python validation/REF8F12/trace.py build "$PWD" "$W" "$AP" --archive-dir "$ARCHIVES"
python validation/REF8F12/test_trace.py "$W" "$PWD" "$AP" > "$W/adapter-tests.log" 2>&1
