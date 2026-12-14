@echo off
setlocal
cd /d "%~dp0\.."
dotnet run --project tests\IVANCALC.Eaw.H5059.Validation.Tests\IVANCALC.Eaw.H5059.Validation.Tests.csproj -c Release
exit /b %errorlevel%
