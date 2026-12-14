@echo off
setlocal
cd /d "%~dp0\.."
if not exist artifacts mkdir artifacts
dotnet run --project tools\IVANCALC.Eaw.TransmissionRunner\IVANCALC.Eaw.TransmissionRunner.csproj -c Release --no-build -- examples\minimal-project.contract-example.json --output artifacts\transmission-example-result.json
exit /b %errorlevel%
