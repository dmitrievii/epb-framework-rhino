#!/usr/bin/env bash
set -euo pipefail
# Run from the unpacked B12P source. Parent ZIPs are immutable audit inputs.
# Usage: B12O_SOURCE.zip B12D_EVIDENCE.zip B12M_EVIDENCE.zip NORMS_DIRECTORY NEW_EVIDENCE_DIRECTORY
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD; P=$(realpath "$1"); D=$(realpath "$2"); M=$(realpath "$3"); N=$(realpath "$4"); E=$(realpath -m "$5")
[[ ! -e "$E" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$E/compiled"; C="$E/compiled"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
python3 scripts/AUDIT_WP23_R7H6_E5D5B12P.py "$P" "$D" "$E" --norms "$N" >"$E/independent.log"
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; q=tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation; t=tests/IVANCALC.Eaw.H5056.Phase54.Tests
build(){ local rc=0; dotnet build "$1" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$C/$2.build.log" 2>&1 || rc=$?; echo "$rc" >"$C/$2.build.exit"; [[ "$rc" == 0 ]]; }
build "$p" Phase510.final; build "$q" "$(basename "$q")"; build "$t" "$(basename "$t")"
locate(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
dll=$(locate "$p"); qdll=$(locate "$q"); tdll=$(locate "$t")
run(){ local rc=0; dotnet "$dll" "$root" "$C/$1" >"$C/$1.log" 2>&1 || rc=$?; echo "$rc" >"$C/$1.exit"; [[ "$rc" == 2 ]]; }
(E5D5B12D_MODE=elementary E5D5B5_TRACE=1 E5D5B12P_PV_RECEIPT=1 run pv)
run default
(export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger; E5D5B12D_MODE=consolidated run consolidated; E5D5B12E_REFERENCE=conventional run conventional)
rc=0; dotnet "$qdll" "$root" "$C/h5050" >"$C/h5050.log" 2>&1 || rc=$?; echo "$rc" >"$C/h5050.exit"; [[ "$rc" == 1 ]]
dotnet "$tdll" >"$C/Phase54.log" 2>&1; echo 0 >"$C/Phase54.exit"
python3 scripts/VERIFY_WP23_R7H6_E5D5B12P_COMPILED.py "$E" "$M" | tee "$E/compiled-verification.log"
