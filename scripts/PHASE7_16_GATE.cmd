@echo off
setlocal EnableExtensions
cd /d "%~dp0.."

where python.exe >nul 2>nul
if errorlevel 1 (
  echo ERROR: python.exe not found in PATH.
  exit /b 2
)
where dotnet.exe >nul 2>nul
if errorlevel 1 (
  echo ERROR: dotnet.exe not found in PATH.
  exit /b 2
)

echo === Phase 7.16 source/static gate ===
python scripts\phase7_16_source_static_gate.py || exit /b 1

echo === Frozen ISO 52016-3 reference replay ===
pushd src\EPB\Standards\ISO\ISO_52016_3\python_reference\standard_package
python -m pytest -q || (popd & exit /b 1)
popd

echo === Frozen ISO 52016-1 reference replay ===
pushd src\EPB\Standards\ISO\ISO_52016_1\python_reference\standard_package
python -m pytest -q || (popd & exit /b 1)
popd

echo === Native ISO 52016-3 Phase 7.16 ===
dotnet run --project tests\IVANCALC.Epb.Iso52016Part3.Tests\IVANCALC.Epb.Iso52016Part3.Tests.csproj -c Release || exit /b 1

echo === Native ISO 52016-1 ===
dotnet run --project tests\IVANCALC.Epb.Iso52016.Tests\IVANCALC.Epb.Iso52016.Tests.csproj -c Release || exit /b 1

echo === Grasshopper Phase 7.16 adaptive integration, API stubs ===
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests\IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests.csproj -c Release -p:UseGrasshopperStubs=true || exit /b 1

echo === Real Rhino 8 / Grasshopper monolithic build + cold-load chain ===
set "IVANCALC_BUILD_LAUNCHER=1"
call scripts\BUILD_GHA.bat || exit /b 1

echo PASS: Phase 7.16 Windows source/native/Rhino build gate
exit /b 0
