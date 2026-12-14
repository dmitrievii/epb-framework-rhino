#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: NEW_EVIDENCE_DIRECTORY B12F_EVIDENCE_DIRECTORY}")
P=$(realpath "${2:?B12F evidence required}")
[[ ! -e "$E" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$E"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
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
(export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger E5D5B12D_MODE=consolidated; run_mode consolidated) & b=$!
(export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger; E5D5B12E_REFERENCE=conventional run_mode conventional) & c=$!
(E5D5B12F_MODE=printed run_mode printed) & d=$!
(E5D5B12F_MODE=full run_mode full) & j=$!
(E5D5B12F_MODE=direct run_mode direct) & k=$!
(E5D5B12E_REFERENCE=hp-default-rating run_mode hp-default-rating) & f=$!
(rc=0; dotnet "$hdll" "$root" "$E/h5050" >"$E/h5050.log" 2>&1 || rc=$?; echo "$rc" >"$E/h5050.exit"; [[ "$rc" == 1 ]]) & h=$!
wait "$a"; wait "$b"; wait "$c"; wait "$d"; wait "$f"; wait "$h"; wait "$j"; wait "$k"
for mode in local-store central-store central-exchanger central-all solar-boundary solar-cap shared-runtime gross-runtime fan-runtime; do (E5D5B12F_MODE="$mode" run_mode "$mode"); done
dotnet "$tdll" >"$E/Phase54.log" 2>&1; echo 0 >"$E/Phase54.exit"
python3 scripts/AUDIT_WP23_R7H6_E5D5B12G.py "$E" "$P" | tee "$E/audit.log"
echo 'B12G shared auxiliary and solar diagnostics and regression PASS; normative admission HOLD'
