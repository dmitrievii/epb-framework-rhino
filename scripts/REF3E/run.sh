#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must be new' >&2; exit 1; }; mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
flags=(-c Release -p:UseAppHost=false -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -p:Platform=AnyCPU)
dotnet build tests/IVANCALC.Eaw.REF3E.Equipment.Tests/Equipment.Tests.csproj "${flags[@]}" -o "$out/build-equipment" > "$out/equipment-build.log" 2>&1
dotnet "$out/build-equipment/Equipment.Tests.dll" | tee "$out/equipment.log"
args=("$validation" "$out/regression"); if [[ $# -ge 3 ]]; then args+=("$3"); fi; if [[ $# -ge 4 ]]; then args+=("$4"); fi
bash scripts/REF3D/run.sh "${args[@]}"
