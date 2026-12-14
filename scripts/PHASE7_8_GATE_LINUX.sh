#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

if [[ -n "${DOTNET:-}" && -x "${DOTNET}" ]]; then
  DOTNET_BIN="$DOTNET"
elif command -v dotnet >/dev/null 2>&1; then
  DOTNET_BIN="$(command -v dotnet)"
elif [[ -x /home/oai/share/dotnet-sdk-8.0.423/dotnet ]]; then
  DOTNET_BIN=/home/oai/share/dotnet-sdk-8.0.423/dotnet
else
  echo "ERROR: .NET SDK not found." >&2
  exit 2
fi

echo "Phase 7.8 gate | $($DOTNET_BIN --version) | $ROOT"
echo "=== Phase 7 cumulative topology/static gate ==="
python scripts/phase7_epb_foundation_static_gate.py
python scripts/phase7_8_source_static_gate.py
run() {
  local label="$1" project="$2"; shift 2
  echo "=== $label ==="
  "$DOTNET_BIN" run --project "$project" -c Release "$@"
}

run "EN 16798-1 indoor conditions M1-6" tests/IVANCALC.Epb.En16798.Tests/IVANCALC.Epb.En16798.Tests.csproj
run "EN ISO 52010-1 external climate M1-13" tests/IVANCALC.Epb.Iso52010.Tests/IVANCALC.Epb.Iso52010.Tests.csproj
run "EN ISO 52022-1/-3 solar/daylight M2-8" tests/IVANCALC.Epb.Iso52022.Tests/IVANCALC.Epb.Iso52022.Tests.csproj
run "EN ISO 13786 building dynamics M2-9" tests/IVANCALC.Epb.Iso13786.Tests/IVANCALC.Epb.Iso13786.Tests.csproj
run "EN ISO 14683 thermal bridges M2-5" tests/IVANCALC.Epb.Iso14683.Tests/IVANCALC.Epb.Iso14683.Tests.csproj
run "EN ISO 13370 ground heat transfer M2-5" tests/IVANCALC.Epb.Iso13370.Tests/IVANCALC.Epb.Iso13370.Tests.csproj
run "EN ISO 10077-1 simplified/default M2-5" tests/IVANCALC.Epb.Iso10077.Tests/IVANCALC.Epb.Iso10077.Tests.csproj
run "EN ISO 6946" tests/IVANCALC.Epb.Iso6946.Tests/IVANCALC.Epb.Iso6946.Tests.csproj
run "Generic EPB foundation" tests/IVANCALC.Epb.Foundation.Tests/IVANCALC.Epb.Foundation.Tests.csproj

"$DOTNET_BIN" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -m:1 -p:UseGrasshopperStubs=true
"$DOTNET_BIN" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -m:1 -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true

run "GH clean runtime / authoring" tests/IVANCALC.Eaw.Grasshopper.Runtime.Tests/IVANCALC.Eaw.Grasshopper.Runtime.Tests.csproj -p:UseGrasshopperStubs=true
run "GH Phase 4.2" tests/IVANCALC.Eaw.Grasshopper.Phase42.Tests/IVANCALC.Eaw.Grasshopper.Phase42.Tests.csproj -p:UseGrasshopperStubs=true
run "GH Phase 6.3" tests/IVANCALC.Eaw.Grasshopper.Phase63.ZoneAnalytics.Tests/IVANCALC.Eaw.Grasshopper.Phase63.ZoneAnalytics.Tests.csproj -p:UseGrasshopperStubs=true
run "GH Phase 6.5" tests/IVANCALC.Eaw.Grasshopper.Phase65.IntegrationRepair.Tests/IVANCALC.Eaw.Grasshopper.Phase65.IntegrationRepair.Tests.csproj -p:UseGrasshopperStubs=true
run "BuildingCreator Phase 6.12" tests/IVANCALC.Eaw.BuildingCreator.Phase612.AnalyticalDomains.Tests/IVANCALC.Eaw.BuildingCreator.Phase612.AnalyticalDomains.Tests.csproj
run "BuildingCreator Phase 6.13" tests/IVANCALC.Eaw.BuildingCreator.Phase613.FreeformRuntime.Tests/IVANCALC.Eaw.BuildingCreator.Phase613.FreeformRuntime.Tests.csproj
run "BuildingCreator Phase 7.3 ground-contact contracts" tests/IVANCALC.Eaw.BuildingCreator.Phase73.GroundContact.Contracts.Tests/IVANCALC.Eaw.BuildingCreator.Phase73.GroundContact.Contracts.Tests.csproj
run "BuildingCreator Phase 7.4 analytical-junction contracts" tests/IVANCALC.Eaw.BuildingCreator.Phase74.AnalyticalJunction.Contracts.Tests/IVANCALC.Eaw.BuildingCreator.Phase74.AnalyticalJunction.Contracts.Tests.csproj
run "Grasshopper Phase 7.4 thermal bridge authoring" tests/IVANCALC.Eaw.Grasshopper.Phase74.ThermalBridge.Tests/IVANCALC.Eaw.Grasshopper.Phase74.ThermalBridge.Tests.csproj -p:UseGrasshopperStubs=true
run "Grasshopper Phase 7.5 dynamic construction" tests/IVANCALC.Eaw.Grasshopper.Phase75.DynamicConstruction.Tests/IVANCALC.Eaw.Grasshopper.Phase75.DynamicConstruction.Tests.csproj -p:UseGrasshopperStubs=true
run "Grasshopper Phase 7.6 solar/daylight authoring" tests/IVANCALC.Eaw.Grasshopper.Phase76.SolarDaylight.Tests/IVANCALC.Eaw.Grasshopper.Phase76.SolarDaylight.Tests.csproj -p:UseGrasshopperStubs=true
run "Grasshopper Phase 7.7 external climate authoring" tests/IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests/IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests.csproj -p:UseGrasshopperStubs=true
run "Grasshopper Phase 7.8 indoor conditions authoring" tests/IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests/IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests.csproj -p:UseGrasshopperStubs=true

run "B8110 transmission" tests/IVANCALC.Eaw.B8110.Transmission.Tests/IVANCALC.Eaw.B8110.Transmission.Tests.csproj
run "B8110 official fixture" tests/IVANCALC.Eaw.B8110.ValidationFixture.Tests/IVANCALC.Eaw.B8110.ValidationFixture.Tests.csproj -- "$ROOT"
run "H5057/H5058 source regression" tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj
run "H5056 base chain" tests/IVANCALC.Eaw.H5056.BaseChain.Tests/IVANCALC.Eaw.H5056.BaseChain.Tests.csproj
run "H5056 Phase 5.10 recertification" tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification/IVANCALC.Eaw.H5056.Phase510FinalRecertification.csproj -- "$ROOT"
run "H5050 validation" tests/IVANCALC.Eaw.H5050.Validation.Tests/IVANCALC.Eaw.H5050.Validation.Tests.csproj

echo "PHASE 7.8 EN 16798-1 M1-6 INDOOR CONDITIONS GATE PASS"
