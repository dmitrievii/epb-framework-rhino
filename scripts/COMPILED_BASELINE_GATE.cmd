@echo off
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0\.."

if not exist artifacts mkdir artifacts
set LOG=artifacts\compiled-baseline-gate.txt
> "%LOG%" echo IVANCALC EAW v0.3.0-beta.1 compiled baseline gate
>>"%LOG%" echo Started: %DATE% %TIME%

where dotnet.exe >nul 2>nul
if errorlevel 1 (
  >>"%LOG%" echo FAIL: dotnet.exe not found.
  type "%LOG%"
  exit /b 10
)

dotnet --info >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

dotnet restore IVANCALC.Eaw.sln --force-evaluate >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

dotnet build IVANCALC.Eaw.sln -c Release --no-restore --warnaserror >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

call scripts\TEST.cmd >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

call scripts\VALIDATE_EXAMPLE_PROJECT.cmd >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

call scripts\VALIDATE_B8110_GEOMETRY.cmd >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

call scripts\RUN_GEOMETRY_EXAMPLE.cmd >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

python scripts\static_source_compile_preflight.py >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

python scripts\static_geometry_audit.py >>"%LOG%" 2>&1
if errorlevel 1 goto :fail

> artifacts\compiled-validation-status.txt echo COMPILED BASELINE PASS
>>artifacts\compiled-validation-status.txt echo Evidence: compiled-baseline-gate.txt
>>artifacts\compiled-validation-status.txt echo Completed: %DATE% %TIME%

>>"%LOG%" echo PASS: compiled baseline gate completed.
type "%LOG%"
exit /b 0

:fail
>>"%LOG%" echo FAIL: gate stopped with exit code !ERRORLEVEL!.
type "%LOG%"
exit /b 1
