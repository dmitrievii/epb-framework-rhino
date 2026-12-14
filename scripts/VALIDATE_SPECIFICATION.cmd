@echo off
setlocal
cd /d "%~dp0\.."
call scripts\BUILD.cmd || exit /b %errorlevel%
dotnet run --project tools\IVANCALC.Eaw.SpecificationValidator\IVANCALC.Eaw.SpecificationValidator.csproj -c Release --no-build -- "%CD%"
exit /b %errorlevel%
