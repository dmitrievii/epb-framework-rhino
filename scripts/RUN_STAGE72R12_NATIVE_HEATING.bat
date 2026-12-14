@echo off
setlocal
set "ROOT=%~dp0.."
cd /d "%ROOT%"
if errorlevel 1 exit /b 1
where dotnet >nul 2>&1
if errorlevel 1 (echo .NET SDK 8 not found & exit /b 1)
dotnet run --project tests\IVANCALC.Eaw.Stage72R12.ProductionNativeCircuit.Tests\IVANCALC.Eaw.Stage72R12.ProductionNativeCircuit.Tests.csproj -p:UseGrasshopperStubs=true
exit /b %errorlevel%
