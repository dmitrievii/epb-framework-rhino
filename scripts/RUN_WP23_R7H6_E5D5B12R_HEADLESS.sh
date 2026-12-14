#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD; norms=$(realpath "${1:?original normative PDFs directory}"); out=$(realpath -m "${2:?new evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$out/runs"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
for project in tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation tests/IVANCALC.Eaw.H5056.B12R.Tests tests/IVANCALC.Eaw.H5056.Phase54.Tests; do
  dotnet build "$project" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/$(basename "$project").build.log" 2>&1
done
locate(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
dll=$(locate tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification); hdll=$(locate tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation)
run(){ local n="$1" rc=0; shift; env "$@" dotnet "$dll" "$root" "$out/runs/$n" >"$out/runs/$n.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/$n.exit"; [[ "$rc" == 2 ]]; }
common=(E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger)
run consolidated "${common[@]}" E5D5B12D_MODE=consolidated
run conventional "${common[@]}" E5D5B12E_REFERENCE=conventional
run printed E5D5B12F_MODE=printed
run hp-default-rating E5D5B12E_REFERENCE=hp-default-rating
rc=0; dotnet "$hdll" "$root" "$out/runs/h5050" >"$out/runs/h5050.log" 2>&1 || rc=$?; echo "$rc" >"$out/runs/h5050.exit"; [[ "$rc" == 1 ]]
dotnet "$(locate tests/IVANCALC.Eaw.H5056.B12R.Tests)" "$out/B12R.compiled.json" >"$out/B12R.run.log" 2>&1
dotnet "$(locate tests/IVANCALC.Eaw.H5056.Phase54.Tests)" >"$out/Phase54.run.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B12R.py "$norms" "$out/runs" "$out" >"$out/audit.log"
python3 - "$out" <<'PY'
import json,sys
from pathlib import Path
j=json.loads((Path(sys.argv[1])/'summary.json').read_text()); assert j['union']=={'MATCH':82,'RESIDUAL':27,'BLOCKED':4}; assert j['unparsed']==0; assert j['focused_checks']=={'PASS':13}; assert len(j['source_differences'])==1 and j['source_differences'][0]['table']==126 and j['source_differences'][0]['field']=='EEBRK'; print('B12R source audit and multi-route diagnostic census PASS; statutory admission HOLD')
PY
