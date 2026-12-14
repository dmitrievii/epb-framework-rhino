@echo off
setlocal EnableExtensions
set "ROOT=%~dp0.."
cd /d "%ROOT%"
where dotnet >nul 2>nul || (echo ERROR: .NET SDK not found.& exit /b 2)

echo Phase 7.8 EN 16798-1 M1-6 indoor conditions gate

python scripts\phase7_epb_foundation_static_gate.py || exit /b 1
python scripts\phase7_8_source_static_gate.py || exit /b 1

dotnet run --project tests\IVANCALC.Epb.En16798.Tests\IVANCALC.Epb.En16798.Tests.csproj -c Release || exit /b 1

dotnet run --project tests\IVANCALC.Epb.Iso52010.Tests\IVANCALC.Epb.Iso52010.Tests.csproj -c Release || exit /b 1

dotnet run --project tests\IVANCALC.Epb.Iso52022.Tests\IVANCALC.Epb.Iso52022.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso13786.Tests\IVANCALC.Epb.Iso13786.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso14683.Tests\IVANCALC.Epb.Iso14683.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso13370.Tests\IVANCALC.Epb.Iso13370.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso10077.Tests\IVANCALC.Epb.Iso10077.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso6946.Tests\IVANCALC.Epb.Iso6946.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Foundation.Tests\IVANCALC.Epb.Foundation.Tests.csproj -c Release || exit /b 1

dotnet build src\IVANCALC.Eaw.Grasshopper\IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet build src\IVANCALC.Eaw.Grasshopper\IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true || exit /b 1

dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Runtime.Tests\IVANCALC.Eaw.Grasshopper.Runtime.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase42.Tests\IVANCALC.Eaw.Grasshopper.Phase42.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase63.ZoneAnalytics.Tests\IVANCALC.Eaw.Grasshopper.Phase63.ZoneAnalytics.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase65.IntegrationRepair.Tests\IVANCALC.Eaw.Grasshopper.Phase65.IntegrationRepair.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.BuildingCreator.Phase612.AnalyticalDomains.Tests\IVANCALC.Eaw.BuildingCreator.Phase612.AnalyticalDomains.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.BuildingCreator.Phase613.FreeformRuntime.Tests\IVANCALC.Eaw.BuildingCreator.Phase613.FreeformRuntime.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.BuildingCreator.Phase73.GroundContact.Contracts.Tests\IVANCALC.Eaw.BuildingCreator.Phase73.GroundContact.Contracts.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.BuildingCreator.Phase74.AnalyticalJunction.Contracts.Tests\IVANCALC.Eaw.BuildingCreator.Phase74.AnalyticalJunction.Contracts.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase74.ThermalBridge.Tests\IVANCALC.Eaw.Grasshopper.Phase74.ThermalBridge.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase75.DynamicConstruction.Tests\IVANCALC.Eaw.Grasshopper.Phase75.DynamicConstruction.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase76.SolarDaylight.Tests\IVANCALC.Eaw.Grasshopper.Phase76.SolarDaylight.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests\IVANCALC.Eaw.Grasshopper.Phase77.ExternalClimate.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests\IVANCALC.Eaw.Grasshopper.Phase78.IndoorConditions.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1

dotnet run --project tests\IVANCALC.Eaw.B8110.Transmission.Tests\IVANCALC.Eaw.B8110.Transmission.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests.csproj -c Release -- "%ROOT%" || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.H5057H5058.Validation.Tests\IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.H5056.BaseChain.Tests\IVANCALC.Eaw.H5056.BaseChain.Tests.csproj -c Release || exit /b 1
dotnet run --project tools\IVANCALC.Eaw.H5056.Phase510FinalRecertification\IVANCALC.Eaw.H5056.Phase510FinalRecertification.csproj -c Release -- "%ROOT%" || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.H5050.Validation.Tests\IVANCALC.Eaw.H5050.Validation.Tests.csproj -c Release || exit /b 1

echo PHASE 7.8 SOURCE/CORE GATE PASS

echo.
echo Running real Rhino/Grasshopper distribution gate...
call scripts\BUILD_GHA.bat || exit /b 1

echo PHASE 7.8 WINDOWS + RHINO/GRASSHOPPER GATE PASS
exit /b 0
