@echo off
setlocal EnableExtensions
cd /d "%~dp0.."
if not exist artifacts mkdir artifacts
python scripts\static_b8110_6_2_fixture_audit.py > artifacts\b8110-6-2-fixture-audit.txt 2>&1 || (type artifacts\b8110-6-2-fixture-audit.txt & exit /b 1)
type artifacts\b8110-6-2-fixture-audit.txt
dotnet run --project tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests\IVANCALC.Eaw.B8110.ValidationFixture.Tests.csproj -c Release --no-build -- . || exit /b %errorlevel%
exit /b 0
