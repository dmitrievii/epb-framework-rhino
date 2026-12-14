@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tests\IVANCALC.Eaw.B8110.MonthlyDemand.Tests\IVANCALC.Eaw.B8110.MonthlyDemand.Tests.csproj -c Release --no-build
exit /b %errorlevel%
