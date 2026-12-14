@echo off
call "%~dp0INIT_GIT.bat" --publish
exit /b %errorlevel%
