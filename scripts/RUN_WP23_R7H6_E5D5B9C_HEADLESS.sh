#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; parent="$(realpath "${2:?extracted B9B evidence/b9a-stop-01-ledger directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]; mkdir "$ev/targeted"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/build_final.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
run_mode(){ local dir="$1" mode="$2" rc=0; shift 2; E5D5B9_MODE="$mode" dotnet "$dll" "$root" "$dir/$mode" "$@" >"$dir/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$dir/$mode.exit"; echo "$mode $rc"; [[ "$rc" == 2 ]]; }
for mode in b9a-stop-01-ledger b9a-stop-01-nwg-fixed-light-month; do run_mode "$ev" "$mode"; done | tee "$ev/full_final.log"
for mode in b9a-stop-01-ledger b9a-stop-01-light b9a-stop-01-nwg-analogue b9a-stop-01-nwg-calendar-light b9a-stop-01-nwg-height-light b9a-stop-01-nwg-ref-solar b9a-stop-01-nwg-analogue-light b9a-stop-01-nwg-real-benchmark-light b9a-stop-01-nwg-real-benchmark-calendar b9a-stop-01-nwg-fixed-light-month b9a-stop-01-nwg-real-gamma b9a-stop-01-nwg-actual-solar-benchmark b9a-stop-01-nwg-inverse-height-light b9a-stop-01-nwg-actual-gains; do run_mode "$ev/targeted" "$mode" --b9c-nwg-only; done | tee "$ev/targeted_final.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B9C.py "$ev" "$parent" | tee "$ev/audit.log"
dotnet run --project tests/IVANCALC.Eaw.H5050.Validation.Tests -c Release -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/h5050_validation_tests.log" 2>&1
