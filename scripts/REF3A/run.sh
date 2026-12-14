#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must be new' >&2; exit 1; }; mkdir -p "$out"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
for p in tests/IVANCALC.Eaw.REF3.Distribution.Tests tests/IVANCALC.Eaw.H5056.Phase52.Tests tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation; do
 dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/$(basename "$p").build.log" 2>&1
done
locate(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
dotnet "$(locate tests/IVANCALC.Eaw.REF3.Distribution.Tests)" "$root" >"$out/distribution.csv" 2>"$out/distribution.log"
dotnet "$(locate tests/IVANCALC.Eaw.H5056.Phase52.Tests)" >"$out/Phase52.log"
bash scripts/REF2/run.sh "$validation" "$out/REF2_Replay"
rc=0; dotnet "$(locate tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification)" "$root" "$out/H5056_Default_Census" >"$out/H5056.log" 2>&1 || rc=$?; [[ "$rc" == 2 || "$rc" == 0 ]]
rc=0; dotnet "$(locate tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation)" "$root" "$out/H5050_Execution_Census" >"$out/H5050.log" 2>&1 || rc=$?; [[ "$rc" == 1 || "$rc" == 0 ]]
echo 'REF3A execution complete; review classification and normative admission separately.'
