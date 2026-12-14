@echo off
setlocal EnableExtensions
chcp 65001 >nul
cd /d "%~dp0.."

echo ============================================================
echo IVANCALC EAW v0.6.0-alpha.9 - H5057/H5058/NWG upstream gate
echo ============================================================

call build.bat
if errorlevel 1 exit /b 1

echo.
echo [compiled] H5057/H5058 equation and acceptance tests...
dotnet run --project tests\IVANCALC.Eaw.H5057H5058.Validation.Tests\IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 1

echo.
echo [compiled] H5050 alpha.9 six-scenario/source-separation tests...
dotnet run --project tests\IVANCALC.Eaw.H5050.Validation.Tests\IVANCALC.Eaw.H5050.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 1

echo.
echo [compiled] Existing H5056 validation runner...
dotnet run --project tests\IVANCALC.Eaw.H5056.Validation.Tests\IVANCALC.Eaw.H5056.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 1

echo.
echo [static] Alpha.9 integration audit...
python scripts\static_alpha9_h5057_h5058_upstream_closure.py
if errorlevel 1 exit /b 1

echo.
echo Alpha.9 compiled/static validation completed.
echo H5057-2, H5058-2 and H5050-2 numerical acceptance is NOT promoted unless independent target corpora are complete.
exit /b 0
