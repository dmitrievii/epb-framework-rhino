@echo off
setlocal
cd /d "%~dp0.."
where python >nul 2>nul || (echo ERROR Python not found& exit /b 10)
python scripts\static_beta3_materialization_audit.py || exit /b 11
where dotnet >nul 2>nul || (echo ERROR dotnet SDK not found& exit /b 12)
dotnet restore IVANCALC.Eaw.sln || exit /b 13
dotnet build IVANCALC.Eaw.sln -c Release --no-restore -warnaserror || exit /b 14
call scripts\TEST.cmd || exit /b 15
dotnet run --project tests\IVANCALC.Eaw.B8110.ExternalTransfers.Tests -c Release --no-build || exit /b 16
dotnet run --project tools\IVANCALC.Eaw.B8110.ValidationCaseMaterializer -c Release --no-build -- validation\B8110_6_2_2025\execution || exit /b 17
call scripts\B8110_POLICY_SWEEP_GATE.cmd validation\B8110_6_2_2025\execution\execution-manifest.json || exit /b 18
>artifacts\b8110-beta3-release-gate.txt echo PASS
exit /b 0
