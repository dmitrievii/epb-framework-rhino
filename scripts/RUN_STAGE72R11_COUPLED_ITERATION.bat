@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project tests\IVANCALC.Eaw.Stage72R11.NativeCoupledIteration.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
if errorlevel 1 exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Stage72R10.PostPumpIsoFeedback.Tests -c Release
if errorlevel 1 exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Stage72R10.LiveIsoExecution.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
if errorlevel 1 exit /b 1
dotnet build src\IVANCALC.Eaw.Grasshopper\IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -m:1
if errorlevel 1 exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -- --cold-load
if errorlevel 1 exit /b 1
exit /b 0
