#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]]; mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
p=tests/IVANCALC.Eaw.REF4E.Temperature.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/temperature-build.log" 2>&1
dotnet "$(find "$p/bin" -name "$(basename "$p").dll" -path '*/Release/net8.0/*' -print -quit)" "$root" >"$out/temperature.csv" 2>"$out/temperature.log"
bash scripts/REF3B/run.sh "$validation" "$out/regression" "${3:?Prior REF2 replay}" "${4:?Prior census}"
