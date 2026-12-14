#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
DOTNET="${DOTNET_ROOT:-/mnt/data/dotnet8}/dotnet"
[[ -x "$DOTNET" ]] || { echo 'HOLD: .NET 8 SDK is absent; native Stage J test gate not executed' >&2; exit 42; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
"$DOTNET" restore tests/IVANCALC.Eaw.En16798Part51.StageJ.Tests/IVANCALC.Eaw.En16798Part51.StageJ.Tests.csproj --configfile scripts/nuget.offline.config -p:UseGrasshopperStubs=true -p:NuGetAudit=false -m:1 -nr:false -v:q
"$DOTNET" run --project tests/IVANCALC.Eaw.En16798Part51.StageJ.Tests/IVANCALC.Eaw.En16798Part51.StageJ.Tests.csproj --no-restore -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
bash scripts/RUN_EN16798_5_1_STAGE_I_OFFLINE.sh
