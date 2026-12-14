#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; norms="$(realpath "${2:?licensed standards directory}")"; parent="$(realpath "${3:?extracted B10E evidence directory}")"
bash scripts/RUN_WP23_R7H6_E5D5B10E_HEADLESS.sh "$ev" "$norms" "$parent"
python3 scripts/AUDIT_WP23_R7H6_E5D5B10F.py "$ev" "$norms" | tee "$ev/B10F_audit.log"
for name in IVANCALC.Eaw.H5057H5058.Validation.Tests IVANCALC.Eaw.H5056.Phase56.Tests; do
  dotnet build "tests/$name" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/$name.build.log" 2>&1
  dotnet "$(find "tests/$name/bin" -name "$name.dll" -path '*/Release/net8.0/*' -print -quit)" >"$ev/$name.log" 2>&1
done
echo 'B10F conditional annual route reproduction PASS; statutory admission HOLD'
