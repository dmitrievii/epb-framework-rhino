@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tools\IVANCALC.Eaw.TotalGainStorageRunner\IVANCALC.Eaw.TotalGainStorageRunner.csproj -c Release --no-build -- examples\minimal-project.contract-example.json reference
exit /b %errorlevel%
