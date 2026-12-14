#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: NEW_EVIDENCE_DIRECTORY [AUTHORIZED_NORMS_DIRECTORY]}")
[[ ! -e "$E" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$E"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
h=tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/H5056_build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
[[ -f "$dll" ]]
run_mode(){ local mode="$1" rc=0; dotnet "$dll" "$root" "$E/$mode" >"$E/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$E/$mode.exit"; [[ "$rc" == 2 ]]; }
run_mode default
export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger
run_mode selected
export E5D5B10A_PERIOD=printed
run_mode printed
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
dotnet build "$h" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/H5050_build.log" 2>&1
hdll=$(find "$h/bin" -name IVANCALC.Eaw.H5050.ExecutionCensusValidation.dll -path '*/Release/net8.0/*' -print -quit)
[[ -f "$hdll" ]]
rc=0; dotnet "$hdll" "$root" "$E/H5050" >"$E/H5050_run.log" 2>&1 || rc=$?; echo "$rc" >"$E/H5050.exit"; [[ "$rc" == 1 ]]
audit_args=(); [[ $# -lt 2 ]] || audit_args+=(--norms "$(realpath "$2")")
python3 scripts/AUDIT_WP23_R7H6_E5D5B12A.py "$E" "${audit_args[@]}" | tee "$E/audit.log"
echo 'B12A census reproduction PASS; normative admission HOLD'
