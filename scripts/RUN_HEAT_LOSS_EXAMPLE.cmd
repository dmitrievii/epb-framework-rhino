@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tools\IVANCALC.Eaw.HeatLossRunner\IVANCALC.Eaw.HeatLossRunner.csproj -c Release -- examples\minimal-project.contract-example.json reference artifacts\heat-loss-example-result.json
exit /b %errorlevel%
