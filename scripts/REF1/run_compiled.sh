#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD
v=$(realpath "$1"); out=$(realpath -m "${2:-/tmp/REF1-compiled-pv-months.csv}")
[[ ! -e "$out" ]] || { echo 'Refusing to overwrite an existing receipt' >&2; exit 1; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tests/IVANCALC.Eaw.REF1.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config"
dll=$(find "$p/bin" -name 'IVANCALC.Eaw.REF1.Tests.dll' -path '*/Release/net8.0/*' -print -quit)
dotnet "$dll" "$v/04_Conversion_Factors/APH_AUT_EA_2025_STROM_mon.csv" "$v/03_Comparison/pv-conditional-inputs.csv" "$out"
