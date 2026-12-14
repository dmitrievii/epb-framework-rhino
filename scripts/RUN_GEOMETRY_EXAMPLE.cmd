@echo off
setlocal
cd /d "%~dp0\.."

if not exist artifacts mkdir artifacts

dotnet run --project tools\IVANCALC.Eaw.GeometryRunner\IVANCALC.Eaw.GeometryRunner.csproj -c Release --no-restore -- ^
  examples\minimal-project.contract-example.json ^
  artifacts\geometry-example-result.json
exit /b %ERRORLEVEL%
