#!/usr/bin/env bash
set -euo pipefail
: "${DOTNET_ROOT:?Set DOTNET_ROOT to .NET 8 SDK directory}"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
cd "$(dirname "$0")/../.."
dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj \
  -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false -m:1
for stage in 6A1.FrozenBoiler 6A2.PhysicalBoiler 6A3.Cycling 6A4.NativePosting \
  6B1.FrozenHeatPump 6B2.HeatPumpNumerics 6B3.BivalentCoupling \
  6B4.NativeHeatPump 6B5.CrossLedger 6B6.SharedTopology; do
  dotnet run -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false \
     --project "tests/IVANCALC.Eaw.EN15316Part4.Stage${stage}.Tests"
done
