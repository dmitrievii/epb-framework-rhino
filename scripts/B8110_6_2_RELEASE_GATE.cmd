@echo off
setlocal EnableExtensions EnableDelayedExpansion
cd /d "%~dp0.."
if not exist artifacts mkdir artifacts
set "EVIDENCE=artifacts\b8110-6-2-release-gate.txt"
set "REPORT=artifacts\b8110-6-2-validation-report.json"
set "CANDIDATE=%~1"
if "%CANDIDATE%"=="" set "CANDIDATE=artifacts\b8110-6-2-candidate-results.json"
> "%EVIDENCE%" echo B 8110-6-2:2025 COMPLETE VALIDATION RELEASE GATE
>> "%EVIDENCE%" echo Candidate: %CANDIDATE%
where dotnet.exe >nul 2>nul || (>>"%EVIDENCE%" echo FAIL: dotnet.exe not found & exit /b 10)
where python.exe >nul 2>nul || where python3.exe >nul 2>nul || (>>"%EVIDENCE%" echo FAIL: Python not found & exit /b 11)
python scripts\static_b8110_6_2_fixture_audit.py > artifacts\b8110-6-2-fixture-audit.txt 2>&1 || (>>"%EVIDENCE%" echo FAIL: fixture static audit & type artifacts\b8110-6-2-fixture-audit.txt & exit /b 12)
dotnet restore IVANCALC.Eaw.sln || (>>"%EVIDENCE%" echo FAIL: restore & exit /b 13)
dotnet build IVANCALC.Eaw.sln -c Release --no-restore -warnaserror || (>>"%EVIDENCE%" echo FAIL: build & exit /b 14)
call scripts\TEST.cmd || (>>"%EVIDENCE%" echo FAIL: executable test suite & exit /b 15)
if not exist "%CANDIDATE%" (
  >>"%EVIDENCE%" echo FAIL: candidate result bundle is missing.
  >>"%EVIDENCE%" echo This is a fail-closed condition. Generate unrounded results from the actual B 8110 pipeline.
  exit /b 20
)
dotnet run --project tools\IVANCALC.Eaw.B8110.ValidationRunner\IVANCALC.Eaw.B8110.ValidationRunner.csproj -c Release --no-build -- --fixtures validation\B8110_6_2_2025 --candidate "%CANDIDATE%" --report "%REPORT%" || (>>"%EVIDENCE%" echo FAIL: normative comparison & exit /b 21)
>>"%EVIDENCE%" echo PASS
>>"%EVIDENCE%" echo 8 variants; 456 monthly comparisons; 38 annual indicators.
exit /b 0
