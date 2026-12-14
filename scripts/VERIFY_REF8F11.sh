#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); F10=$(realpath "${2:?REF8F10_Audit.zip}"); mkdir -p "$W/full"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/build.log" 2>&1
D=$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)
dotnet "$D" "$PWD" --ref8f11-control-tests > "$W/test.log" 2>&1
grep -Fx 'REF8F11 checks 392/392' "$W/test.log"
dotnet "$D" "$PWD" --ref8f10-receipt-tests > "$W/receipt-regression.log" 2>&1
echo 0 > "$W/receipt-regression.exit"
for mode in default_final canonical_final unified; do
  mkdir -p "$W/full/$mode"; a=(); case "$mode" in canonical_final) a=(--ref6i-canonical-candidate);; unified) a=(--ref7d-unified);; esac
  rc=0; dotnet "$D" "$PWD" "$W/full/$mode" "${a[@]}" > "$W/full/$mode.log" 2>&1 || rc=$?; echo "$rc" > "$W/full/$mode.exit"; test "$rc" = 2
done
python validation/REF8F11/analyze.py "$W" "$F10" "$PWD" | tee "$W/analysis.log"
