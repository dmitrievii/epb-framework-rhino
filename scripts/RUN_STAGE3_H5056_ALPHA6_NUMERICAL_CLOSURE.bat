@echo off
setlocal
cd /d "%~dp0.."
echo === IVANCALC EAW v0.6.0-alpha.6 H 5056-2 numerical closure ===
where dotnet >nul 2>nul
if errorlevel 1 (
  echo ERROR: dotnet SDK was not found.
  exit /b 2
)
set "H5056_NUMERICAL_CLOSURE=1"
dotnet run --project tests\IVANCALC.Eaw.H5056.Validation.Tests\IVANCALC.Eaw.H5056.Validation.Tests.csproj
set "DOTNET_EXIT=%ERRORLEVEL%"
where py >nul 2>nul
if not errorlevel 1 (
  py -3 scripts\h5056_numerical_closure.py
) else (
  where python >nul 2>nul
  if not errorlevel 1 python scripts\h5056_numerical_closure.py
)
if not "%DOTNET_EXIT%"=="0" exit /b %DOTNET_EXIT%
exit /b 0
