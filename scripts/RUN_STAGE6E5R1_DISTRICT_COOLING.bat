@echo off
setlocal
cd /d "%~dp0.."
where dotnet >nul 2>nul
if errorlevel 1 (echo .NET 8 SDK required & exit /b 9009)
echo Stage 6E.5R1 - tests
dotnet run --project tests\IVANCALC.Eaw.EN15316Part45Stage6E5.CoolingClosure.Tests\IVANCALC.Eaw.EN15316Part45Stage6E5.CoolingClosure.Tests.csproj -c Release
if errorlevel 1 exit /b %errorlevel%
dotnet run --project tests\IVANCALC.Eaw.EN15316Part45Stage6E4.MultiZone.Tests\IVANCALC.Eaw.EN15316Part45Stage6E4.MultiZone.Tests.csproj -c Release
if errorlevel 1 exit /b %errorlevel%
dotnet run --project tests\IVANCALC.Epb.EN15316Part45Stage6E2.Tests\IVANCALC.Epb.EN15316Part45Stage6E2.Tests.csproj -c Release
if errorlevel 1 exit /b %errorlevel%
dotnet run --project tests\IVANCALC.Epb.EN15316Part45Stage6E1.Tests\IVANCALC.Epb.EN15316Part45Stage6E1.Tests.csproj -c Release
if errorlevel 1 exit /b %errorlevel%
echo Stage 6E.5R1 regression suite PASS
exit /b 0
