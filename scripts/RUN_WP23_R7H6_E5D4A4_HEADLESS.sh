#!/usr/bin/env bash
# This is a numerical audit, not a native installer or statutory admission gate.
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
work="${1:-$(mktemp -d -t e5d4a4-XXXXXXXX)}"; mkdir -p "$work"; work="$(cd "$work" && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
for name in IVANCALC.Eaw.B8110.ValidationCaseExecutor IVANCALC.Eaw.B8110.ValidationRunner IVANCALC.Eaw.H5056.Phase510FinalRecertification; do
 dotnet build "tools/$name" -c Release --disable-build-servers -m:2 -p:UseSharedCompilation=false -p:RestoreConfigFile="$cfg" -o "$work/$name" | tee "$work/$name.build.log"
done
execute="$work/IVANCALC.Eaw.B8110.ValidationCaseExecutor/IVANCALC.Eaw.B8110.ValidationCaseExecutor.dll"
compare="$work/IVANCALC.Eaw.B8110.ValidationRunner/IVANCALC.Eaw.B8110.ValidationRunner.dll"
heating="$work/IVANCALC.Eaw.H5056.Phase510FinalRecertification/IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll"
for mode in fixture raw diagnostic; do
 opts=(); [[ $mode == fixture ]] || opts+=(--rebuild-external-transfers); [[ $mode != diagnostic ]] || opts+=(--diagnostic-nwg-pre2025-insulation)
 dotnet "$execute" --execution-manifest validation/B8110_6_2_2025/execution/execution-manifest.json --policy validation/B8110_6_2_2025/policies/policy-at2025-phase2-foundations.json --output "$work/$mode-candidate.json" "${opts[@]}" | tee "$work/$mode-run.log"
 set +e
 dotnet "$compare" --fixtures validation/B8110_6_2_2025 --candidate "$work/$mode-candidate.json" --report "$work/$mode-report.json" | tee "$work/$mode-compare.log"
 status=${PIPESTATUS[0]}; set -e; echo "$status" > "$work/$mode-compare.exit"
 [[ $status == 0 || $status == 1 || $status == 2 ]] || exit "$status"
 python3 validation/B8110_6_2_2025/audit/verify_iso52016_common_monthly.py --candidate "$work/$mode-candidate.json" --output "$work/$mode-independent-monthly.json"
done
for mode in h5056-base h5056-refdiag; do
 opts=(); [[ $mode == h5056-base ]] || opts+=(--diagnostic-reference-boilers)
 set +e
 dotnet "$heating" "$root" "$work/$mode" "${opts[@]}" | tee "$work/$mode.log"
 status=${PIPESTATUS[0]}; set -e; echo "$status" > "$work/$mode.exit"
 [[ $status == 0 || $status == 2 ]] || exit "$status"
done
python3 scripts/AUDIT_WP23_R7H6_E5D4A4_USEFUL_DEMAND.py "$root" "$work" | tee "$work/audit.log"
# This diagnostic launcher cannot grant statutory admission.
exit 2
