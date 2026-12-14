@echo off
setlocal
cd /d "%~dp0\.."
python scripts\phase7_20_source_static_gate.py || exit /b 1
python scripts\phase7_epb_foundation_static_gate.py || exit /b 1
python scripts\phase7_9_iso52016_source_static_gate.py || exit /b 1
python scripts\phase7_10_thermal_balance_contract_gate.py || exit /b 1
python scripts\static_b8110_6_2_fixture_audit.py || exit /b 1
echo PASS Phase 7.20 clean source/static gate
