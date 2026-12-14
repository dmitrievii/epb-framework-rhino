@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0\.."
where python >nul 2>nul || (echo ERROR: python unavailable & exit /b 2)
where dotnet >nul 2>nul || (echo ERROR: dotnet unavailable & exit /b 2)

echo === Phase 7.19 source/static gate ===
python scripts\phase7_19_source_static_gate.py || exit /b 1
python scripts\phase7_epb_foundation_static_gate.py || exit /b 1
python scripts\phase7_9_iso52016_source_static_gate.py || exit /b 1
python scripts\phase7_10_thermal_balance_contract_gate.py || exit /b 1

echo === Frozen ISO 52016-3 reference replay ===
pushd src\EPB\Standards\ISO\ISO_52016_3\python_reference\standard_package
python -m pytest -q || (popd & exit /b 1)
popd

echo === Frozen ISO 52016-1 reference replay ===
pushd src\EPB\Standards\ISO\ISO_52016_1\python_reference\standard_package
python -m pytest -q || (popd & exit /b 1)
popd

python scripts\static_b8110_6_2_fixture_audit.py || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52016Part3.Tests\IVANCALC.Epb.Iso52016Part3.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52016Part3.Phase718.Tests\IVANCALC.Epb.Iso52016Part3.Phase718.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52016Part3.Phase719.Tests\IVANCALC.Epb.Iso52016Part3.Phase719.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52016.Tests\IVANCALC.Epb.Iso52016.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52022.Tests\IVANCALC.Epb.Iso52022.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests\IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests\IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase719.Avf.Tests\IVANCALC.Eaw.Grasshopper.Phase719.Avf.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1

REM Real Rhino 8 production build/cold-load continues through the established BUILD_GHA.bat chain.
call BUILD_GHA.bat || exit /b 1

echo PASS: Phase 7.19 Windows gate
exit /b 0
