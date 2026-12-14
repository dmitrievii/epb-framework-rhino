#!/usr/bin/env bash
# Reproducible focused H5056 verification. Exit 2 is an explicit normative HOLD.
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"
work="${1:-$(mktemp -d -t e5d4a-XXXXXXXX)}"
mkdir -p "$work"; work="$(cd "$work" && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
for project in tests/IVANCALC.Eaw.H5056.E5D4A.Tests tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; do
  dotnet build "$project" -c Release --disable-build-servers -m:2 -p:UseSharedCompilation=false -p:RestoreConfigFile="$cfg" -o "$work/$(basename "$project")" | tee "$work/$(basename "$project").build.log"
done
dotnet "$work/IVANCALC.Eaw.H5056.E5D4A.Tests/IVANCALC.Eaw.H5056.E5D4A.Tests.dll" "$root" | tee "$work/storage.log"
set +e
dotnet "$work/IVANCALC.Eaw.H5056.Phase510FinalRecertification/IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll" "$root" "$work/census" | tee "$work/census.log"
status=${PIPESTATUS[0]}
set -e
printf '%s\n' "$status" > "$work/census.exit"
if [[ "$status" != 0 && "$status" != 2 ]]; then exit "$status"; fi
python3 scripts/AUDIT_WP23_R7H6_E5D4A_ORACLE.py "$work/census" | tee "$work/oracle-audit.json"
dotnet build-server shutdown
bash scripts/RUN_WP23_R7H6_E5C4_HEADLESS.sh "$work/physical"
exit "$status"
