@echo off
setlocal
cd /d "%~dp0\.."
where dotnet.exe >nul 2>nul || (echo ERROR: dotnet.exe not found.& exit /b 2)
dotnet run --project tools\IVANCALC.Eaw.ProjectValidator\IVANCALC.Eaw.ProjectValidator.csproj -c Release -- examples\minimal-project.contract-example.json --strict --normalized-output artifacts\normalized-example-project.json --diagnostics-json artifacts\example-project-diagnostics.json
exit /b %errorlevel%
