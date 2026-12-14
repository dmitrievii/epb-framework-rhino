#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: NEW_EVIDENCE_DIRECTORY INPUT_DIRECTORY}")
P=$(realpath "${2:?Input directory from B11O evidence}")
[[ ! -e "$E" ]] || { echo 'Evidence directory must not exist' >&2; exit 1; }
mkdir -p "$E"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
python3 - "$P" "$root/validation/H5056_2_2025/b11o-parent-input-hashes.json" <<'PY'
import json,sys,hashlib,pathlib
P=pathlib.Path(sys.argv[1]); hashes=json.load(open(sys.argv[2]))
for f,h in hashes.items():assert hashlib.sha256((P/f).read_bytes()).hexdigest()==h,f
print('B11O input hashes PASS')
PY
cfg="$root/scripts/E5B1_NuGet.config"
d=tools/IVANCALC.Eaw.H5056.B11ODiagnostics
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$d" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/build.log" 2>&1
exe=$(find "$d/bin" -name IVANCALC.Eaw.H5056.B11ODiagnostics.dll -path '*/Release/net8.0/*' -print -quit)
dotnet "$exe" "$P/B11O_INPUTS.jsonl" "$E" | tee "$E/run.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B11O.py "$P/B11O_INPUTS.jsonl" "$E" "$P/B11M_CARRIER_INTERVALS.csv" | tee "$E/audit.log"
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/regression-build.log" 2>&1
pex=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
rc=0; dotnet "$pex" "$root" "$E/regression" >"$E/regression.log" 2>&1 || rc=$?
echo "$rc" >"$E/regression.exit"; [[ "$rc" == 2 ]]
dotnet run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests -c Release -p:RestoreConfigFile="$cfg" >"$E/phase54.log" 2>&1
python3 - "$E" "$root/validation/H5056_2_2025/b11l-parent-regression-hashes.json" <<'PY'
import csv,hashlib,json,pathlib,sys
E=pathlib.Path(sys.argv[1]);m=json.load(open(sys.argv[2]))['default'];out={}
for f,v in m.items():
 p=E/'regression'/f;h=hashlib.sha256(p.read_bytes()).hexdigest();n=len(list(csv.DictReader(p.open())))
 assert h==v['sha256'] and n==v['rows'],f
 out[f]={'sha256':h,'rows':n,'byte_identical':True}
(E/'B11O_REGRESSION.json').write_text(json.dumps(out,indent=2)+'\n')
print('B11O regression PASS')
PY
