#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must be new' >&2; exit 1; }; mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
flags=(-c Release -p:UseAppHost=false -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true -p:UseSharedCompilation=false -p:Platform=AnyCPU)
dotnet --info > "$out/dotnet-info.log"
for spec in 'IVANCALC.Eaw.R7C.Generation.Tests/R7C.Tests.csproj|R7C.Tests.dll|generation' 'IVANCALC.Eaw.R7H3.Topology.Tests/R7H3.Tests.csproj|IVANCALC.Eaw.R7H3.Topology.Tests.dll|topology' 'IVANCALC.Eaw.R7H6.E5B3.Authoring.Tests/E5B3.Tests.csproj|E5B3.Tests.dll|authoring'; do
 IFS='|' read -r project assembly label <<< "$spec"
 dotnet build "tests/$project" "${flags[@]}" -o "$out/build-$label" > "$out/$label-build.log" 2>&1
 dotnet "$out/build-$label/$assembly" > "$out/$label.log" 2>&1
done
args=("$validation" "$out/normative"); if [[ $# -ge 3 ]]; then args+=("$3"); fi; if [[ $# -ge 4 ]]; then args+=("$4"); fi
bash scripts/REF3B/run.sh "${args[@]}" | tee "$out/normative-run.log"
echo 'REF3D checks complete; normative admission remains HOLD.'
