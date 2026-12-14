@echo off
setlocal
cd /d "%~dp0"
where py >nul 2>nul
if errorlevel 1 goto python
py -3 validation\compact\history.py %*
goto done
:python
python validation\compact\history.py %*
:done
set "rc=%errorlevel%"
pause
exit /b %rc%
