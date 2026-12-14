#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DOTNET="${DOTNET:-dotnet}"
cd "$ROOT"
mkdir -p "${NUGET_LOCAL_SOURCE:-/tmp/empty_nuget}"
PROJECT=tests/IVANCALC.Eaw.WP21R2.StageE.ActualNational.Tests/IVANCALC.Eaw.WP21R2.StageE.ActualNational.Tests.csproj
"$DOTNET" restore "$PROJECT" -p:UseGrasshopperStubs=true --source "${NUGET_LOCAL_SOURCE:-/tmp/empty_nuget}" -maxcpucount:1 -nodeReuse:false -v:q
"$DOTNET" run --project "$PROJECT" -p:UseGrasshopperStubs=true -p:UseSharedCompilation=false --no-restore -maxcpucount:1 -nodeReuse:false -v:q
