#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
command -v dotnet >/dev/null || { echo 'HOLD: .NET 8 SDK missing. Supply SDK, do not fabricate PASS.'; exit 2; }
nuget="$root/scripts/nuget.offline.config"
run_test() {
  local p="tests/$1/$1.csproj"
  dotnet restore "$p" --configfile "$nuget" -p:NuGetAudit=false -m:1 -nr:false -v:q
  dotnet run --project "$p" --no-restore -p:NuGetAudit=false -p:UseSharedCompilation=false -v:q
}
run_test IVANCALC.Eaw.En16798Part51.StageG.Tests
run_test IVANCALC.Eaw.En16798Part51.StageF.Tests
run_test IVANCALC.Eaw.En16798Part51.StageE.Tests
run_test IVANCALC.Eaw.En16798Part7.StageC.Coupling.Tests
run_test IVANCALC.Eaw.En16798Part7.StageD.FullParity.Tests
project=src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj
dotnet restore "$project" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -m:1 -nr:false -v:q
dotnet build "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
project=tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj
dotnet restore "$project" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -m:1 -nr:false -v:q
dotnet build "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -p:UseSharedCompilation=false -p:BuildProjectReferences=false -m:1 -nr:false -v:q
runner="$(find tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/bin -path '*/net8.0/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.dll' | head -1)"
test -n "$runner" || { echo 'HOLD: cold-load test assembly missing'; exit 2; }
dotnet "$runner" --cold-load
