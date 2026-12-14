#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
unset E5D5B3_MODE E5D5B7E_EXACT_FIXTURE_NAT E5D5B7H_SHARED_PUMP E5D5B7I_MODE E5D5B8A_MODE E5D5B5_TRACE E5D5B9_MODE E5D5B10A_PERIOD E5D5B10D_ANNEX E5D5B10G_NAT E5D5B10H_TOPOLOGY E5D5B11A_MODE E5D5B11D_REFERENCE E5D5B11G_MODE
cfg="$root/scripts/E5B1_NuGet.config"; p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; d=tools/IVANCALC.Eaw.H5056.B11HDiagnostics
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$ev/recertification_build.log" 2>&1
dotnet build "$d" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$ev/b11h_build.log" 2>&1
exe=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
dexe=$(find "$d/bin" -name IVANCALC.Eaw.H5056.B11HDiagnostics.dll -path '*/Release/net8.0/*' -print -quit)
for mode in default selected cross-class hp-buffer boiler-buffer hp-buffer-rated-dhw boiler-buffer-rated-dhw; do
 (tag="$mode"; if [[ "$mode" == hp-buffer || "$mode" == boiler-buffer ]]; then tag="baseline-$mode"; fi
 if [[ "$mode" == cross-class ]]; then export E5D5B11D_REFERENCE=cross-class; fi
 if [[ "$mode" == *buffer* ]]; then export E5D5B11G_MODE="$mode"; fi
 if [[ "$mode" == selected ]]; then export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger; fi
 rc=0; dotnet "$exe" "$root" "$ev/$tag" >"$ev/$tag.log" 2>&1 || rc=$?; echo "$rc" >"$ev/$tag.exit"; [[ "$rc" == 2 ]])
done
dotnet run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests -c Release -p:RestoreConfigFile="$cfg" >"$ev/phase54.log" 2>&1
dotnet "$dexe" "$ev/baseline-hp-buffer/service-balance-trace.json" "$ev/baseline-boiler-buffer/service-balance-trace.json" "$ev/B11H_RECEIPTS.json" | tee "$ev/b11h_run.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B11H.py "$root" "$ev" | tee "$ev/b11h_audit.log"
