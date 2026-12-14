@echo off
setlocal
cd /d "%~dp0.."
set "PROJECT=tests\IVANCALC.Epb.EN15316Part45Stage6E2.Tests\IVANCALC.Epb.EN15316Part45Stage6E2.Tests.csproj"
if defined DOTNET (set "DOTNETEXE=%DOTNET%") else if exist "%ProgramFiles%\dotnet\dotnet.exe" (set "DOTNETEXE=%ProgramFiles%\dotnet\dotnet.exe") else (set "DOTNETEXE=dotnet")
"%DOTNETEXE%" run --project "%PROJECT%" -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
exit /b %ERRORLEVEL%
