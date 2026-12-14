@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project tests\IVANCALC.Eaw.En16798Part7.StageA.Tests\IVANCALC.Eaw.En16798Part7.StageA.Tests.csproj -c Release --no-restore
if errorlevel 1 exit /b 1
endlocal
