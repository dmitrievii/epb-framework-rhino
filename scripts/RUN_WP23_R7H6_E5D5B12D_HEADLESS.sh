#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: NEW_EVIDENCE_DIRECTORY B12C_EVIDENCE_DIRECTORY}")
P=$(realpath "${2:?B12C evidence required}")
[[ ! -e "$E" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$E"
clear_modes(){ while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env); }
clear_modes
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
q=tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation
t=tests/IVANCALC.Eaw.H5056.Phase54.Tests
for project in "$p" "$q" "$t"; do dotnet build "$project" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/$(basename "$project").build.log" 2>&1; done
locate(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
dll=$(locate "$p"); hdll=$(locate "$q"); tdll=$(locate "$t")
run_mode(){ local mode="$1" rc=0; dotnet "$dll" "$root" "$E/$mode" >"$E/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$E/$mode.exit"; [[ "$rc" == 2 ]]; }
run_mode default & a=$!
(E5D5B12D_MODE=period run_mode period) & b=$!
(E5D5B12D_MODE=elementary run_mode elementary) & c=$!
(export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger E5D5B12D_MODE=consolidated; run_mode consolidated) & d=$!
(rc=0; dotnet "$hdll" "$root" "$E/h5050" >"$E/h5050.log" 2>&1 || rc=$?; echo "$rc" >"$E/h5050.exit"; [[ "$rc" == 1 ]]) & h=$!
wait "$a"; wait "$b"; wait "$c"; wait "$d"; wait "$h"
dotnet "$tdll" >"$E/Phase54.log" 2>&1; echo 0 >"$E/Phase54.exit"
python3 scripts/AUDIT_WP23_R7H6_E5D5B12D.py "$E" "$P" | tee "$E/audit.log"
echo 'B12D numerical qualification/receipt audit PASS; normative admission HOLD'
