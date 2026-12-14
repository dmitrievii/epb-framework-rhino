#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence output directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
python3 scripts/AUDIT_WP23_R7H6_E5D5B7C.py "$ev" > "$ev/audit.log"
p=tests/IVANCALC.Eaw.H5056.E5D5B7C.Tests
dotnet build "$p" -c Release -m:2 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.E5D5B7C.Tests.dll' -print -quit)
dotnet "$dll" "$ev/kernel_inputs.json" | tee "$ev/compiled.log"
