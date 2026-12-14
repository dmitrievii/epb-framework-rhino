#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
DOTNET_BIN="${DOTNET_BIN:-dotnet}"
python scripts/phase7_epb_foundation_static_gate.py
python scripts/phase7_9_iso52016_source_static_gate.py
python scripts/static_monthly_demand_audit.py
python scripts/static_energy_indicator_audit.py
python scripts/static_b8110_6_2_fixture_audit.py
python scripts/phase7_9_monthly_method_equivalence_audit.py
python -m pytest -q src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package/tests
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso52016.Tests/IVANCALC.Epb.Iso52016.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso13789.Tests/IVANCALC.Epb.Iso13789.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.En16798.Tests/IVANCALC.Epb.En16798.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso52010.Tests/IVANCALC.Epb.Iso52010.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso52022.Tests/IVANCALC.Epb.Iso52022.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso13786.Tests/IVANCALC.Epb.Iso13786.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso14683.Tests/IVANCALC.Epb.Iso14683.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso13370.Tests/IVANCALC.Epb.Iso13370.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso10077.Tests/IVANCALC.Epb.Iso10077.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Iso6946.Tests/IVANCALC.Epb.Iso6946.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Epb.Foundation.Tests/IVANCALC.Epb.Foundation.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Eaw.B8110.MonthlyDemand.Tests/IVANCALC.Eaw.B8110.MonthlyDemand.Tests.csproj -c Release
"$DOTNET_BIN" run --project tests/IVANCALC.Eaw.B8110.EnergyIndicators.Tests/IVANCALC.Eaw.B8110.EnergyIndicators.Tests.csproj -c Release
"$DOTNET_BIN" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true
"$DOTNET_BIN" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
echo "PHASE 7.9 ISO 52016 LINUX SOURCE/CORE GATE PASS (real Rhino/Grasshopper load is Windows-only)"
