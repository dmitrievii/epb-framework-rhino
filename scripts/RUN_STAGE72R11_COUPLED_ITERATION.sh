#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
d="${DOTNET_ROOT:-/mnt/data/dotnet8}/dotnet"
if [[ ! -x "$d" ]]; then d=dotnet; fi
"$d" run --project tests/IVANCALC.Eaw.Stage72R11.NativeCoupledIteration.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
"$d" run --project tests/IVANCALC.Eaw.Stage72R10.PostPumpIsoFeedback.Tests -c Release
"$d" run --project tests/IVANCALC.Eaw.Stage72R10.LiveIsoExecution.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
"$d" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -m:1
"$d" run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -- --cold-load
