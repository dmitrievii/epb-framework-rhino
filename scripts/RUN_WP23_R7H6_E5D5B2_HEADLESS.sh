#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."; root="$PWD"
ev="$(realpath -m "${1:?empty output directory required}")"; parent="$(realpath "${2:?extracted E5D5A5 evidence directory required}")"
mkdir -p "$ev"; [[ -z "$(ls -A "$ev")" ]] || { echo 'Evidence directory must be empty'; exit 1; }
# The historical independent oracle lock is unavailable. These are explicitly frozen A5 *calculation receipts*, not a replacement oracle lock.
(cd "$parent"; sha256sum --check <<'LOCK'
8fb34007ef38f6ae9abaa65ee75edc4e308fa58fe3008b91367e0f265187ff75  e5d5a3.json
e6c9f20a58acc2e7bc76f808083d8720167c8c307172874da6d4ecf3d806d3fc  e5d5a4.json
c4ae9d15cf199e7728afd9dc372388f6e06e123a1ce00cee26c229fb68c7e5d5  e5d5a5.json
LOCK
) > "$ev/frozen_parent.log"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
p=tests/IVANCALC.Eaw.H5057H5058.Validation.Tests
dotnet build "$p" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" > "$ev/build.log" 2>&1
dll=$(find "$p/bin" -path '*/Release/net8.0/*' -name 'IVANCALC.Eaw.H5057H5058.Validation.Tests.dll' -print -quit); [[ -f "$dll" ]]
# Reset optional inherited traces and strict gate: this campaign intentionally tests diagnostic, non-posting boundaries.
for v in E5D4B_TARGETED E5D4B2_TARGETED E5D4B3_TARGETED E5D5A_TRACE E5D5A2_TRACE E5D5A3_TRACE E5D5A4_TRACE E5D5A5_TRACE H5057_H5058_NUMERICAL_CLOSURE; do unset "$v"; done
env E5D5A_CALENDAR_GAINS=1 E5D5A2_PRE2025_DHW=1 E5D5B_TRACE=1 E5D5B2_TRACE=1 E5D5B_PARENT_EVIDENCE="$parent" E5D4B_EVIDENCE_DIR="$ev" dotnet "$dll" > "$ev/run.log" 2>&1
for mode in default mode1; do
  f=0; [[ $mode == mode1 ]] && f=1
  mkdir "$ev/$mode"; rc=0
  env E5D5A_CALENDAR_GAINS="$f" E5D5A2_PRE2025_DHW="$f" E5D5B_TRACE=0 E5D5B2_TRACE=0 H5057_H5058_NUMERICAL_CLOSURE=1 E5D4B_EVIDENCE_DIR="$ev/$mode" dotnet "$dll" > "$ev/$mode/run.log" 2>&1 || rc=$?
  echo "$rc" > "$ev/$mode/exit"; [[ $rc == 1 ]]
done
python3 scripts/AUDIT_WP23_R7H6_E5D5B2.py "$root" "$ev" "$parent" | tee "$ev/audit.log"
