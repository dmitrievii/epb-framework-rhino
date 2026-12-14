#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; sources="$(realpath "${2:?normative PDF directory}")"; parent="$(realpath "${3:?B7I canonical reference evidence directory}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1
ulimit -c 0
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
# Exit 2 is expected: candidate numerical matches do not grant statutory admission.
run(){ local m="$1" rc=0; if [[ "$m" == default ]]; then E5D5B3_MODE=default E5D5B7H_SHARED_PUMP=off E5D5B7I_MODE=off E5D5B7E_EXACT_FIXTURE_NAT=0 E5D5B5_TRACE=1 E5D5B8A_MODE=off dotnet "$dll" "$root" "$ev/$m" >"$ev/$m.log" 2>&1 || rc=$?; else E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE="$m" E5D5B5_TRACE=1 dotnet "$dll" "$root" "$ev/$m" >"$ev/$m.log" 2>&1 || rc=$?; fi; echo "$rc" >"$ev/$m.exit"; [[ "$rc" == 2 ]]; }
# Guard fails before producing any receipts in normal/default mode.
rc=0; E5D5B3_MODE=default E5D5B7H_SHARED_PUMP=off E5D5B7I_MODE=off E5D5B7E_EXACT_FIXTURE_NAT=0 E5D5B8A_MODE=full dotnet "$dll" "$root" "$ev/forbidden" >"$ev/guard-rejected.log" 2>&1 || rc=$?
echo "$rc" >"$ev/guard-rejected.exit"; [[ "$rc" != 0 && ! -d "$ev/forbidden" ]]; grep -q 'B8A requires' "$ev/guard-rejected.log"
run audit & a=$!; run fraction & b=$!; run full & c=$!; run default & d=$!; wait "$a"; wait "$b"; wait "$c"; wait "$d"
run off
# Census JSON has a volatile generatedUtc field; compare all other content.
python3 - "$parent" "$ev" <<'PYCOMPARE'
import json,sys
from pathlib import Path
p,e=map(Path,sys.argv[1:]); count=0
for a,b in [(p,e/'off'),(p.parent/'default',e/'default')]:
    for f in sorted(a.iterdir()):
        if not f.is_file(): continue
        g=b/f.name
        if f.name=='H5056_2_FINAL_RECERTIFICATION_113.json':
            x,y=map(lambda z:json.loads(z.read_text()),(f,g));x.pop('generatedUtc');y.pop('generatedUtc');assert x==y,f
        else: assert f.read_bytes()==g.read_bytes(),f;count+=1
print(f'Parent regression: {count} byte-identical receipts; two census JSON equal excluding generatedUtc')
PYCOMPARE
p=tests/IVANCALC.Eaw.H5056.E5D5B7I.Tests
dotnet build "$p" -c Release -m:2 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$ev/guard-build.log" 2>&1
dotnet "$(find "$p/bin" -name IVANCALC.Eaw.H5056.E5D5B7I.Tests.dll -path '*/Release/net8.0/*' -print -quit)" | tee "$ev/guard.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B8A.py "$ev" "$sources" "$parent" | tee "$ev/independent_audit.log"
