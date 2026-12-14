@echo off
setlocal
cd /d "%~dp0"
python build\package.py
if errorlevel 1 exit /b %errorlevel%
python tools\clean_d\verify.py
if errorlevel 1 exit /b %errorlevel%
python tools\clean_d2\verify.py
if errorlevel 1 exit /b %errorlevel%
python tools\clean_b2\verify_migration.py
exit /b %errorlevel%
