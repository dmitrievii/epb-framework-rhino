@echo off
setlocal
cd /d "%~dp0.."
if errorlevel 1 exit /b 1
where dotnet >nul 2>nul
if errorlevel 1 (
    echo ERROR: .NET 8 SDK not found. Install .NET 8 SDK, then rerun this script.
    exit /b 9009
)
echo Running EN 15316-4-4 Stage6D2 C# parity and conservation tests...
dotnet run --project tests\IVANCALC.Epb.EN15316Part44Stage6D2.Tests\IVANCALC.Epb.EN15316Part44Stage6D2.Tests.csproj -c Release
if errorlevel 1 exit /b 1
echo Running Stage6D1 frozen CHP contract regression...
dotnet run --project tests\IVANCALC.Epb.EN15316Part44Stage6D1.Tests\IVANCALC.Epb.EN15316Part44Stage6D1.Tests.csproj -c Release
exit /b %ERRORLEVEL%
