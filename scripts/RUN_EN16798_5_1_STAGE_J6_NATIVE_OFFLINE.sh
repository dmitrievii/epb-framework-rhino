#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
: "${DOTNET_ROOT:?Set DOTNET_ROOT to .NET 8 SDK root}"
export PATH="$DOTNET_ROOT:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
for p in \
    IVANCALC.Eaw.StageJ6.Conditioning.Tests \
    IVANCALC.Eaw.StageJ6.Latent.Tests \
    IVANCALC.Eaw.StageJ5.GeneratorCoupling.Tests \
    IVANCALC.Eaw.StageJ4.UnifiedVentilation.Tests \
    IVANCALC.Eaw.StageJ3.AtomicEnergyPosting.Tests \
    IVANCALC.Eaw.En16798Part51.StageJ.Tests; do
    dotnet restore "tests/$p" --ignore-failed-sources -v q
    dotnet run --project "tests/$p" -c Release --no-restore -v q
done
dotnet restore src/IVANCALC.Eaw.Grasshopper -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true --ignore-failed-sources -v q
dotnet build src/IVANCALC.Eaw.Grasshopper -c Release --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -v q
dotnet restore tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests --ignore-failed-sources -v q
dotnet build tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests -c Release --no-restore -p:UseGrasshopperStubs=true -p:BuildProjectReferences=false -v q
mono="$(find src/IVANCALC.Eaw.Grasshopper/bin -path '*/Release/net8.0/IVANCALC.Eaw.Grasshopper.dll' | head -1)"
runner="$(find tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/bin -path '*/Release/net8.0/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.dll' | head -1)"
test -n "$mono" && test -n "$runner"
dotnet "$runner" --cold-load "$PWD/$mono"
