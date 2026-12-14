@echo off
setlocal
cd /d "%~dp0"
where py >nul 2>nul
if errorlevel 1 goto python
py -3 build\dev_validate.py %*
goto done
:python
python build\dev_validate.py %*
:done
set "rc=%errorlevel%"
pause
exit /b %rc%
