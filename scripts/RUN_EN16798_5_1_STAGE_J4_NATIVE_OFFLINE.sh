#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
: "${DOTNET_ROOT:?Set DOTNET_ROOT to .NET 8 SDK 8.0.423 directory}"
export PATH="$DOTNET_ROOT:$PATH"
dotnet restore tests/IVANCALC.Eaw.StageJ4.UnifiedVentilation.Tests --ignore-failed-sources
dotnet run --project tests/IVANCALC.Eaw.StageJ4.UnifiedVentilation.Tests -c Release --no-restore
dotnet restore tests/IVANCALC.Eaw.StageJ3.AtomicEnergyPosting.Tests --ignore-failed-sources
dotnet run --project tests/IVANCALC.Eaw.StageJ3.AtomicEnergyPosting.Tests -c Release --no-restore
dotnet restore src/IVANCALC.Eaw.Grasshopper -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true --ignore-failed-sources
dotnet build src/IVANCALC.Eaw.Grasshopper -c Release --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
dotnet restore tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests --ignore-failed-sources
MONOLITH="$PWD/src/IVANCALC.Eaw.Grasshopper/bin/linux/amd64/Release/net8.0/IVANCALC.Eaw.Grasshopper.dll"
dotnet run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests -c Release -p:UseGrasshopperStubs=true --no-restore -- --cold-load "$MONOLITH"
