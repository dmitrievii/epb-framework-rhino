@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 goto failed
if "%~1"=="" goto run
if /i "%~1"=="--build-only" goto buildonly
echo Usage: START.bat [--build-only]
exit /b 2
:run
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build\native\start.ps1"
goto check
:buildonly
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build\native\start.ps1" -BuildOnly
:check
if errorlevel 1 goto failed
echo Build completed. Native runtime qualification remains pending.
pause
exit /b 0
:failed
echo Build or installation did not complete. Do not test an older build.
echo See artifacts\native\runs for logs.
pause
exit /b 1
