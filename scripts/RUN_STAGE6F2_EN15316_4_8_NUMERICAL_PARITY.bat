@echo off
setlocal
cd /d "%~dp0.."
where dotnet >nul 2>&1
if errorlevel 1 (
    echo Stage 6F.2 requires .NET SDK 8 or later on PATH.
    exit /b 1
)
dotnet run --project tests\IVANCALC.Epb.EN15316Part48Stage6F2.NumericalParity.Tests\IVANCALC.Epb.EN15316Part48Stage6F2.NumericalParity.Tests.csproj -c Release
exit /b %ERRORLEVEL%
