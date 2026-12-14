@echo off
setlocal EnableExtensions
set ROOT=%~dp0..
where dotnet.exe >nul 2>nul || (echo FAIL: dotnet SDK not found.& exit /b 40)
dotnet restore "%ROOT%\IVANCALC.Eaw.sln" || exit /b 41
dotnet build "%ROOT%\IVANCALC.Eaw.sln" -c Release --no-restore -warnaserror || exit /b 42
call "%ROOT%\scripts\TEST.cmd" || exit /b 43
call "%ROOT%\scripts\VALIDATE_B8110_POLICY_RESOLUTION.cmd" || exit /b 44
call "%ROOT%\scripts\B8110_POLICY_SWEEP_GATE.cmd" || exit /b 45
> "%ROOT%\artifacts\b8110-beta2-release-gate.txt" echo PASS
exit /b 0
