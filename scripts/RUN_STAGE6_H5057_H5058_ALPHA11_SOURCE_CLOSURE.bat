@echo off
setlocal EnableExtensions
chcp 65001 >nul
cd /d "%~dp0.."

echo ============================================================
echo IVANCALC EAW v0.6.0-alpha.11 - H5057/H5058 source closure
echo ============================================================

where dotnet >nul 2>nul
if errorlevel 1 (
  echo ERROR: .NET SDK was not found on PATH.
  echo Install/use the repository-pinned .NET 8 SDK before running this gate.
  exit /b 10
)

call build.bat
if errorlevel 1 exit /b 1

echo.
echo [compiled] H5057/H5058 source-table and equation controls...
dotnet run --project tests\IVANCALC.Eaw.H5057H5058.Validation.Tests\IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 1

echo.
echo [compiled] H5050 six-scenario regression...
dotnet run --project tests\IVANCALC.Eaw.H5050.Validation.Tests\IVANCALC.Eaw.H5050.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 1

echo.
echo [compiled] Existing H5056 regression...
dotnet run --project tests\IVANCALC.Eaw.H5056.Validation.Tests\IVANCALC.Eaw.H5056.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 1

echo.
echo [static/oracle] Alpha.11 H5057/H5058 source closure audit...
python scripts\static_h5057_h5058_alpha11_source_closure.py
if errorlevel 1 exit /b 1

python scripts\static_source_compile_preflight.py
if errorlevel 1 exit /b 1

python scripts\static_alpha11_release_audit.py
if errorlevel 1 exit /b 1

echo.
echo SOURCE-CLOSURE RUNNER PASS.
echo NOTE: H5057-2/H5058-2 4/4 numerical acceptance remains false while official target tables are missing.
exit /b 0
