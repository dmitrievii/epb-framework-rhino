@echo off
setlocal
cd /d "%~dp0"
where py >nul 2>nul
if errorlevel 1 goto python
py -3 build\init_repository.py %*
goto done
:python
python build\init_repository.py %*
:done
set "rc=%errorlevel%"
pause
exit /b %rc%
