@echo off
setlocal
cd /d "%~dp0.."
dotnet run --project tests\IVANCALC.Epb.EN15316Part48Stage6F1.FrozenContract.Tests\IVANCALC.Epb.EN15316Part48Stage6F1.FrozenContract.Tests.csproj -c Release
exit /b %ERRORLEVEL%
