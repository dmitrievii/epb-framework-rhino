#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output must be new' >&2; exit 1; }; mkdir -p "$out"
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; q=tools/IVANCALC.Eaw.REF2.ScenarioRunner; cfg="$root/scripts/E5B1_NuGet.config"
for project in "$p" "$q" tests/IVANCALC.Eaw.H5056.Phase54.Tests tests/IVANCALC.Eaw.H5050.B12Z.Tests; do dotnet build "$project" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$out/$(basename "$project").build.log" 2>&1; done
locate(){ find "$1/bin" -name "$(basename "$1").dll" -path '*/Release/net8.0/*' -print -quit; }
dotnet "$(locate "$q")" "$root" "$(locate "$p")" "$out/runs" >"$out/scenario-runner.log"
for project in tests/IVANCALC.Eaw.H5056.Phase54.Tests tests/IVANCALC.Eaw.H5050.B12Z.Tests; do dotnet "$(locate "$project")" >"$out/$(basename "$project").log" 2>&1; done
python3 scripts/REF2/audit.py "$root" "$out/runs" "$validation" "$out/audit" | tee "$out/audit.log"
echo 'REF2: independent targeted execution and audit PASS; admission HOLD'
