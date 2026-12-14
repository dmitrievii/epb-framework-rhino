#!/usr/bin/env bash
set -euo pipefail
DOTNET=${DOTNET:-dotnet}
cd "$(dirname "${BASH_SOURCE[0]}")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
for t in \
  IVANCALC.Eaw.WP21R1.LiveEnergyOwnership.Tests \
  IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests \
  IVANCALC.Eaw.StageJ4.UnifiedVentilation.Tests \
  IVANCALC.Eaw.EN15316Part4.Stage6B4.NativeHeatPump.Tests \
  IVANCALC.Eaw.EN15316Part4.Stage6A4.NativePosting.Tests \
  IVANCALC.Eaw.WP05R7.StageCFullYear.Tests; do
    "$DOTNET" run --project "tests/$t/$t.csproj" -p:UseGrasshopperStubs=true -p:UseSharedCompilation=false -maxcpucount:1 -nodeReuse:false
  done
