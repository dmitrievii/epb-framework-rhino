#!/usr/bin/env bash
# Diagnostic campaign success is NOT official H5056 reference acceptance.
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty output directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll' -print -quit); [[ -f "$dll" ]]
rc=0; E5D5B3_MODE=default E5D5B5_TRACE=1 dotnet "$dll" "$root" "$ev/fresh-default" > "$ev/run.log" 2>&1 || rc=$?
echo "$rc" > "$ev/default.exit"; [[ $rc == 2 ]]
python3 scripts/AUDIT_WP23_R7H6_E5D5B7B.py "$ev/fresh-default/service-balance-trace.json" "$ev" | tee "$ev/audit.log"
python3 - "$ev" <<'PY'
import json,sys
from pathlib import Path
s=json.loads((Path(sys.argv[1])/'summary.json').read_text())
assert s['b8110_control_pass']==12
assert s['matched_nat_checks']==696 and s['matched_nat_pass']==694
assert s['matched_nat_max_heb']<1e-8
assert s['source_admission'] is False
assert not any(x['passed_months']==12 and x['annual_pass'] for x in s['modes'])
print('PASS diagnostic reproduction; H5056 full-year reference acceptance HOLD')
PY
