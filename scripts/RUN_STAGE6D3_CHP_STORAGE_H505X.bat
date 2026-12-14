@echo off
setlocal
cd /d "%~dp0.."
where dotnet >nul 2>nul
if errorlevel 1 (
  echo ERROR: .NET 8 SDK not found on PATH.
  exit /b 9009
)
echo Stage 6D.3: CHP - EN15316-5 storage - H5056/H5050
 dotnet run --project "tests\IVANCALC.Eaw.EN15316Part44Stage6D3.Coupling.Tests\IVANCALC.Eaw.EN15316Part44Stage6D3.Coupling.Tests.csproj" --configuration Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
exit /b %errorlevel%
