#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"
work="${1:-$(mktemp -d -t e5c4-headless-XXXXXXXX)}"
mkdir -p "$work"
work="$(cd "$work" && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
# Use an existing stable .NET 8 SDK; no network restore is required for this headless lane.
dotnet build --disable-build-servers tests/IVANCALC.Eaw.R7H6.E5B3.Authoring.Tests/E5B3.Tests.csproj -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseAppHost=false -p:UseSharedCompilation=false -p:Platform=AnyCPU -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" -o "$work/build" | tee "$work/build.log"
dotnet "$work/build/E5B3.Tests.dll" | tee "$work/authoring.log"
python3 scripts/PREPARE_WP23_R7H6_E5C4_TEST.py "$work/build" "$work/probe"
dotnet build --disable-build-servers "$work/probe/probe.csproj" -c Release -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" -o "$work/probe-bin" | tee "$work/probe-build.log"
probe="$work/probe-bin/IVANCALC.Eaw.R7H3.Topology.Tests.dll"
R7H6_E5C2_PROBE=1 R7H6_E5C3_PROBE=1 R7H6_E5C4_PROBE=1 dotnet "$probe" | tee "$work/e5c4.log"
R7H6_E5C1_PROBE=1 dotnet "$probe" | tee "$work/e5c1.log"
R7H6_E4E3C_PROBE=1 R7H6_E4E3D2_PROBE=1 R7H6_E4E3D3_PROBE=1 R7H6_E4E3D5_PROBE=1 R7H6_E4E3D7_PROBE=1 R7H6_E4E3D8_PROBE=1 dotnet "$probe" | tee "$work/regression.log"
printf 'Evidence: %s\n' "$work"
