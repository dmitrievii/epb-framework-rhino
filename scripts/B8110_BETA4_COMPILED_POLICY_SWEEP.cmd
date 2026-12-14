@echo off
setlocal EnableExtensions
cd /d "%~dp0\.."
set ROOT=%CD%
set ART=%ROOT%\artifacts
if not exist "%ART%" mkdir "%ART%"

where dotnet.exe >nul 2>nul
if errorlevel 1 (
  echo FAIL: .NET SDK is required for the compiled policy sweep.
  exit /b 40
)
where python.exe >nul 2>nul
if errorlevel 1 (
  echo FAIL: Python is required for fixture/schema audits.
  exit /b 41
)
if "%OIB_NAT_XLS%"=="" (
  echo FAIL: set OIB_NAT_XLS to excel-tool_normaussentemperatur_2008-1.xls
  exit /b 42
)
if "%OIB_NAT_T13_XLS%"=="" (
  echo FAIL: set OIB_NAT_T13_XLS to the official NAT-T13 workbook
  exit /b 43
)

python scripts\static_nat_repair_audit.py || exit /b 44

dotnet run --project tools\IVANCALC.Eaw.NormDataCompiler\IVANCALC.Eaw.NormDataCompiler.csproj -c Release -- --compile-location "%OIB_NAT_XLS%" "%OIB_NAT_T13_XLS%" "%ART%\location-climate-index.recompiled.json" || exit /b 45
fc /b "%ART%\location-climate-index.recompiled.json" "normative-data\AT-OIB6-2025\location-climate-index.json" >nul
if errorlevel 1 (
  echo FAIL: repaired C# workbook compiler does not reproduce canonical location dataset byte-for-byte.
  exit /b 46
)

dotnet restore IVANCALC.Eaw.sln || exit /b 47
dotnet build IVANCALC.Eaw.sln -c Release --no-restore -warnaserror || exit /b 48
call scripts\TEST.cmd || exit /b 49
call scripts\VALIDATE_CLIMATE_DATA.cmd || exit /b 50
call scripts\VALIDATE_CLIMATE_SERVICES.cmd || exit /b 51
call scripts\VALIDATE_B8110_POLICY_RESOLUTION.cmd || exit /b 52
call scripts\B8110_POLICY_SWEEP_GATE.cmd || exit /b 53

if not exist "%ART%\b8110-policy-resolution-report.json" (
  echo FAIL: compiled policy resolver did not produce its evidence report.
  exit /b 54
)

echo PASS>"%ART%\beta4-compiled-policy-sweep-gate.txt"
echo NAT/T13 repaired nationwide dataset + compiled 54-policy sweep PASS>>"%ART%\beta4-compiled-policy-sweep-gate.txt"
echo PASS
exit /b 0
