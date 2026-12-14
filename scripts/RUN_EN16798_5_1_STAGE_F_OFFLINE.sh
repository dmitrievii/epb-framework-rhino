#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
export MSBUILDDISABLENODEREUSE=1
command -v dotnet >/dev/null || { echo 'HOLD: required .NET 8 SDK missing'; exit 2; }
nuget="$root/scripts/nuget.offline.config"
run_test () {
  local project="$1";shift
  dotnet restore "$project" --configfile "$nuget" -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false "$@" -v:q
  dotnet run --project "$project" --no-restore -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false "$@" -v:q
}
run_test tests/IVANCALC.Eaw.En16798Part51.StageF.Tests/IVANCALC.Eaw.En16798Part51.StageF.Tests.csproj
run_test tests/IVANCALC.Eaw.En16798Part51.StageE.Tests/IVANCALC.Eaw.En16798Part51.StageE.Tests.csproj
run_test tests/IVANCALC.Eaw.En16798Part7.StageC.Coupling.Tests/IVANCALC.Eaw.En16798Part7.StageC.Coupling.Tests.csproj
run_test tests/IVANCALC.Eaw.En16798Part7.StageD.FullParity.Tests/IVANCALC.Eaw.En16798Part7.StageD.FullParity.Tests.csproj
run_test tests/IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests/IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests.csproj -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
project=src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj
dotnet restore "$project" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -v:q
dotnet build "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -v:q
project=tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj
dotnet restore "$project" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -v:q
dotnet run --project "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -v:q -- --cold-load
