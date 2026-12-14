#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DOTNET_ROOT=/mnt/data/dotnet8_423
export DOTNET_ROOT PATH="$DOTNET_ROOT:$PATH" DOTNET_CLI_HOME=/mnt/data/.dotnet_cli DOTNET_CLI_TELEMETRY_OPTOUT=1
cd "$ROOT"
run(){ local label="$1"; local proj="$2"; echo "=== $label ==="; dotnet run --no-build --project "$proj" -c Release -p:UseGrasshopperStubs=true; }

echo '=== Phase 7.22 BC static ==='
python3 tests/phase613_buildingcreator_static_gate.py
run 'BuildingCreator freeform runtime' tests/IVANCALC.Eaw.BuildingCreator.Phase613.FreeformRuntime.Tests/IVANCALC.Eaw.BuildingCreator.Phase613.FreeformRuntime.Tests.csproj
run 'Grasshopper contract validation' tests/IVANCALC.Eaw.Grasshopper.Contracts.Tests/IVANCALC.Eaw.Grasshopper.Contracts.Tests.csproj
run 'Phase 6.2 public contract' tests/IVANCALC.Eaw.Grasshopper.Phase62.PublicContract.Tests/IVANCALC.Eaw.Grasshopper.Phase62.PublicContract.Tests.csproj
run 'Phase 4.4 calculation/results' tests/IVANCALC.Eaw.Grasshopper.Phase44.Tests/IVANCALC.Eaw.Grasshopper.Phase44.Tests.csproj
run 'Phase 4.6 system presets' tests/IVANCALC.Eaw.Grasshopper.Phase46.Tests/IVANCALC.Eaw.Grasshopper.Phase46.Tests.csproj
run 'Phase 6.3 zone/P0 semantics' tests/IVANCALC.Eaw.Grasshopper.Phase63.ZoneAnalytics.Tests/IVANCALC.Eaw.Grasshopper.Phase63.ZoneAnalytics.Tests.csproj
run 'Phase 6.4 viewer' tests/IVANCALC.Eaw.Grasshopper.Phase64.Energy3DViewer.Tests/IVANCALC.Eaw.Grasshopper.Phase64.Energy3DViewer.Tests.csproj
run 'Phase 6.5 integration repair' tests/IVANCALC.Eaw.Grasshopper.Phase65.IntegrationRepair.Tests/IVANCALC.Eaw.Grasshopper.Phase65.IntegrationRepair.Tests.csproj
run 'Phase 6.7 PV' tests/IVANCALC.Eaw.Grasshopper.Phase67.PvWorkflow.Tests/IVANCALC.Eaw.Grasshopper.Phase67.PvWorkflow.Tests.csproj
run 'Phase 7.4 thermal bridge' tests/IVANCALC.Eaw.Grasshopper.Phase74.ThermalBridge.Tests/IVANCALC.Eaw.Grasshopper.Phase74.ThermalBridge.Tests.csproj
run 'Phase 7.5 dynamic construction' tests/IVANCALC.Eaw.Grasshopper.Phase75.DynamicConstruction.Tests/IVANCALC.Eaw.Grasshopper.Phase75.DynamicConstruction.Tests.csproj
run 'Phase 7.6 solar/daylight' tests/IVANCALC.Eaw.Grasshopper.Phase76.SolarDaylight.Tests/IVANCALC.Eaw.Grasshopper.Phase76.SolarDaylight.Tests.csproj
run 'Phase 7.7 external climate' tests/IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests/IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests.csproj
run 'Phase 7.8 indoor conditions' tests/IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests/IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests.csproj
run 'ISO 13370 ground' tests/IVANCALC.Epb.Iso13370.Tests/IVANCALC.Epb.Iso13370.Tests.csproj
run 'H5050 validation' tests/IVANCALC.Eaw.H5050.Validation.Tests/IVANCALC.Eaw.H5050.Validation.Tests.csproj
run 'H5056 validation' tests/IVANCALC.Eaw.H5056.Validation.Tests/IVANCALC.Eaw.H5056.Validation.Tests.csproj
run 'H5057/H5058 validation' tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj
run 'H5059 validation' tests/IVANCALC.Eaw.H5059.Validation.Tests/IVANCALC.Eaw.H5059.Validation.Tests.csproj
run 'Phase 7.22 Standard EAW / mixed-use' tests/IVANCALC.Eaw.Grasshopper.Phase722.StandardEaw.Tests/IVANCALC.Eaw.Grasshopper.Phase722.StandardEaw.Tests.csproj
run 'Phase 7.22 construction ownership' tests/IVANCALC.Eaw.BuildingIntegration.Phase722.ConstructionOwnership.Tests/IVANCALC.Eaw.BuildingIntegration.Phase722.ConstructionOwnership.Tests.csproj
run 'ISO 52016' tests/IVANCALC.Epb.Iso52016.Tests/IVANCALC.Epb.Iso52016.Tests.csproj
run 'Phase 7.22 resolved model/materializer/Annex-D' tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests.csproj
run 'Phase 7.22 Results/Reader/Charts/Viewer' tests/IVANCALC.Eaw.Grasshopper.Phase722.ResultsViewer.Tests/IVANCALC.Eaw.Grasshopper.Phase722.ResultsViewer.Tests.csproj
run 'Hourly Full workflow' tests/IVANCALC.Eaw.Grasshopper.Phase721.HourlyFullWorkflow.Tests/IVANCALC.Eaw.Grasshopper.Phase721.HourlyFullWorkflow.Tests.csproj
run 'Part3 Phase7.16' tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests.csproj
run 'Part3 Phase7.18' tests/IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests/IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests.csproj
run 'Part3 Phase7.19' tests/IVANCALC.Eaw.Grasshopper.Phase719.Avf.Tests/IVANCALC.Eaw.Grasshopper.Phase719.Avf.Tests.csproj
run 'Part3 Phase7.20' tests/IVANCALC.Eaw.Grasshopper.Phase720.ProductAutomation.Tests/IVANCALC.Eaw.Grasshopper.Phase720.ProductAutomation.Tests.csproj
run 'ISO 52016-3 core' tests/IVANCALC.Epb.Iso52016Part3.Tests/IVANCALC.Epb.Iso52016Part3.Tests.csproj

echo '=== Monolithic strict-stub build ==='
dotnet build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -m:1 -p:MonolithicGhaBuild=true --nologo
echo '=== Monolithic actual-component cold-load ==='
dotnet run --no-build --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj -c Release -p:UseGrasshopperStubs=true -- --cold-load

echo 'PHASE 7.22 CUMULATIVE UMBRELLA PASS'
