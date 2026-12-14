#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must be new' >&2; exit 1; }; mkdir -p "$out"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
bash scripts/REF2/run.sh "$validation" "$out/REF2_Replay"
for p in tests/IVANCALC.Eaw.REF3B.Hydronic.Tests tests/IVANCALC.Eaw.REF3.Distribution.Tests tests/IVANCALC.Eaw.H5056.Phase52.Tests; do
 dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/$(basename "$p").build.log" 2>&1
done
locate(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
dotnet "$(locate tests/IVANCALC.Eaw.REF3B.Hydronic.Tests)" "$out/REF2_Replay/runs" >"$out/hydronic-monthly.csv" 2>"$out/hydronic-tests.log"
dotnet "$(locate tests/IVANCALC.Eaw.REF3.Distribution.Tests)" "$root" >"$out/distribution.csv" 2>"$out/distribution.log"
dotnet "$(locate tests/IVANCALC.Eaw.H5056.Phase52.Tests)" >"$out/phase52.log"
rc=0; dotnet "$(locate tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification)" "$root" "$out/H5056_Default_Census" >"$out/default.log" 2>&1 || rc=$?; echo "$rc" >"$out/default.exit"; [[ "$rc" == 2 || "$rc" == 0 ]]
extra=(); if [[ $# -ge 3 ]]; then extra+=(--parent-replay "$(realpath "$3")"); fi; if [[ $# -ge 4 ]]; then extra+=(--default "$out/H5056_Default_Census" --parent-default "$(realpath "$4")"); fi
python3 scripts/REF3B/audit.py "$out/REF2_Replay" "$out/hydronic-monthly.csv" "$out/audit" "${extra[@]}" | tee "$out/audit.log"
echo 'REF3B compiled and independent verification complete; normative admission remains HOLD.'
