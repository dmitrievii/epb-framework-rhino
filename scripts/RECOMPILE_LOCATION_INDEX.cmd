@echo off
setlocal
if "%~3"=="" (
  echo Usage: RECOMPILE_LOCATION_INDEX.cmd NAT.xls NAT-T13.xls OUTPUT.json
  exit /b 2
)
cd /d "%~dp0\.."
dotnet run --project tools\IVANCALC.Eaw.NormDataCompiler\IVANCALC.Eaw.NormDataCompiler.csproj -c Release -- compile-location-index "%~1" "%~2" "%~3"
exit /b %errorlevel%
