@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project tools\IVANCALC.Eaw.SolarGainRunner\IVANCALC.Eaw.SolarGainRunner.csproj -c Release -- examples\minimal-project.contract-example.json --reference --prepared
exit /b %ERRORLEVEL%
