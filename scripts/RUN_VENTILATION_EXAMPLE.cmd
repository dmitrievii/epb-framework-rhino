@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tools\IVANCALC.Eaw.VentilationRunner\IVANCALC.Eaw.VentilationRunner.csproj -c Release -- examples\minimal-project.contract-example.json artifacts\ventilation-example-result.json
exit /b %errorlevel%
