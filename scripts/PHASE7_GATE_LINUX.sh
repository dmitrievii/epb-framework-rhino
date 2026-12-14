#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
python3 scripts/phase7_epb_foundation_static_gate.py
dotnet build IVANCALC.Eaw.sln -c Release --nologo
dotnet run --project tests/IVANCALC.Epb.Foundation.Tests/IVANCALC.Epb.Foundation.Tests.csproj -c Release --no-build
echo "PASS Phase 7 Generic EPB foundation gate"
