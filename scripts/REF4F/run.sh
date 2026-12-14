#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); out=$(realpath -m "${2:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must be new' >&2; exit 1; }; mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
python3 -c 'import numpy, scipy'
bash scripts/REF2/run.sh "$validation" "$out/REF2_Replay" >"$out/replay.log" 2>&1
p=tests/IVANCALC.Eaw.REF4F.Ownership.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/ownership-build.log" 2>&1
dotnet "$(find "$p/bin" -name "$(basename "$p").dll" -path '*/Release/net8.0/*' -print -quit)" "$out/REF2_Replay" >"$out/monthly.csv" 2>"$out/ownership.log"
python3 scripts/REF4F/replay_service_boundaries.py "$out/REF2_Replay" "$out" >"$out/service-boundaries.log"
python3 scripts/REF4F/reconcile_carriers.py "$root" "$out/REF2_Replay" "$out/monthly.csv" "$out/solar_boiler_monthly.csv" "$out" | tee "$out/reconciliation.log"
echo 'REF4F: non-posting service ownership qualification complete; normative admission HOLD.'
