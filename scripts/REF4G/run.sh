#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
root=$PWD; validation=$(realpath "${1:?Validation directory}"); installation=$(realpath "${2:?Reference installation ZIP}"); previous=$(realpath "${3:?REF4F fresh replay directory}"); out=$(realpath -m "${4:?New evidence directory}")
[[ ! -e "$out" ]] || { echo 'Output directory must be new' >&2; exit 1; }; mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
bash scripts/REF2/run.sh "$validation" "$out/REF2_Replay" >"$out/replay.log" 2>&1
p=tests/IVANCALC.Eaw.REF4G.Frequency.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/frequency-build.log" 2>&1
dotnet "$(find "$p/bin" -name "$(basename "$p").dll" -path '*/Release/net8.0/*' -print -quit)" "$root" >"$out/compiled-frequency.csv" 2>"$out/frequency-tests.log"
python3 scripts/REF4G/inspect_frequency_binary.py "$installation" "$out" >"$out/binary.log"
python3 scripts/REF4G/audit_frequency.py "$installation" "$out/REF2_Replay" "$previous" "$out" | tee "$out/frequency-audit.log"
echo 'REF4G non-posting frequency and dispatch qualification complete; normative admission HOLD.'
