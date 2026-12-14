#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
DOTNET="${DOTNET_ROOT:-/mnt/data/dotnet8}/dotnet"
[[ -x "$DOTNET" ]] || { echo 'HOLD: .NET 8 SDK unavailable' >&2; exit 42; }
export DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
nuget="$root/scripts/nuget.offline.config"
for n in IVANCALC.Eaw.En16798Part51.StageJ.Tests IVANCALC.Eaw.En16798Part51.StageI.Tests \
         IVANCALC.Eaw.En16798Part51.StageH.Tests IVANCALC.Eaw.En16798Part51.StageG.Tests \
         IVANCALC.Eaw.En16798Part51.StageF.Tests IVANCALC.Eaw.En16798Part51.StageE.Tests; do
  proj="tests/$n/$n.csproj"
  "$DOTNET" restore "$proj" --configfile "$nuget" -p:NuGetAudit=false -m:1 -nr:false -v:q
  "$DOTNET" run --project "$proj" --no-restore -p:NuGetAudit=false -p:UseSharedCompilation=false -m:1 -nr:false -v:q
done
# Deliberately do NOT print 'full Stage J.2 PASS': monolithic/canonical H5050 tests are a separate HOLD.
echo 'STAGE_J2_SOURCE_TESTS_DONE; NATIVE_MONOLITH_AND_H5057_H5050_HOLD'
