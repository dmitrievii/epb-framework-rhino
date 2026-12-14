@echo off
setlocal
cd /d "%~dp0.."
if errorlevel 1 exit /b 1
dotnet run --project tests\IVANCALC.Epb.EN15316Part44Stage6D1.Tests\IVANCALC.Epb.EN15316Part44Stage6D1.Tests.csproj -c Debug
exit /b %ERRORLEVEL%
