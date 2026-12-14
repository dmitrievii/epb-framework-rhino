@echo off
setlocal
cd /d "%~dp0\.."
if not exist artifacts mkdir artifacts
dotnet run --project tools\IVANCALC.Eaw.EnergyIndicatorRunner\IVANCALC.Eaw.EnergyIndicatorRunner.csproj -c Release --no-build -- ^
  examples\nonresidential-ngf-project.contract-example.json reference ^
  --output artifacts\energy-indicator-example.json
exit /b %errorlevel%
