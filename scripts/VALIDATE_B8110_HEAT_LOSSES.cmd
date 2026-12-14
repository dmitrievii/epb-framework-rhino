@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tests\IVANCALC.Eaw.B8110.HeatLoss.Tests\IVANCALC.Eaw.B8110.HeatLoss.Tests.csproj -c Release
exit /b %errorlevel%
