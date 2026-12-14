@echo off
setlocal EnableExtensions
cd /d "%~dp0.."
where python.exe >nul 2>nul || (echo ERROR: python.exe not found & exit /b 2)
where dotnet.exe >nul 2>nul || (echo ERROR: dotnet.exe not found & exit /b 2)

echo === Phase 7.18 source/static gate ===
python scripts\phase7_18_source_static_gate.py || exit /b 1

echo === Frozen ISO 52016-3 2023-base reference replay ===
pushd src\EPB\Standards\ISO\ISO_52016_3\python_reference\standard_package
python -m pytest -q || (popd & exit /b 1)
popd

echo === Frozen ISO 52016-1 reference replay ===
pushd src\EPB\Standards\ISO\ISO_52016_1\python_reference\standard_package
python -m pytest -q || (popd & exit /b 1)
popd

echo === B 8110-6-2 fixture static integrity ===
python scripts\static_b8110_6_2_fixture_audit.py || exit /b 1

echo === Native ISO 52016-3 Phase 7.17 A1 regression ===
dotnet run --project tests\IVANCALC.Epb.Iso52016Part3.Tests\IVANCALC.Epb.Iso52016Part3.Tests.csproj -c Release || exit /b 1

echo === Native ISO 52016-3 Phase 7.18 detailed multi-node ===
dotnet run --project tests\IVANCALC.Epb.Iso52016Part3.Phase718.Tests\IVANCALC.Epb.Iso52016Part3.Phase718.Tests.csproj -c Release || exit /b 1

echo === Native ISO 52016-1 ===
dotnet run --project tests\IVANCALC.Epb.Iso52016.Tests\IVANCALC.Epb.Iso52016.Tests.csproj -c Release || exit /b 1

echo === Grasshopper Phase 7.16 adaptive regression ===
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests\IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1

echo === Grasshopper Phase 7.18 detailed adaptive authoring ===
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests\IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1

echo === Compiled B 8110-6-2 fixture replay ===
dotnet run --project tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests.csproj -c Release || exit /b 1

echo === Real Rhino 8 / Grasshopper monolithic build + cold-load chain ===
set "IVANCALC_BUILD_LAUNCHER=1"
call scripts\BUILD_GHA.bat || exit /b 1

echo PASS: Phase 7.18 Windows source/native/Rhino build gate
exit /b 0
