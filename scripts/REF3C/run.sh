#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must be new' >&2; exit 1; }; mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
flags=(-c Release -p:UseAppHost=false -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config")
headless=(-p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -p:Platform=AnyCPU)
dotnet --info >"$out/dotnet-info.log"
dotnet build tests/IVANCALC.Eaw.REF3C.Equipment.Tests/REF3C.Equipment.Tests.csproj "${flags[@]}" -o "$out/build-equipment" >"$out/equipment-build.log" 2>&1
dotnet "$out/build-equipment/REF3C.Equipment.Tests.dll" "$root" >"$out/equipment.csv" 2>"$out/equipment.log"
dotnet build tests/IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj "${flags[@]}" "${headless[@]}" -o "$out/build-topology" >"$out/topology-tests-build.log" 2>&1
dotnet "$out/build-topology/IVANCALC.Eaw.R7H3.Topology.Tests.dll" >"$out/topology-tests.log" 2>&1
dotnet build tests/IVANCALC.Eaw.R7H6.E5B3.Authoring.Tests/E5B3.Tests.csproj "${flags[@]}" "${headless[@]}" -o "$out/build-authoring" >"$out/authoring-build.log" 2>&1
dotnet "$out/build-authoring/E5B3.Tests.dll" >"$out/authoring.log" 2>&1
args=("$validation" "$out/normative"); if [[ $# -ge 3 ]]; then args+=("$3"); fi; if [[ $# -ge 4 ]]; then args+=("$4"); fi
bash scripts/REF3B/run.sh "${args[@]}" | tee "$out/normative-run.log"
echo 'REF3C checks complete; normative admission remains HOLD.'
