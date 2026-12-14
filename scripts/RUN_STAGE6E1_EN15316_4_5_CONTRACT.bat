@echo off
setlocal
cd /d "%~dp0.."
set "PROJECT=tests\IVANCALC.Epb.EN15316Part45Stage6E1.Tests\IVANCALC.Epb.EN15316Part45Stage6E1.Tests.csproj"
if exist "%ProgramFiles%\dotnet\dotnet.exe" (set "DOTNET=%ProgramFiles%\dotnet\dotnet.exe") else (set "DOTNET=dotnet")
"%DOTNET%" run --project "%PROJECT%" -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
exit /b %ERRORLEVEL%
