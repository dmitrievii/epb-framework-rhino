#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; sources="$(realpath "${2:?normative PDF directory}")"; parent="$(realpath "${3:?B7E canonical evidence directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
# Census exit 2 means statutory admission remains HOLD; numerical tests are evaluated independently.
run(){ local mode="$1" nat="$2" scope="$3" folder="$4" rc=0; E5D5B3_MODE="$mode" E5D5B7E_EXACT_FIXTURE_NAT="$nat" E5D5B7H_SHARED_PUMP="$scope" E5D5B5_TRACE=1 dotnet "$dll" "$root" "$ev/$folder" > "$ev/$folder.log" 2>&1 || rc=$?; echo "$rc" > "$ev/$folder.exit"; [[ "$rc" == 2 ]]; }
# The explicit environment route must fail closed for both production mode and absent exact-fixture authorization.
for attempt in default missing-nat; do
  mode=default; [[ "$attempt" == missing-nat ]] && mode=b7d-cross-pre2025-full-runtime
  rc=0; E5D5B3_MODE="$mode" E5D5B7E_EXACT_FIXTURE_NAT=0 E5D5B7H_SHARED_PUMP=core dotnet "$dll" "$root" "$ev/forbidden-$attempt" > "$ev/guard-$attempt.log" 2>&1 || rc=$?
  echo "$rc" > "$ev/guard-$attempt.exit"; [[ "$rc" != 0 && ! -d "$ev/forbidden-$attempt" ]]; grep -q 'B7H shared-pump candidate requires' "$ev/guard-$attempt.log"
done
run b7d-cross-pre2025-full-runtime 1 core core-full & a=$!; run b7d-cross-pre2025-runtime 1 core core-fraction & b=$!; wait "$a"; wait "$b"
run b7d-cross-pre2025-full-runtime 1 extension extension-full & a=$!; run default 0 off default & b=$!; wait "$a"; wait "$b"
p=tests/IVANCALC.Eaw.H5056.E5D5B7H.Tests
dotnet build "$p" -c Release -m:2 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/guard-build.log" 2>&1
dotnet "$(find "$p/bin" -name IVANCALC.Eaw.H5056.E5D5B7H.Tests.dll -path '*/Release/net8.0/*' -print -quit)" | tee "$ev/guard.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B7H.py "$ev" "$sources" "$parent" | tee "$ev/audit.log"
