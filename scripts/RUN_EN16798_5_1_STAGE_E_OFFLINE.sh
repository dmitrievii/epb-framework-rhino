#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
command -v dotnet >/dev/null || { echo 'Required: .NET 8 SDK on PATH'; exit 2; }
nuget_tmp=$(mktemp)
trap 'rm -f "$nuget_tmp"' EXIT
printf '%s\n' '<?xml version="1.0"?><configuration><packageSources><clear /></packageSources></configuration>' > "$nuget_tmp"
run_test () {
  local project="$1"; shift
  dotnet restore "$project" --configfile "$nuget_tmp" "$@" -v quiet
  dotnet run --project "$project" --no-restore "$@" -v quiet
}
run_test tests/IVANCALC.Eaw.En16798Part51.StageE.Tests/IVANCALC.Eaw.En16798Part51.StageE.Tests.csproj
run_test tests/IVANCALC.Eaw.En16798Part7.StageC.Coupling.Tests/IVANCALC.Eaw.En16798Part7.StageC.Coupling.Tests.csproj
run_test tests/IVANCALC.Eaw.En16798Part7.StageD.FullParity.Tests/IVANCALC.Eaw.En16798Part7.StageD.FullParity.Tests.csproj
run_test tests/IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests/IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests.csproj -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
project=src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj
dotnet restore "$project" --configfile "$nuget_tmp" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -v quiet
dotnet build "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -v quiet
cold_project=tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj
dotnet restore "$cold_project" --configfile "$nuget_tmp" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -v quiet
dotnet run --project "$cold_project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -v quiet -- --cold-load
