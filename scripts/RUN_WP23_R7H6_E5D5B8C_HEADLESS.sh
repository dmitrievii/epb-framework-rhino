#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; sources="$(realpath "${2:?normative PDFs}")"; parent="$(realpath "${3:?fresh B8B parent evidence, default/full/b8b}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
ulimit -c 0
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
run(){ local m="$1" rc=0; if [[ "$m" == default ]]; then E5D5B3_MODE=default E5D5B7H_SHARED_PUMP=off E5D5B7I_MODE=off E5D5B7E_EXACT_FIXTURE_NAT=0 E5D5B5_TRACE=1 E5D5B8A_MODE=off dotnet "$dll" "$root" "$ev/$m" >"$ev/$m.log" 2>&1 || rc=$?; else E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE="$m" E5D5B5_TRACE=1 dotnet "$dll" "$root" "$ev/$m" >"$ev/$m.log" 2>&1 || rc=$?; fi; echo "$rc" >"$ev/$m.exit"; [[ "$rc" == 2 ]]; }
for m in b8c-cycling b8c b8c-extended; do
  rc=0; E5D5B3_MODE=default E5D5B7H_SHARED_PUMP=off E5D5B7I_MODE=off E5D5B7E_EXACT_FIXTURE_NAT=0 E5D5B5_TRACE=1 E5D5B8A_MODE="$m" dotnet "$dll" "$root" "$ev/forbidden-$m" >"$ev/guard-rejected-$m.log" 2>&1 || rc=$?
  echo "$rc" >"$ev/guard-rejected-$m.exit"; [[ "$rc" != 0 && ! -d "$ev/forbidden-$m" ]]; grep -q 'B8A requires' "$ev/guard-rejected-$m.log"
done
run default & a=$!; run full & b=$!; run b8b & c=$!; wait "$a"; wait "$b"; wait "$c"
run b8c-cycling & a=$!; run b8c & b=$!; run b8c-extended & c=$!; wait "$a"; wait "$b"; wait "$c"
p=tests/IVANCALC.Eaw.H5056.E5D5B8C.Tests
dotnet build "$p" -c Release -m:2 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/guard-build.log" 2>&1
dotnet "$(find "$p/bin" -name IVANCALC.Eaw.H5056.E5D5B8C.Tests.dll -path '*/Release/net8.0/*' -print -quit)" | tee "$ev/guard.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B8C.py "$ev" "$sources" "$parent" | tee "$ev/independent_audit.log"
