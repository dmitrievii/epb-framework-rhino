#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"
work="${1:-$(mktemp -d -t e5d3-XXXXXXXX)}"
mkdir -p "$work"; work="$(cd "$work" && pwd)"
cfg="$root/scripts/E5B1_NuGet.config"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet run --disable-build-servers --project tests/IVANCALC.Eaw.H5050.Validation.Tests -c Release -p:RestoreConfigFile="$cfg" | tee "$work/factor-tests.log"
for edition in 2026 2025; do
  args=(); if [[ "$edition" == 2025 ]]; then args+=(--oracle-2025); fi
  set +e
  dotnet run --disable-build-servers --project tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation -c Release -p:RestoreConfigFile="$cfg" -- "$root" "$work/census$edition" "${args[@]}" | tee "$work/census$edition.log"
  status=${PIPESTATUS[0]}
  set -e
  printf '%s\n' "$status" > "$work/census$edition.exit"
done
python3 scripts/AUDIT_WP23_R7H6_E5D3_EDITIONS.py "$work/census2025/h5050-phase3.33-execution-census.json" "$work/census2026/h5050-phase3.33-execution-census.json" | tee "$work/edition-audit.json"
dotnet build-server shutdown
bash scripts/RUN_WP23_R7H6_E5C4_HEADLESS.sh "$work/physical"
exit "$(cat "$work/census2026.exit")"
