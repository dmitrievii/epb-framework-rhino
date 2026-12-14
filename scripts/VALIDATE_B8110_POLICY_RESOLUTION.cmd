@echo off
setlocal
set ROOT=%~dp0..
dotnet run --project "%ROOT%\tests\IVANCALC.Eaw.B8110.PolicyResolution.Tests\IVANCALC.Eaw.B8110.PolicyResolution.Tests.csproj" -c Release --no-build
exit /b %ERRORLEVEL%
