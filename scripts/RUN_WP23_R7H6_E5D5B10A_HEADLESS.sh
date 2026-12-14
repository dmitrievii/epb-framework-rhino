#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; parent="$(realpath "${2:?extracted B10 evidence root}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
unset E5D5B3_MODE E5D5B7E_EXACT_FIXTURE_NAT E5D5B7H_SHARED_PUMP E5D5B7I_MODE E5D5B8A_MODE E5D5B5_TRACE E5D5B9_MODE E5D5B10A_PERIOD
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
run_mode(){ local mode="$1" rc=0; dotnet "$dll" "$root" "$ev/$mode" >"$ev/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$ev/$mode.exit"; [[ "$rc" == 2 ]]; }
run_mode default
export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger
run_mode selected
export E5D5B10A_PERIOD=printed
run_mode printed
unset E5D5B3_MODE E5D5B7E_EXACT_FIXTURE_NAT E5D5B7H_SHARED_PUMP E5D5B7I_MODE E5D5B8A_MODE E5D5B5_TRACE E5D5B9_MODE E5D5B10A_PERIOD
for test in IVANCALC.Eaw.H5050.Validation.Tests IVANCALC.Eaw.H5056.E5D5B8C.Tests IVANCALC.Eaw.H5056.E5D5B8D.Tests IVANCALC.Eaw.Core.ContractTests IVANCALC.Eaw.H5056.Validation.Tests; do
  dotnet run --project "tests/$test" -c Release -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/$test.log" 2>&1
done
python3 scripts/AUDIT_WP23_R7H6_E5D5B10A.py "$ev" "$parent" | tee "$ev/audit.log"
echo 'B10A reproduction PASS; statutory admission HOLD'
