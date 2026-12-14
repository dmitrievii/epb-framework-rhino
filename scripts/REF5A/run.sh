#!/usr/bin/env bash
# Run from any location with .NET 8 and python3 available. Output directory must be new.
set -euo pipefail
root=$(cd "$(dirname "$0")/../.." && pwd)
prior=$(realpath "$1")
out=$(realpath -m "$2")
if [[ -e "$out" ]]; then echo "Output directory already exists" >&2; exit 1; fi
mkdir -p "$out/census" "$out/evidence"
cd "$root"
build(){ dotnet build "$1" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config"; }
assembly(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
build "$p" >"$out/evidence/census-build.log" 2>&1
D=$(assembly "$p")
common=(E5D5B3_MODE=b7d-cross-pre2025-full-runtime E5D5B7E_EXACT_FIXTURE_NAT=1 E5D5B7H_SHARED_PUMP=extension E5D5B7I_MODE=reference E5D5B8A_MODE=b8d E5D5B5_TRACE=1 E5D5B9_MODE=b9a-stop-01-ledger)
run(){ local n=$1 rc=0; shift; env "$@" dotnet "$D" "$root" "$out/census/$n" >"$out/census/$n.log" 2>&1 || rc=$?; echo "$rc" >"$out/census/$n.exit"; [[ $rc == 2 ]]; }
run consolidated "${common[@]}" E5D5B12D_MODE=consolidated
run conventional "${common[@]}" E5D5B12E_REFERENCE=conventional
run printed E5D5B12F_MODE=printed
run hp-default-rating E5D5B12E_REFERENCE=hp-default-rating
python3 scripts/REF5A/audit.py "$prior" "$out/census" "$out/evidence"
p=tests/IVANCALC.Eaw.REF5A.Dhw.Tests
build "$p" >"$out/evidence/test-build.log" 2>&1
D=$(assembly "$p")
dotnet "$D" "$root" >"$out/evidence/after.csv" 2>"$out/evidence/after.log"
dotnet "$D" "$root" "$out/evidence/saved_dhw_months.csv" >"$out/evidence/cache-compiled.log" 2>&1
p=tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation
build "$p" >"$out/evidence/h5050-build.log" 2>&1
D=$(assembly "$p"); rc=0
dotnet "$D" "$root" "$out/census/h5050" >"$out/evidence/h5050.log" 2>&1 || rc=$?
echo "$rc" >"$out/evidence/h5050.exit"; [[ $rc == 1 ]]
