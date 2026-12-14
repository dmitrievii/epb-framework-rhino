#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
# Reset historical diagnostic switches. Keep the immutable oracle and parent default route.
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
cfg="$root/scripts/E5B1_NuGet.config"
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$ev/build.log" 2>&1
exe=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
run(){ local name="$1"; shift; local rc=0; "$@" >"$ev/$name.log" 2>&1 || rc=$?; echo "$rc" >"$ev/$name.exit"; [[ "$rc" == 2 ]]; }
for sink in legacy monthly interval; do
  for buf in hp boiler; do
    run "$buf-$sink" env E5D5B11G_MODE="$buf-buffer-rated-dhw" E5D5B11J_SINK="$sink" dotnet "$exe" "$root" "$ev/$buf-$sink"
  done
  for kw in 12 8; do
    args=(); [[ "$kw" != 8 ]] || args=(--b11i-t48-declared-rating)
    run "ref-$kw-$sink" env E5D5B11D_REFERENCE=cross-class E5D5B11J_SINK="$sink" dotnet "$exe" "$root" "$ev/ref-$kw-$sink" --b11i-t48-max-shared-reference "${args[@]}"
  done
done
run default dotnet "$exe" "$root" "$ev/default"
dotnet run --project tests/IVANCALC.Eaw.H5056.Phase54.Tests -c Release -p:RestoreConfigFile="$cfg" >"$ev/phase54.log" 2>&1
python3 scripts/AUDIT_WP23_R7H6_E5D5B11J.py "$root" "$ev" | tee "$ev/audit.log"
