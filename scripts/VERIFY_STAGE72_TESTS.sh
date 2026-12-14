#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
: "${DOTNET_ROOT:=/mnt/data/dotnet8}"
: "${DOTNET_CLI_HOME:=/mnt/data/.dotnet}"
: "${NUGET_PACKAGES:=/mnt/data/.dotnet/.nuget/packages}"
export DOTNET_ROOT DOTNET_CLI_HOME NUGET_PACKAGES MSBUILDDISABLENODEREUSE=1
D="$DOTNET_ROOT/dotnet"
for p in \
 tests/IVANCALC.Eaw.Stage72.SharedThermalServices.Tests/IVANCALC.Eaw.Stage72.SharedThermalServices.Tests.csproj \
 tests/IVANCALC.Eaw.Stage7.IntegratedPhysicalAudit.Tests/IVANCALC.Eaw.Stage7.IntegratedPhysicalAudit.Tests.csproj \
 tests/IVANCALC.Eaw.Stage71.CrossZoneClosure.Tests/IVANCALC.Eaw.Stage71.CrossZoneClosure.Tests.csproj \
 tests/IVANCALC.Eaw.EN15316Part5Stage6C9.SharedPlant.Tests/IVANCALC.Eaw.EN15316Part5Stage6C9.SharedPlant.Tests.csproj; do
 "$D" restore "$p" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true --ignore-failed-sources -m:1 -nr:false -v:q
 "$D" run --project "$p" -c Release --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -v:q --
done
"$D" restore src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true --ignore-failed-sources -m:1 -nr:false -v:q
"$D" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -m:1 -nr:false -v:q
"$D" run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -- --cold-load
