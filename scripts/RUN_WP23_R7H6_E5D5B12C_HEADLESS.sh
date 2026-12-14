#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: NEW_EVIDENCE_DIRECTORY B12B_EVIDENCE_DIRECTORY}")
P=$(realpath "${2:?B12B evidence directory required}")
[[ ! -e "$E" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$E"
clear_modes(){ while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env); }
clear_modes
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
t=tests/IVANCALC.Eaw.H5056.Phase54.Tests
for project in "$p" "$t"; do dotnet build "$project" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/$(basename "$project").build.log" 2>&1; done
dll=$(find "$p/bin" -name "$(basename "$p").dll" -path '*/Release/net8.0/*' -print -quit)
tdll=$(find "$t/bin" -name "$(basename "$t").dll" -path '*/Release/net8.0/*' -print -quit)
run_mode(){ local mode="$1" rc=0; dotnet "$dll" "$root" "$E/$mode" >"$E/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$E/$mode.exit"; [[ "$rc" == 2 ]]; }
run_mode default
export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger
run_mode selected
clear_modes
export E5D5B12B_T54_FAN_HOURS=24 E5D5B12C_DHW_TOPOLOGY=branch-only
run_mode branch-only
unset E5D5B12C_DHW_TOPOLOGY
export E5D5B12C_FAN_PERIOD=hwb
run_mode hwb-fan
export E5D5B12C_DHW_TOPOLOGY=branch-only
run_mode hwb-fan-branch
export E5D5B12C_IR=table38
run_mode ir-full
clear_modes
export E5D5B12B_T8_EQ94_DIAGNOSTIC=1 E5D5B12C_ROOM_PERIOD=full
run_mode t8-full
clear_modes
dotnet "$tdll" >"$E/Phase54.log" 2>&1; echo 0 >"$E/Phase54.exit"
python3 scripts/AUDIT_WP23_R7H6_E5D5B12C.py "$E" "$P" | tee "$E/audit.log"
echo 'B12C regression/receipt audit PASS; normative admission HOLD'
