@echo off
setlocal
cd /d "%~dp0"
where py >nul 2>nul
if errorlevel 1 goto python
py -3 validation\compact\validate.py %*
goto done
:python
python validation\compact\validate.py %*
:done
set "rc=%errorlevel%"
echo Validation exit code: %rc%
pause
exit /b %rc%
