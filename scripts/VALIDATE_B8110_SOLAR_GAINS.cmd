@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project tests\IVANCALC.Eaw.B8110.SolarGains.Tests\IVANCALC.Eaw.B8110.SolarGains.Tests.csproj -c Release --no-restore
exit /b %ERRORLEVEL%
