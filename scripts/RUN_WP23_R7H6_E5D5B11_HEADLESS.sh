#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; parent="$(realpath "${2:?extracted B10H evidence root}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
unset E5D5B3_MODE E5D5B7E_EXACT_FIXTURE_NAT E5D5B7H_SHARED_PUMP E5D5B7I_MODE E5D5B8A_MODE E5D5B5_TRACE E5D5B9_MODE E5D5B10A_PERIOD E5D5B10D_ANNEX E5D5B10G_NAT E5D5B10H_TOPOLOGY
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
cfg="$root/scripts/E5B1_NuGet.config"
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$ev/new-build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
for mode in default selected; do
 (if [[ "$mode" == selected ]]; then export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger; fi
 rc=0; dotnet "$dll" "$root" "$ev/new-$mode" >"$ev/new-$mode.log" 2>&1 || rc=$?; echo "$rc" >"$ev/new-$mode.exit"; [[ "$rc" == 2 ]])
done
dotnet run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests -c Release -p:RestoreConfigFile="$cfg" >"$ev/new-hp54.log" 2>&1
dotnet run --project tests/IVANCALC.Eaw.EN15316Part4.Stage6B2.HeatPumpNumerics.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false -p:RestoreConfigFile="$cfg" -- "$ev/en-receipts.json" >"$ev/en-receipts.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B11.py "$ev" "$parent" | tee "$ev/B11_audit.log"
echo 'B11 bounded numerical checks PASS; statutory admission HOLD'
