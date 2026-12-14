@echo off
setlocal
cd /d "%~dp0\.."
python scripts\static_climate_service_audit.py
exit /b %errorlevel%
