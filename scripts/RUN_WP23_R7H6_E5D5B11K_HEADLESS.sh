#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD
E=$(realpath -m "${1:?Usage: launcher NEW_EVIDENCE_DIRECTORY}")
if [[ -e "$E" ]]; then echo 'Evidence directory must not exist' >&2; exit 1; fi
mkdir -p "$E"
# Do not inherit switches from a prior campaign.
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
cfg=$root/scripts/E5B1_NuGet.config
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$E/build.log" 2>&1
exe=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
[[ -f "$exe" ]]
run(){ local name="$1"; shift; local rc=0; "$@" >"$E/$name.log" 2>&1 || rc=$?; echo "$rc" >"$E/$name.exit"; [[ "$rc" == 2 ]]; }
for sink in legacy monthly interval; do
  for buf in hp boiler; do
    run "$buf-$sink" env E5D5B11G_MODE="$buf-buffer-rated-dhw" E5D5B11J_SINK="$sink" E5D5B11K_AUDIT=1 dotnet "$exe" "$root" "$E/$buf-$sink" &
    if [[ "$buf" == hp ]]; then pid1=$!; else pid2=$!; fi
  done
  wait "$pid1"; wait "$pid2"
done
run default dotnet "$exe" "$root" "$E/default" &
pid=$!
dotnet run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests -c Release -p:RestoreConfigFile="$cfg" >"$E/phase54.log" 2>&1
wait "$pid"
python3 scripts/AUDIT_WP23_R7H6_E5D5B11K.py "$root" "$E" | tee "$E/audit.log"
