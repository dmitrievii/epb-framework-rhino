#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; norms="$(realpath "${2:?licensed standards directory}")"; parent="$(realpath "${3:?extracted B10G evidence directory}")"
bash scripts/RUN_WP23_R7H6_E5D5B10G_HEADLESS.sh "$ev" "$norms" "$parent"
name=IVANCALC.Eaw.H5056.Phase52.Tests
dotnet build "tests/$name" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/$name.build.log" 2>&1
dotnet "$(find "tests/$name/bin" -name "$name.dll" -path '*/Release/net8.0/*' -print -quit)" >"$ev/$name.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B10H.py "$ev" "$norms" "$parent" | tee "$ev/B10H_audit.log"
echo 'B10H topology conditional qualification PASS; statutory admission HOLD'
