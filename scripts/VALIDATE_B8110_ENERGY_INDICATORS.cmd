@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tests\IVANCALC.Eaw.B8110.EnergyIndicators.Tests\IVANCALC.Eaw.B8110.EnergyIndicators.Tests.csproj -c Release --no-build
exit /b %errorlevel%
