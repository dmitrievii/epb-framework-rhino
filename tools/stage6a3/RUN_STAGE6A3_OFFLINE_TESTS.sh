#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
: "${DOTNET_ROOT:=/mnt/data/dotnet8}"
DOT="$DOTNET_ROOT/dotnet"
export DOTNET_ROOT MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
cat > /tmp/ivancalc_stage6a3_nuget.config <<'XML'
<?xml version="1.0" encoding="utf-8"?><configuration><packageSources><clear/></packageSources></configuration>
XML
for project in \
  tests/IVANCALC.Eaw.EN15316Part4.Stage6A3.Cycling.Tests \
  tests/IVANCALC.Eaw.EN15316Part4.Stage6A2.PhysicalBoiler.Tests \
  tests/IVANCALC.Eaw.EN15316Part4.Stage6A1.FrozenBoiler.Tests \
  tests/IVANCALC.Eaw.EN15316Part2.Stage4C2.SourceChain.Tests; do
  "$DOT" restore "$project" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false --configfile /tmp/ivancalc_stage6a3_nuget.config --disable-parallel
  "$DOT" run --project "$project" -c Release --no-restore -m:1 -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false -p:UseSharedCompilation=false -p:NodeReuse=false -p:BuildInParallel=false
done
