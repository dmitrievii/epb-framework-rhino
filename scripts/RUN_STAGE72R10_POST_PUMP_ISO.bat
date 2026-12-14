@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project "tests\IVANCALC.Eaw.Stage72R10.PostPumpIsoFeedback.Tests\IVANCALC.Eaw.Stage72R10.PostPumpIsoFeedback.Tests.csproj" -c Release
if errorlevel 1 exit /b %errorlevel%
dotnet run --project "tests\IVANCALC.Eaw.Stage72R10.LiveIsoExecution.Tests\IVANCALC.Eaw.Stage72R10.LiveIsoExecution.Tests.csproj" -c Release -p:UseGrasshopperStubs=true
if errorlevel 1 exit /b %errorlevel%
dotnet build "src\IVANCALC.Eaw.Grasshopper\IVANCALC.Eaw.Grasshopper.csproj" -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false
if errorlevel 1 exit /b %errorlevel%
dotnet run --project "tests\IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests\IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj" -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -- --cold-load
exit /b %errorlevel%
