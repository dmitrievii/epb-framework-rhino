#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
DOTNET_BIN="${DOTNET_BIN:-dotnet}"
python scripts/phase7_epb_foundation_static_gate.py
python scripts/phase7_8_1_source_static_gate.py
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
"$DOTNET_BIN" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true
"$DOTNET_BIN" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
echo "PHASE 7.8.1 LINUX SOURCE/CORE GATE PASS (real Rhino/Grasshopper load is Windows-only)"
