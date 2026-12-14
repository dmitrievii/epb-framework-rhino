@echo off
setlocal
set ROOT=%~dp0..
python "%ROOT%\scripts\static_equation_oracle_audit.py"
if errorlevel 1 exit /b 1
if exist "%ProgramFiles%\dotnet\dotnet.exe" (
  "%ProgramFiles%\dotnet\dotnet.exe" run --project "%ROOT%\tests\IVANCALC.Eaw.Core.ContractTests\IVANCALC.Eaw.Core.ContractTests.csproj" -c Release
)
