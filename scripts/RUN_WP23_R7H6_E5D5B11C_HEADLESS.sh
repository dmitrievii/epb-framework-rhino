#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; parent="$(realpath "${2:?extracted B11B evidence directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
unset E5D5B3_MODE E5D5B7E_EXACT_FIXTURE_NAT E5D5B7H_SHARED_PUMP E5D5B7I_MODE E5D5B8A_MODE E5D5B5_TRACE E5D5B9_MODE E5D5B10A_PERIOD E5D5B10D_ANNEX E5D5B10G_NAT E5D5B10H_TOPOLOGY E5D5B11A_MODE
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; cfg="$root/scripts/E5B1_NuGet.config"
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$ev/build.log" 2>&1
exe=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
for mode in baseline local-dhw; do
 rc=0; E5D5B11A_MODE="$mode" dotnet "$exe" "$root" "$ev/$mode" >"$ev/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$ev/$mode.exit"; [[ "$rc" == 2 ]]
done
for mode in default selected; do
 (if [[ "$mode" == selected ]]; then export E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger; fi
 rc=0; dotnet "$exe" "$root" "$ev/$mode" >"$ev/$mode.log" 2>&1 || rc=$?; echo "$rc" >"$ev/$mode.exit"; [[ "$rc" == 2 ]])
done
dotnet run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests -c Release -p:RestoreConfigFile="$cfg" >"$ev/phase54.log" 2>&1
python3 - "$root" "$ev" <<'PY_EFH'
import json,sys
from pathlib import Path
root,ev=map(Path,sys.argv[1:]);base=root/'validation/B8110_6_2_2025/execution';m=json.loads((base/'execution-manifest.json').read_text());m['cases']=[x for x in m['cases'] if x['caseId']=='B8110_6_2_EFH_V2'];assert len(m['cases'])==1
for row in m['cases'][0]['scenarios']:row['projectFile']=str(base/row['projectFile'])
(ev/'EFH_EXECUTION.json').write_text(json.dumps(m,indent=2))
PY_EFH
dotnet run --project tools/IVANCALC.Eaw.B8110.ValidationCaseExecutor -c Release -p:RestoreConfigFile="$cfg" -- --execution-manifest "$ev/EFH_EXECUTION.json" --policy "$root/validation/B8110_6_2_2025/policies/policy-at2025-phase2-foundations.json" --rebuild-external-transfers --output "$ev/EFH_EXECUTED.json" >"$ev/efh.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B11C.py "$ev" "$parent" | tee "$ev/audit.log"
