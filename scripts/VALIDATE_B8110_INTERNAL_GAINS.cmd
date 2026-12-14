@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tests\IVANCALC.Eaw.B8110.InternalGains.Tests\IVANCALC.Eaw.B8110.InternalGains.Tests.csproj -c Release
exit /b %errorlevel%
