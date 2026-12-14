#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"
work="${1:-$(mktemp -d -t e5d2-XXXXXXXX)}"
mkdir -p "$work"; work="$(cd "$work" && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
dotnet run --disable-build-servers --project tests/IVANCALC.Eaw.H5050.Validation.Tests -c Release -p:RestoreConfigFile="$cfg" | tee "$work/factor-tests.log"
dotnet run --disable-build-servers --project tools/IVANCALC.Eaw.H5050.IntegratedCrossStandardValidation -c Release -p:RestoreConfigFile="$cfg" -- "$root" "$work/monthly-probe" --external-monthly-probe | tee "$work/monthly-probe.log"
# Preserve nonzero national validation status rather than hiding source holds.
set +e
dotnet run --disable-build-servers --project tools/IVANCALC.Eaw.H5050.ExecutionCensusValidation -c Release -p:RestoreConfigFile="$cfg" -- "$root" "$work/census" | tee "$work/census.log"
census_exit=${PIPESTATUS[0]}
set -e
printf '%s\n' "$census_exit" > "$work/census.exit"
python3 scripts/AUDIT_WP23_R7H6_E5D2_CENSUS.py "$work/census/h5050-phase3.33-execution-census.json" | tee "$work/census-independent-audit.json"
dotnet build-server shutdown
bash scripts/RUN_WP23_R7H6_E5C4_HEADLESS.sh "$work/physical"
exit "$census_exit"
