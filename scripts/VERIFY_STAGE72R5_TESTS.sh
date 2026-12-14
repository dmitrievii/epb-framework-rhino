#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
: "${DOTNET_ROOT:=/mnt/data/dotnet8}"
: "${DOTNET_CLI_HOME:=/mnt/data/.dotnet}"
: "${NUGET_PACKAGES:=/mnt/data/.dotnet/.nuget/packages}"
export DOTNET_ROOT DOTNET_CLI_HOME NUGET_PACKAGES DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
if [[ -x "$DOTNET_ROOT/dotnet" ]]; then d="$DOTNET_ROOT/dotnet"; else d="$(command -v dotnet)"; fi
for project in \
 tests/IVANCALC.Eaw.Stage72R5.ElectricalDeviceOwnership.Tests \
 tests/IVANCALC.Eaw.Stage72R4.PhysicalPumpOwnership.Tests \
 tests/IVANCALC.Eaw.Stage72R3.ClausePumpMigration.Tests \
 tests/IVANCALC.Eaw.Stage72R2.EffectiveEquationMigration.Tests \
 tests/IVANCALC.Eaw.Stage72.SharedThermalServices.Tests \
 tests/IVANCALC.Eaw.Stage7.IntegratedPhysicalAudit.Tests \
 tests/IVANCALC.Eaw.EN15316Part3.Physics.Tests \
 tests/IVANCALC.Eaw.H5057H5058.Validation.Tests \
 tests/IVANCALC.Eaw.EN15316Part5Stage6C9.SharedPlant.Tests; do
    echo "RUN $(basename "$project")"
    "$d" restore "$project/$(basename "$project").csproj" --configfile "${EAW_OFFLINE_NUGET_CONFIG:-${root}/scripts/nuget.offline.config}" \
        -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -v:q
    "$d" run --project "$project/$(basename "$project").csproj" -c Release \
        -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false --no-restore --
done
"$d" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release \
 -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -m:1 -nr:false -v:q
"$d" run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj \
 -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -- --cold-load
