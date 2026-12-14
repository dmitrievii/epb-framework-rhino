#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
DOTNET="${DOTNET:-dotnet}"

echo '=== Phase 7.20 clean source/static gate ==='
python scripts/phase7_20_source_static_gate.py
python scripts/phase7_epb_foundation_static_gate.py
python scripts/phase7_9_iso52016_source_static_gate.py
python scripts/phase7_10_thermal_balance_contract_gate.py
python scripts/static_b8110_6_2_fixture_audit.py

echo 'Frozen ISO 52016-3/Part1 reference trees are hash-gated by phase7_20_source_static_gate.py; Part3 executable replay is performed in release verification.'

if [[ "$DOTNET" == */* ]]; then [[ -x "$DOTNET" ]] || { echo "ERROR: dotnet SDK unavailable: $DOTNET" >&2; exit 2; }; else command -v "$DOTNET" >/dev/null 2>&1 || { echo "ERROR: dotnet SDK unavailable: $DOTNET" >&2; exit 2; }; fi

echo '=== Native / GH Phase 7.20 ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52016Part3.Phase720.Tests/IVANCALC.Epb.Iso52016Part3.Phase720.Tests.csproj -c Release
"$DOTNET" run --project tests/IVANCALC.Eaw.Grasshopper.Phase720.ProductAutomation.Tests/IVANCALC.Eaw.Grasshopper.Phase720.ProductAutomation.Tests.csproj -c Release -p:UseGrasshopperStubs=true
