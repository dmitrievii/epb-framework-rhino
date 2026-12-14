@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tools\IVANCALC.Eaw.InternalGainRunner\IVANCALC.Eaw.InternalGainRunner.csproj -c Release -- examples\minimal-project.contract-example.json
exit /b %errorlevel%
