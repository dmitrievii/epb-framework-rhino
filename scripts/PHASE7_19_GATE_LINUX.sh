#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
DOTNET="${DOTNET:-dotnet}"

echo '=== Phase 7.19 source/static gate ==='
python scripts/phase7_19_source_static_gate.py

echo '=== Generic EPB foundation/static gates ==='
python scripts/phase7_epb_foundation_static_gate.py
python scripts/phase7_9_iso52016_source_static_gate.py
python scripts/phase7_10_thermal_balance_contract_gate.py

echo '=== Frozen ISO 52016-3 2023-base reference replay ==='
( cd src/EPB/Standards/ISO/ISO_52016_3/python_reference/standard_package && python -m pytest -q )

echo '=== Frozen ISO 52016-1 reference replay ==='
( cd src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package && python -m pytest -q )

if [[ "$DOTNET" == */* ]]; then [[ -x "$DOTNET" ]] || { echo "ERROR: dotnet SDK unavailable: $DOTNET" >&2; exit 2; }; else command -v "$DOTNET" >/dev/null 2>&1 || { echo "ERROR: dotnet SDK unavailable: $DOTNET" >&2; exit 2; }; fi

echo '=== B 8110-6-2 fixture static integrity ==='
python scripts/static_b8110_6_2_fixture_audit.py

echo '=== Native ISO 52016-3 Phase 7.17 A1 regression ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52016Part3.Tests/IVANCALC.Epb.Iso52016Part3.Tests.csproj -c Release

echo '=== Native ISO 52016-3 Phase 7.18 detailed multi-node ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52016Part3.Phase718.Tests/IVANCALC.Epb.Iso52016Part3.Phase718.Tests.csproj -c Release

echo '=== Native ISO 52016-3 Phase 7.19 AVF physics ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52016Part3.Phase719.Tests/IVANCALC.Epb.Iso52016Part3.Phase719.Tests.csproj -c Release

echo '=== Native ISO 52016-1 ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52016.Tests/IVANCALC.Epb.Iso52016.Tests.csproj -c Release

echo '=== Native ISO 52022 M2-8 ==='
"$DOTNET" run --project tests/IVANCALC.Epb.Iso52022.Tests/IVANCALC.Epb.Iso52022.Tests.csproj -c Release

echo '=== Grasshopper Phase 7.16 adaptive regression ==='
"$DOTNET" run --project tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests.csproj -c Release -p:UseGrasshopperStubs=true

echo '=== Grasshopper Phase 7.18 detailed regression ==='
"$DOTNET" run --project tests/IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests/IVANCALC.Eaw.Grasshopper.Phase718.DetailedAdaptive.Tests.csproj -c Release -p:UseGrasshopperStubs=true

echo '=== Grasshopper Phase 7.19 AVF production surface ==='
"$DOTNET" run --project tests/IVANCALC.Eaw.Grasshopper.Phase719.Avf.Tests/IVANCALC.Eaw.Grasshopper.Phase719.Avf.Tests.csproj -c Release -p:UseGrasshopperStubs=true

echo '=== Stub monolithic build + cold-load ==='
rm -rf src/IVANCALC.Eaw.Grasshopper/bin src/IVANCALC.Eaw.Grasshopper/obj
"$DOTNET" restore src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true --force-evaluate -v:minimal
"$DOTNET" build src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true --no-restore -v:minimal
MONO="$(find src/IVANCALC.Eaw.Grasshopper/bin -name 'IVANCALC.Eaw.Grasshopper.dll' -path '*/Release/net8.0/*' -print -quit)"
[[ -n "$MONO" ]] || { echo 'ERROR: stub monolith not found' >&2; exit 1; }
"$DOTNET" run --project tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj -c Release -p:UseGrasshopperStubs=true -- --cold-load "$MONO"

echo '=== Compiled B 8110-6-2 fixture replay ==='
"$DOTNET" run --project tests/IVANCALC.Eaw.B8110.ValidationFixture.Tests/IVANCALC.Eaw.B8110.ValidationFixture.Tests.csproj -c Release

echo 'PASS: Phase 7.19 Linux source/native gate'
