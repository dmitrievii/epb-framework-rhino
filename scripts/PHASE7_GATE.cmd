@echo off
setlocal
cd /d "%~dp0\.."
where python >nul 2>nul || (echo ERROR: python not found.& exit /b 2)
where dotnet >nul 2>nul || (echo ERROR: dotnet not found.& exit /b 2)

python scripts\phase7_epb_foundation_static_gate.py || exit /b %errorlevel%
dotnet build IVANCALC.Eaw.sln -c Release --nologo || exit /b %errorlevel%
dotnet run --project tests\IVANCALC.Epb.Foundation.Tests\IVANCALC.Epb.Foundation.Tests.csproj -c Release --no-build || exit /b %errorlevel%

echo PASS Phase 7 Generic EPB foundation gate
exit /b 0
