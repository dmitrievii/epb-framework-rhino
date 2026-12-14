#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: NEW_EVIDENCE_DIRECTORY B11N_INPUT_DIRECTORY}")
P=$(realpath "${2:?Input directory from B11N evidence}")
[[ ! -e "$E" ]] || { echo 'Evidence directory must not exist' >&2; exit 1; }
mkdir -p "$E"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
python3 - "$P" "$root/validation/H5056_2_2025/b11n-parent-input-hashes.json" <<'PY'
import json,sys,hashlib,pathlib
P=pathlib.Path(sys.argv[1]); hashes=json.load(open(sys.argv[2]))
for f,h in hashes.items():assert hashlib.sha256((P/f).read_bytes()).hexdigest()==h,f
print('B11N parent input hashes PASS')
PY
cfg="$root/scripts/E5B1_NuGet.config"
d=tools/IVANCALC.Eaw.H5056.B11NDiagnostics
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$d" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/build.log" 2>&1
exe=$(find "$d/bin" -name IVANCALC.Eaw.H5056.B11NDiagnostics.dll -path '*/Release/net8.0/*' -print -quit)
dotnet "$exe" "$P" "$P/ref-8/maximum-reference-trace.json" "$P/ref-12/maximum-reference-trace.json" "$E" | tee "$E/run.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B11N.py "$E" "$P/B11M_CARRIER_INTERVALS.csv" | tee "$E/audit.log"
python3 - "$E" "$P" <<'PY'
import csv,sys,json,pathlib
E,P=map(pathlib.Path,sys.argv[1:]); prev={}
for r in csv.DictReader((P/'B11M_DISPATCH_ANNUAL.csv').open()):
 if r['weight']!='RoundedClassNormalized' or r['heatingClimate']!=r['dhwClimate']:continue
 id='T48-'+('RK' if r['climate']=='reference' else 'SK')+'-'+r['heatingClimate']+'-'+r['owner']+'-'+r['dhwPolicy'];prev[id]=r
checks=0;worst=0
for r in csv.DictReader((E/'B11N_ANNUAL.csv').open()):
 if r['policy']!='JointCalendar' or not r['id'].startswith('T48'):continue
 a=prev.pop(r['id'])
 for x,y in [('electricityH','electricityH'),('electricityW','electricityW'),('runtimeH','hpHeatingRuntime'),('runtimeW','hpDhwRuntime')]:
  e=abs(float(r[x])-float(a[y]));assert e<1e-8,(r['id'],x,e);checks+=1;worst=max(e,worst)
assert not prev
(E/'B11N_PARENT_COMPARISON.json').write_text(json.dumps(dict(checks=checks,maxError=worst),indent=2)+'\n');print('B11M annual dispatch comparison PASS',checks)
PY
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
(E/'B11N_REGRESSION.json').write_text(json.dumps(out,indent=2)+'\n')
print('B11N regression PASS')
PY
