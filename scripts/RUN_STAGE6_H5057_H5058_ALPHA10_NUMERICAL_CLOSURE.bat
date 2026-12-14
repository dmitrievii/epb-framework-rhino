@echo off
setlocal EnableExtensions
chcp 65001 >nul
cd /d "%~dp0.."

echo ============================================================
echo IVANCALC EAW v0.6.0-alpha.10 - H5057/H5058 closure candidate
echo ============================================================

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
echo [static/oracle] Alpha.10 normative-data and published-vector audit...
python scripts\static_alpha10_h5057_h5058_normative_numeric_closure.py
if errorlevel 1 exit /b 1

python scripts\static_source_compile_preflight.py
if errorlevel 1 exit /b 1

echo.
echo IMPORTANT: this runner does not promote H5057-2/H5058-2 to 4/4 until the missing official target tables are transcribed and a full production monthly runner is added.
exit /b 0
