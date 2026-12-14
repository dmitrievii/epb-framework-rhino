#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
D="${DOTNET_ROOT:-/mnt/data/dotnet8}/dotnet"
[[ -x "$D" ]] || { echo 'HOLD: .NET SDK 8 missing'; exit 42; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
nuget="$ROOT/scripts/nuget.offline.config"
proj=tests/IVANCALC.Eaw.En16798Part51.StageJ.Tests/IVANCALC.Eaw.En16798Part51.StageJ.Tests.csproj
"$D" restore "$proj" --configfile "$nuget" -p:NuGetAudit=false -m:1 -nr:false -v:q
"$D" run --project "$proj" --no-restore -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
stub=tools/IVANCALC.Eaw.Grasshopper.ApiStubs/IVANCALC.Eaw.Grasshopper.ApiStubs.csproj
"$D" restore "$stub" --configfile "$nuget" -p:NuGetAudit=false -m:1 -nr:false -v:q
"$D" build "$stub" --no-restore -p:UseSharedCompilation=false -m:1 -nr:false -v:q
mono=src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj
"$D" restore "$mono" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -m:1 -nr:false -v:q
"$D" build "$mono" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:BuildProjectReferences=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
cold=tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj
"$D" restore "$cold" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -m:1 -nr:false -v:q
"$D" build "$cold" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:BuildProjectReferences=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
runner="$(find tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/bin -path '*/net8.0/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.dll' | head -1)"
[[ -n "$runner" ]] || { echo 'HOLD: cold load test runner not built'; exit 43; }
"$D" "$runner" --cold-load
echo 'STAGE_J2R1_NATIVE_PHYSICS_AND_LINUX_MONOLITH_PASS; NATIONAL_H5057_H5050_AND_WINDOWS_RHINO_HOLD'
