@echo off
setlocal EnableExtensions
set ROOT=%~dp0..
set FIX=%ROOT%\validation\B8110_6_2_2025
set EXEC=%FIX%\execution\execution-manifest.json
set POL=%FIX%\policies
set OUT=%ROOT%\artifacts\policy-candidates
if not exist "%EXEC%" (
  echo FAIL: materialized execution manifest not found: %EXEC%
  echo Copy execution-manifest.template.json only after every referenced prepared project exists.
  exit /b 30
)
where dotnet.exe >nul 2>nul || (echo FAIL: dotnet SDK not found.& exit /b 31)
if exist "%OUT%" rmdir /s /q "%OUT%"
mkdir "%OUT%"
for %%P in ("%POL%\policy-sweep-*.json") do (
  echo Executing %%~nxP
  dotnet run --project "%ROOT%\tools\IVANCALC.Eaw.B8110.ValidationCaseExecutor\IVANCALC.Eaw.B8110.ValidationCaseExecutor.csproj" -c Release --no-build -- --execution-manifest "%EXEC%" --policy "%%P" --output "%OUT%\%%~nP.json"
  if errorlevel 1 exit /b %ERRORLEVEL%
)
dotnet run --project "%ROOT%\tools\IVANCALC.Eaw.B8110.PolicyResolver\IVANCALC.Eaw.B8110.PolicyResolver.csproj" -c Release --no-build -- --fixtures "%FIX%" --candidates "%OUT%" --report "%ROOT%\artifacts\b8110-policy-resolution-report.json" --require-resolved "ANOM-001,ANOM-008,ANOM-009"
exit /b %ERRORLEVEL%
