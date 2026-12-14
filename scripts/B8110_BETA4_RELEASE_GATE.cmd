@echo off
setlocal EnableExtensions
cd /d "%~dp0\.."
python scripts\static_nat_repair_audit.py || exit /b 60
python scripts\static_beta3_materialization_audit.py || exit /b 61
call scripts\B8110_BETA4_COMPILED_POLICY_SWEEP.cmd
exit /b %errorlevel%
