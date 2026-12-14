@echo off
setlocal
cd /d "%~dp0.."
where dotnet >nul 2>&1 || (echo .NET 8 SDK is required & exit /b 1)
dotnet run --project tests\IVANCALC.Eaw.Stage72R6.NativePumpSource.Tests\IVANCALC.Eaw.Stage72R6.NativePumpSource.Tests.csproj -c Release || exit /b 1
REM Strict stub build is a CI test, not an actual Rhino 8 runtime validation.
dotnet build src\IVANCALC.Eaw.Grasshopper\IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests\IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -- --cold-load || exit /b 1
