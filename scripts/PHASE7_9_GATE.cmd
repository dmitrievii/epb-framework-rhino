@echo off
setlocal
cd /d "%~dp0\.."
python scripts\phase7_epb_foundation_static_gate.py || exit /b 1
python scripts\phase7_9_iso52016_source_static_gate.py || exit /b 1
python scripts\static_monthly_demand_audit.py || exit /b 1
python scripts\static_energy_indicator_audit.py || exit /b 1
python scripts\static_b8110_6_2_fixture_audit.py || exit /b 1
python scripts\phase7_9_monthly_method_equivalence_audit.py || exit /b 1
python -m pytest -q src\EPB\Standards\ISO\ISO_52016_1\python_reference\standard_package\tests || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52016.Tests\IVANCALC.Epb.Iso52016.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso13789.Tests\IVANCALC.Epb.Iso13789.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.En16798.Tests\IVANCALC.Epb.En16798.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52010.Tests\IVANCALC.Epb.Iso52010.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso52022.Tests\IVANCALC.Epb.Iso52022.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso13786.Tests\IVANCALC.Epb.Iso13786.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso14683.Tests\IVANCALC.Epb.Iso14683.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso13370.Tests\IVANCALC.Epb.Iso13370.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso10077.Tests\IVANCALC.Epb.Iso10077.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Iso6946.Tests\IVANCALC.Epb.Iso6946.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Epb.Foundation.Tests\IVANCALC.Epb.Foundation.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.B8110.MonthlyDemand.Tests\IVANCALC.Eaw.B8110.MonthlyDemand.Tests.csproj -c Release || exit /b 1
dotnet run --project tests\IVANCALC.Eaw.B8110.EnergyIndicators.Tests\IVANCALC.Eaw.B8110.EnergyIndicators.Tests.csproj -c Release || exit /b 1
call BUILD_GHA.bat || exit /b 1
echo PHASE 7.9 ISO 52016 WINDOWS GATE PASS
endlocal
