@echo off
setlocal
cd /d "%~dp0\.."

dotnet run --project tests\IVANCALC.Eaw.B8110.Geometry.Tests\IVANCALC.Eaw.B8110.Geometry.Tests.csproj -c Release --no-restore
exit /b %ERRORLEVEL%
