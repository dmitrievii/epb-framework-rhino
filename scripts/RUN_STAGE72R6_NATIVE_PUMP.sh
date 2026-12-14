#!/usr/bin/env bash
set -euo pipefail
r="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$r"
: "${DOTNET_ROOT:=/mnt/data/dotnet8}"
d="${DOTNET_ROOT}/dotnet"
if [[ ! -x "$d" ]]; then d=dotnet; fi
"$d" run --project tests/IVANCALC.Eaw.Stage72R6.NativePumpSource.Tests/IVANCALC.Eaw.Stage72R6.NativePumpSource.Tests.csproj -c Release
"$d" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false
"$d" run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -- --cold-load
