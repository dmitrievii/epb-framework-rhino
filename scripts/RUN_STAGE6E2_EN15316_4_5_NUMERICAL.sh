#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
DOTNET="${DOTNET:-dotnet}"
"$DOTNET" run --project tests/IVANCALC.Epb.EN15316Part45Stage6E2.Tests/IVANCALC.Epb.EN15316Part45Stage6E2.Tests.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false
