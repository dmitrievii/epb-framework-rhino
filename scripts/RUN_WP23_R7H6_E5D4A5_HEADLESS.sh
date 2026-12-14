#!/usr/bin/env bash
# Development qualification only; statutory national admission intentionally remains HOLD.
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
work="${1:-$(mktemp -d -t e5d4a5-XXXXXXXX)}"; mkdir -p "$work"; work="$(cd "$work" && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
for spec in tests/IVANCALC.Eaw.H5056.E5D4A5.Tests tests/IVANCALC.Eaw.H5056.E5D4A3.Tests tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor tools/IVANCALC.Eaw.B8110.ValidationRunner; do
 name="${spec##*/}"
 dotnet build "$spec" -c Release --disable-build-servers -m:2 -p:UseSharedCompilation=false -p:RestoreConfigFile="$cfg" -o "$work/$name" | tee "$work/$name.build.log"
done
for name in IVANCALC.Eaw.H5056.E5D4A5.Tests IVANCALC.Eaw.H5056.E5D4A3.Tests; do dotnet "$work/$name/$name.dll" "$root" | tee "$work/$name.log"; done
exe="$work/IVANCALC.Eaw.H5056.Phase510FinalRecertification/IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll"
for mode in base scoped; do
 opts=(); [[ $mode != scoped ]] || opts+=(--scoped-reference-boilers)
 set +e; dotnet "$exe" "$root" "$work/$mode" "${opts[@]}" | tee "$work/$mode.log"; status=${PIPESTATUS[0]}; set -e
 echo "$status" > "$work/$mode.exit"; [[ $status == 0 || $status == 2 ]] || exit "$status"
done
python3 scripts/AUDIT_WP23_R7H6_E5D4A5_REFERENCE_SCOPE.py "$work" | tee "$work/audit.log"
execute="$work/IVANCALC.Eaw.B8110.ValidationCaseExecutor/IVANCALC.Eaw.B8110.ValidationCaseExecutor.dll"
compare="$work/IVANCALC.Eaw.B8110.ValidationRunner/IVANCALC.Eaw.B8110.ValidationRunner.dll"
for mode in fixture raw diagnostic; do
 opts=(); [[ $mode == fixture ]] || opts+=(--rebuild-external-transfers); [[ $mode != diagnostic ]] || opts+=(--diagnostic-nwg-pre2025-insulation)
 dotnet "$execute" --execution-manifest validation/B8110_6_2_2025/execution/execution-manifest.json --policy validation/B8110_6_2_2025/policies/policy-at2025-phase2-foundations.json --output "$work/b8110-$mode-candidate.json" "${opts[@]}" | tee "$work/b8110-$mode-run.log"
 set +e; dotnet "$compare" --fixtures validation/B8110_6_2_2025 --candidate "$work/b8110-$mode-candidate.json" --report "$work/b8110-$mode-report.json" | tee "$work/b8110-$mode-compare.log"; status=${PIPESTATUS[0]}; set -e
 echo "$status" > "$work/b8110-$mode-compare.exit"; [[ $status == 0 || $status == 1 || $status == 2 ]] || exit "$status"
done
exit 2
