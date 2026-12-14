#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
DOTNET="${DOTNET:-dotnet}"

echo '=== Phase 7.17 source/static gate ==='
python scripts/phase7_17_source_static_gate.py

echo '=== Frozen ISO 52016-3 2023-base reference replay ==='
(
  cd src/EPB/Standards/ISO/ISO_52016_3/python_reference/standard_package
  python -m pytest -q
)

echo '=== Frozen ISO 52016-1 reference replay ==='
(
  cd src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package
  python -m pytest -q
)

if [[ "$DOTNET" == */* ]]; then
  [[ -x "$DOTNET" ]] || { echo "ERROR: dotnet SDK unavailable: $DOTNET" >&2; exit 2; }
else
  command -v "$DOTNET" >/dev/null 2>&1 || { echo "ERROR: dotnet SDK unavailable: $DOTNET" >&2; exit 2; }
fi

echo '=== B 8110-6-2 fixture static integrity ==='
python scripts/static_b8110_6_2_fixture_audit.py

echo '=== Native ISO 52016-3 Phase 7.17 A1 ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52016Part3.Tests/IVANCALC.Epb.Iso52016Part3.Tests.csproj -c Release

echo '=== Native ISO 52016-1 ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52016.Tests/IVANCALC.Epb.Iso52016.Tests.csproj -c Release

echo '=== Grasshopper adaptive integration API stubs ==='
"$DOTNET" run --project tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests.csproj -c Release -p:UseGrasshopperStubs=true

echo '=== Compiled B 8110-6-2 fixture replay ==='
"$DOTNET" run --project tests/IVANCALC.Eaw.B8110.ValidationFixture.Tests/IVANCALC.Eaw.B8110.ValidationFixture.Tests.csproj -c Release

echo 'PASS: Phase 7.17 Linux source/native gate'
