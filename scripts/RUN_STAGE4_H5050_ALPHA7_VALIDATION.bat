@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project tests\IVANCALC.Eaw.H5050.Validation.Tests\IVANCALC.Eaw.H5050.Validation.Tests.csproj -c Release
if errorlevel 1 exit /b 1
echo H 5050 alpha.7 validation completed.
