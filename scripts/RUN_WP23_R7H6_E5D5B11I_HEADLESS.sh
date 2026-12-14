#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty evidence directory}")"; mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]]
export DOTNET_CLI_TELEMETRY_OPTOUT=1 E5D5B10_AUDIT=1
unset E5D5B3_MODE E5D5B7E_EXACT_FIXTURE_NAT E5D5B7H_SHARED_PUMP E5D5B7I_MODE E5D5B8A_MODE E5D5B5_TRACE E5D5B9_MODE E5D5B10A_PERIOD E5D5B10D_ANNEX E5D5B10G_NAT E5D5B10H_TOPOLOGY E5D5B11A_MODE E5D5B11D_REFERENCE E5D5B11G_MODE
bash scripts/RUN_WP23_R7H6_E5D5B11H_HEADLESS.sh "$ev/parent" >"$ev/parent_launcher.log" 2>&1
cfg="$root/scripts/E5B1_NuGet.config"; d=tools/IVANCALC.Eaw.H5056.B11IDiagnostics; p=tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification
dotnet build "$d" -c Release -m:4 -p:RestoreConfigFile="$cfg" >"$ev/build.log" 2>&1
dexe=$(find "$d/bin" -name IVANCALC.Eaw.H5056.B11IDiagnostics.dll -path '*/Release/net8.0/*' -print -quit)
exe=$(find "$p/bin" -name IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll -path '*/Release/net8.0/*' -print -quit)
dotnet "$dexe" "$ev/parent" "$root" "$ev" | tee "$ev/run.log"
python3 scripts/AUDIT_WP23_R7H6_E5D5B11I.py "$root" "$ev/parent" "$ev" | tee "$ev/audit.log"
for kw in 12 8; do
  args=(); [[ "$kw" != 8 ]] || args=(--b11i-t48-declared-rating)
  rc=0; E5D5B11D_REFERENCE=cross-class dotnet "$exe" "$root" "$ev/max-reference-$kw" --b11i-t48-max-shared-reference "${args[@]}" >"$ev/max-reference-$kw.log" 2>&1 || rc=$?
  echo "$rc" >"$ev/max-reference-$kw.exit"; [[ "$rc" == 2 ]]
done
python3 scripts/AUDIT_WP23_R7H6_E5D5B11I_REFERENCE.py "$root" "$ev" | tee "$ev/reference_audit.log"
