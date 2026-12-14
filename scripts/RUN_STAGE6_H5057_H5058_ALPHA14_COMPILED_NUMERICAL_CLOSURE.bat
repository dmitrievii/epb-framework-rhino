@echo off
setlocal EnableExtensions EnableDelayedExpansion
chcp 65001 >nul
cd /d "%~dp0.."

echo ============================================================
echo IVANCALC EAW v0.6.0-alpha.14
echo H 5057-2 4/4 + H 5058-2 4/4 compiled numerical closure
echo ============================================================

where dotnet >nul 2>nul
if errorlevel 1 (
  echo ERROR: .NET SDK was not found on PATH.
  echo This gate cannot be promoted by static/source checks.
  exit /b 10
)

echo.
echo [runtime] dotnet --info
dotnet --info
if errorlevel 1 exit /b 11

call build.bat
if errorlevel 1 exit /b 1

set H5057_H5058_NUMERICAL_CLOSURE=1

echo.
echo [compiled] Running eight-case production-vs-oracle closure harness...
dotnet run --project tests\IVANCALC.Eaw.H5057H5058.Validation.Tests\IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj -c Release
if errorlevel 1 (
  echo.
  echo NUMERICAL CLOSURE FAILED.
  echo Inspect:
  echo   validation\H5057_2_2025\h5057-2-alpha14-production-results.json
  echo   validation\H5058_2_2025\h5058-2-alpha14-production-results.json
  exit /b 20
)

echo.
echo [acceptance] Promoting only from compiled 4/4 + 4/4 evidence...
python scripts\promote_alpha14_compiled_acceptance.py
if errorlevel 1 exit /b 26

echo.
echo [compiled] Existing H5056 regression...
dotnet run --project tests\IVANCALC.Eaw.H5056.Validation.Tests\IVANCALC.Eaw.H5056.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 21

echo.
echo [compiled] H5050 six-scenario regression...
dotnet run --project tests\IVANCALC.Eaw.H5050.Validation.Tests\IVANCALC.Eaw.H5050.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 22

echo.
echo [static] alpha.14 harness and release audits...
python scripts\static_alpha14_compiled_numerical_closure_audit.py
if errorlevel 1 exit /b 23
python scripts\static_source_compile_preflight.py
if errorlevel 1 exit /b 24
python scripts\static_alpha14_release_audit.py
if errorlevel 1 exit /b 25

echo.
echo ============================================================
echo ALPHA.13 COMPILED NUMERICAL CLOSURE PASS
 echo H 5057-2 = 4/4
 echo H 5058-2 = 4/4
 echo ============================================================
exit /b 0
