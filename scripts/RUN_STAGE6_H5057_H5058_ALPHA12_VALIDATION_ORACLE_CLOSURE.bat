@echo off
setlocal EnableExtensions
chcp 65001 >nul
cd /d "%~dp0.."

echo ============================================================
echo IVANCALC EAW v0.6.0-alpha.12 - H5057/H5058 oracle closure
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
echo [compiled] H5057/H5058 validation controls...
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
echo [static/oracle] Alpha.12 H5057/H5058 validation-oracle closure audit...
python scripts\static_h5057_h5058_alpha12_validation_oracle_closure.py
if errorlevel 1 exit /b 1

python scripts\static_source_compile_preflight.py
if errorlevel 1 exit /b 1

python scripts\static_alpha12_release_audit.py
if errorlevel 1 exit /b 1

echo.
echo ALPHA.12 ORACLE-CLOSURE RUNNER PASS.
echo NOTE: numerical 4/4 acceptance is a compiled-result claim and must be set only from this runner's actual calculated-vs-oracle comparison.
exit /b 0
