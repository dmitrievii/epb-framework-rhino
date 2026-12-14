@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tools\IVANCALC.Eaw.MonthlyDemandRunner\IVANCALC.Eaw.MonthlyDemandRunner.csproj -c Release --no-build -- examples\minimal-project.contract-example.json reference --validation-candidate-cooling
exit /b %errorlevel%
