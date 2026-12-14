#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: launcher NEW_EVIDENCE_DIRECTORY}")
[[ ! -e "$E" ]] || { echo 'Evidence directory must not exist' >&2; exit 1; }
mkdir -p "$E"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
b=tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor
# Builds are sequential to prevent shared dependency write races.
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/build.log" 2>&1
dotnet build "$b" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/b8110-build.log" 2>&1
dotnet run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests -c Release -p:RestoreConfigFile="$cfg" >"$E/phase54.log" 2>&1
exe=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
bexe=$(find "$b/bin" -name IVANCALC.Eaw.B8110.ValidationCaseExecutor.dll -path '*/Release/net8.0/*' -print -quit)
run(){ local name="$1"; shift; local rc=0; "$@" >"$E/$name.log" 2>&1 || rc=$?; echo "$rc" >"$E/$name.exit"; [[ "$rc" == 2 ]]; }
for f in 0 1; do
  run "freq-$f" env E5D5B11G_MODE=hp-buffer-rated-dhw E5D5B11L_RECEIPT=1 E5D5B11L_SITE_FREQUENCY="$f" E5D5B10_AUDIT=1 dotnet "$exe" "$root" "$E/freq-$f"
done
run default dotnet "$exe" "$root" "$E/default"
dotnet "$bexe" --execution-manifest validation/B8110_6_2_2025/execution/execution-manifest.json --policy validation/B8110_6_2_2025/policies/policy-at2025-phase2-foundations.json --output "$E/b8110.json" --rebuild-external-transfers >"$E/b8110.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B11L.py "$root" "$E" | tee "$E/audit.log"
