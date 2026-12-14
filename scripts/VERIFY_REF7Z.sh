#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); mkdir -p "$W"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tests/IVANCALC.Eaw.H5050.REF6B.Tests
# Source gate before the existing complete regression. The H5050 census must remain non-passing
# until actual source authority and numeric parity are proven; a nonzero census is expected.
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/ref7z-gate-build.log" 2>&1
dotnet "$(find "$P/bin" -name "$(basename "$P").dll" -print -quit)" > "$W/ref7z-gate-test.log" 2>&1
test "$(grep -c '^PASS,REF7Z ' "$W/ref7z-gate-test.log")" = 12
bash scripts/VERIFY_REF7Y.sh "$W"
