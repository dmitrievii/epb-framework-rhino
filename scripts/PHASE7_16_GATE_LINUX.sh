#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

echo "=== Phase 7.16 source/static gate ==="
python scripts/phase7_16_source_static_gate.py

echo "=== Frozen ISO 52016-3 reference replay ==="
(
  cd src/EPB/Standards/ISO/ISO_52016_3/python_reference/standard_package
  python -m pytest -q
)

echo "=== Frozen ISO 52016-1 reference replay ==="
(
  cd src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package
  python -m pytest -q
)

if ! command -v dotnet >/dev/null 2>&1; then
  echo "ERROR: dotnet SDK not found. Native C# Phase 7.16 gates were not executed." >&2
  exit 2
fi

echo "=== Native ISO 52016-3 Phase 7.16 ==="
dotnet run --project tests/IVANCALC.Epb.Iso52016Part3.Tests/IVANCALC.Epb.Iso52016Part3.Tests.csproj -c Release

echo "=== Native ISO 52016-1 ==="
dotnet run --project tests/IVANCALC.Epb.Iso52016.Tests/IVANCALC.Epb.Iso52016.Tests.csproj -c Release

echo "=== Grasshopper Phase 7.16 adaptive integration (API stubs) ==="
dotnet run --project tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests.csproj -c Release -p:UseGrasshopperStubs=true

echo "PASS: Phase 7.16 Linux source/native gate"
