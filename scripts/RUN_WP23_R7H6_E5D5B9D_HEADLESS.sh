#!/usr/bin/env bash
set -euo pipefail
ulimit -c 0
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; parent="$(realpath "${2:?extracted B9C evidence/b9a-stop-01-ledger directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]; mkdir "$ev/targeted"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/build_final.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
run_mode(){ local dir="$1" mode="$2" rc=0; shift 2; E5D5B9_MODE="$mode" dotnet "$dll" "$root" "$dir" "$@" >"$dir.log" 2>&1 || rc=$?; echo "$rc" >"$dir.exit"; echo "$mode $rc"; [[ "$rc" == 2 ]]; }
run_mode "$ev/full_baseline" b9a-stop-01-ledger
for suffix in ledger nwg-b9d-gross-dhw nwg-b9d-hygienic nwg-b9d-light-calendar nwg-b9d-light-equal-base nwg-b9d-light-full nwg-b9d-light-net nwg-b9d-light-net-calendar nwg-b9d-light-net-equal nwg-b9d-light-usage nwg-b9d-light-use-hours nwg-b9d-realvolume-residential nwg-b9d-refvolume-office; do mode="b9a-stop-01-$suffix"; run_mode "$ev/targeted/$mode" "$mode" --b9c-nwg-only; done | tee "$ev/targeted_final.log"
rc=0; E5D5B9_MODE=b9a-stop-01-nwg-b9d-light-net-equal dotnet "$dll" "$root" "$ev/guard_rejected" >"$ev/guard_rejected.log" 2>&1 || rc=$?; echo "$rc" >"$ev/guard_rejected.exit"; [[ "$rc" != 0 && "$rc" != 2 ]]; grep -i 'targeted\|nwg-only' "$ev/guard_rejected.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B9D.py "$ev" "$parent" | tee "$ev/audit.log"
dotnet run --project tests/IVANCALC.Eaw.H5050.Validation.Tests -c Release -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/h5050_validation_tests.log" 2>&1
echo 'B9D reproduction PASS (normative admission HOLD)'
