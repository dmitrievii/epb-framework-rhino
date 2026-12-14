@echo off
setlocal EnableExtensions
cd /d "%~dp0.."
if not exist artifacts mkdir artifacts
> artifacts\monthly-demand-release-gate.txt echo MONTHLY DEMAND RELEASE GATE
where dotnet.exe >nul 2>nul || (echo FAIL dotnet not found>>artifacts\monthly-demand-release-gate.txt & exit /b 1)
dotnet restore IVANCALC.Eaw.sln || exit /b 1
dotnet build IVANCALC.Eaw.sln -c Release --no-restore -warnaserror || exit /b 1
call scripts\TEST.cmd || exit /b 1
call scripts\VALIDATE_B8110_MONTHLY_DEMAND.cmd || exit /b 1
call scripts\RUN_MONTHLY_DEMAND_EXAMPLE.cmd >nul || exit /b 1
python scripts\static_source_compile_preflight.py || exit /b 1
python scripts\static_monthly_demand_audit.py || exit /b 1
python scripts\static_package_audit.py || exit /b 1
>> artifacts\monthly-demand-release-gate.txt echo PASS
exit /b 0
