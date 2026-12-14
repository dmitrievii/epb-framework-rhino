#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"
work="${1:-$(mktemp -d -t e5d1-headless-XXXXXXXX)}"
mkdir -p "$work"
work="$(cd "$work" && pwd)"
export E5D1_EXPORT_DIR="$work/reporting-pair"
bash scripts/RUN_WP23_R7H6_E5C4_HEADLESS.sh "$work"
dotnet build --disable-build-servers tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.csproj -c Release -p:UseAppHost=false -p:UseSharedCompilation=false -p:Platform=AnyCPU -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" -o "$work/cold" | tee "$work/cold-build.log"
dotnet "$work/cold/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests.dll" --cold-load "$work/build/IVANCALC.Eaw.Grasshopper.dll" | tee "$work/cold.log"
mkdir -p "$work/annual"
R7H6_E1_CASE=e2-steam R7H6_E1_OUTPUT="$work/annual" R7H6_E3B_AREA=1 dotnet "$work/probe-bin/IVANCALC.Eaw.R7H3.Topology.Tests.dll" | tee "$work/annual.log"
python3 scripts/AUDIT_WP23_R7H6_E5D1_REPORTING.py "$work/reporting-pair/reference.zip" "$work/reporting-pair/held.zip" "$work/annual/e2-steam.physical.zip" | tee "$work/reporting-audit.jsonl"
