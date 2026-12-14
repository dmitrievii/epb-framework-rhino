#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); F7=$(realpath "${2:?REF8F7_Audit.zip}"); mkdir -p "$W/full"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; G=tools/IVANCALC.Eaw.Grasshopper.REF7E.Validation; C=tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation
build(){ dotnet build "$1" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$2" 2>&1; }
dll(){ find "$1/bin" -name "$(basename "$1").dll" -print -quit; }
build "$P" "$W/build.log"
dotnet "$(dll "$P")" "$PWD" --ref8f8-service-tests > "$W/test.log" 2>&1
grep -Fx 'REF8F8 checks 3956/3956' "$W/test.log"
dotnet "$(dll "$P")" "$PWD" --ref8f7-balance-tests > "$W/balance-regression.log" 2>&1
grep -Fx 'REF8F7 checks 3862/3862' "$W/balance-regression.log"
dotnet "$(dll "$P")" "$PWD" --ref8f5-stored-tests --require-storage-guard > "$W/stored-regression.log" 2>&1
grep -Fx 'REF8F5 checks 6020/6020' "$W/stored-regression.log"
dotnet "$(dll "$P")" "$PWD" --ref8f4-boundary-tests > "$W/t6-regression.log" 2>&1
grep -Fx 'REF8F3 topology checks 2376/2376' "$W/t6-regression.log"
dotnet "$(dll "$P")" "$PWD" --ref8f6-rating-tests > "$W/rating-regression.log" 2>&1
grep -Fx 'REF8F6 checks 784/784' "$W/rating-regression.log"
run(){ local mode=$1 want=$2 prog=$3;shift 3;local rc=0;mkdir -p "$W/full/$mode";dotnet "$(dll "$prog")" "$PWD" "$W/full/$mode" "$@" > "$W/full/$mode.log" 2>&1 || rc=$?; echo "$rc" > "$W/full/$mode.exit";test "$rc" = "$want"; }
run default_final 2 "$P"
run canonical_final 2 "$P" --ref6i-canonical-candidate
run unified 2 "$P" --ref7d-unified
build "$C" "$W/full/census-build.log"
run census 1 "$C"
build "$G" "$W/full/gh-build.log"
run gh 2 "$G" --ref7d-unified
python validation/REF8F8/analyze.py "$W" "$F7" "$PWD"
