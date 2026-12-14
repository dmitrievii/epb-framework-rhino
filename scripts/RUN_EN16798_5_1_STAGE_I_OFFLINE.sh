#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
DOTNET="${DOTNET_ROOT:-/mnt/data/dotnet8}/dotnet"
[[ -x "$DOTNET" ]] || { echo 'HOLD: .NET 8 SDK not available; supply SDK' >&2; exit 42; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
nuget="$root/scripts/nuget.offline.config"
run_test(){
 local project="tests/$1/$1.csproj"
 "$DOTNET" restore "$project" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -m:1 -nr:false -v:q
 "$DOTNET" run --project "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
}
run_test IVANCALC.Eaw.En16798Part51.StageI.Tests
run_test IVANCALC.Eaw.En16798Part51.StageH.Tests
run_test IVANCALC.Eaw.En16798Part51.StageG.Tests
run_test IVANCALC.Eaw.En16798Part51.StageF.Tests
run_test IVANCALC.Eaw.En16798Part51.StageE.Tests
run_test IVANCALC.Eaw.En16798Part7.StageC.Coupling.Tests
run_test IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests
# Stage D independent Python/C# parity is deliberately a separate optional
# long-running job: execute its own project without conflating timeouts with PASS.
# Build the self-contained API stub first: without this, a clean offline
# BuildProjectReferences=false monolithic compile reports CS0006.
project=tools/IVANCALC.Eaw.Grasshopper.ApiStubs/IVANCALC.Eaw.Grasshopper.ApiStubs.csproj
"$DOTNET" restore "$project" --configfile "$nuget" -p:NuGetAudit=false -m:1 -nr:false -v:q
"$DOTNET" build "$project" --no-restore -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
project=src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj
"$DOTNET" restore "$project" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -m:1 -nr:false -v:q
"$DOTNET" build "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -p:UseSharedCompilation=false -p:BuildProjectReferences=false -m:1 -nr:false -v:q
project=tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj
"$DOTNET" restore "$project" --configfile "$nuget" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -m:1 -nr:false -v:q
"$DOTNET" build "$project" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:NuGetAudit=false -p:UseSharedCompilation=false -p:BuildProjectReferences=false -m:1 -nr:false -v:q
runner="$(find tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/bin -path '*/net8.0/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.dll' | head -1)"
[[ -n "$runner" ]] || { echo 'HOLD: monolithic cold load runner absent' >&2; exit 43; }
"$DOTNET" "$runner" --cold-load
