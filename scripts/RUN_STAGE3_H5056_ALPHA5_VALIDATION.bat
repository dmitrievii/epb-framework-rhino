@echo off
setlocal EnableExtensions
chcp 65001 >nul
cd /d "%~dp0.."

where dotnet.exe >nul 2>nul
if errorlevel 1 (
  echo ERROR: dotnet.exe was not found in PATH.
  exit /b 1
)

echo === IVANCALC EAW v0.6.0-alpha.5 H 5056 normative-closure candidate validation ===
echo.

echo [1/4] Build solution...
dotnet build "IVANCALC.Eaw.sln" -c Release
if errorlevel 1 exit /b 1

echo.
echo [2/4] H 5056 compiled source/oracle regression tests...
dotnet run --project "tests\IVANCALC.Eaw.H5056.Validation.Tests\IVANCALC.Eaw.H5056.Validation.Tests.csproj" -c Release --no-build
if errorlevel 1 exit /b 1

echo.
echo [3/4] H 5059 regression...
dotnet run --project "tests\IVANCALC.Eaw.H5059.Validation.Tests\IVANCALC.Eaw.H5059.Validation.Tests.csproj" -c Release --no-build
if errorlevel 1 exit /b 1

echo.
echo [4/4] B 8110-6-2 regression...
dotnet run --project "tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests.csproj" -c Release --no-build
if errorlevel 1 exit /b 1

echo.
echo COMPILED ALPHA.5 SOURCE/REGRESSION GATES PASS
echo IMPORTANT: This does NOT by itself promote all H 5056-2 full-HEB cases to numerical acceptance.
echo Rhino 8 / Grasshopper loading still has to be checked separately.
exit /b 0
