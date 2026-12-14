#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}"); mkdir -p "$W/runs"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
P=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; G=tools/IVANCALC.Eaw.Grasshopper.REF7E.Validation; C=tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation; T=tests/IVANCALC.Eaw.H5056.REF6AAuthority.Tests; H=tests/IVANCALC.Eaw.Grasshopper.REF7F.Tests; S=tests/IVANCALC.Eaw.EN15316Part43Stage6C4.Posting.Tests
build(){ dotnet build "$1" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/$(basename "$1").build.log" 2>&1; }
dll(){ find "$1/bin" -name "$(basename "$1").dll" -print -quit; }
for p in "$G" "$P" "$C" "$T" "$H" "$S"; do build "$p"; done
for p in tests/IVANCALC.Eaw.EN15316Part5Stage6C{7.Tests,8.Atomic.Tests,9.SharedPlant.Tests}; do build "$p"; dotnet "$(dll "$p")" > "$W/$(basename "$p").log" 2>&1; done
dotnet "$(dll "$H")" > "$W/authoring-test.log" 2>&1
dotnet "$(dll "$T")" "$PWD" > "$W/authority.log" 2>&1
dotnet "$(dll "$S")" > "$W/solar-posting.log" 2>&1
run(){ local m=$1 expected=$2;shift 2;local rc=0;mkdir -p "$W/runs/$m"; "$@" > "$W/$m.log" 2>&1 || rc=$?; echo "$rc" > "$W/$m.exit"; test "$rc" = "$expected"; }
run gh 2 dotnet "$(dll "$G")" "$PWD" "$W/runs/gh" --ref7d-unified
run unified 2 dotnet "$(dll "$P")" "$PWD" "$W/runs/unified" --ref7d-unified
run default_final 2 dotnet "$(dll "$P")" "$PWD" "$W/runs/default_final"
run canonical_final 2 dotnet "$(dll "$P")" "$PWD" "$W/runs/canonical_final" --ref6i-canonical-candidate
run census 1 dotnet "$(dll "$C")" "$PWD" "$W/runs/census"
# Run the monolithic CHP graph last; do not interleave with modular builds.
P=tests/IVANCALC.Eaw.EN15316Part44Stage6D3.Coupling.Tests
dotnet build "$P" -c Release -m:3 -nr:false -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:RestoreConfigFile="$PWD/scripts/E5B1_NuGet.config" -p:UseAppHost=false > "$W/chp-build.log" 2>&1
dotnet "$(dll "$P")" > "$W/chp-test.log" 2>&1
