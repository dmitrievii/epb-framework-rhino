@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
cd /d "%~dp0.."
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0RUN_STAGE6_H5057_H5058_ALPHA19_COMPILED_NUMERICAL_CLOSURE.ps1"
exit /b %ERRORLEVEL%
