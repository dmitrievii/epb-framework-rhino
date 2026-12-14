#!/usr/bin/env bash
# Exit 2 denotes a normative hold, not a compile/test failure.
set -euo pipefail
cd "$(dirname "$0")/.."
root="$PWD"; work="${1:-$(mktemp -d -t e5d4a2-XXXXXXXX)}"; mkdir -p "$work"; work="$(cd "$work" && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cfg="$root/scripts/E5B1_NuGet.config"
for p in tests/IVANCALC.Eaw.H5056.E5D4A2.Tests tools/IVANCALC.Eaw.H5056.Phase510FinalRecertification; do
  dotnet build "$p" -c Release --disable-build-servers -m:2 -p:UseSharedCompilation=false -p:RestoreConfigFile="$cfg" -o "$work/$(basename "$p")" | tee "$work/$(basename "$p").build.log"
done
dotnet "$work/IVANCALC.Eaw.H5056.E5D4A2.Tests/IVANCALC.Eaw.H5056.E5D4A2.Tests.dll" "$root" | tee "$work/storage-test.log"
exe="$work/IVANCALC.Eaw.H5056.Phase510FinalRecertification/IVANCALC.Eaw.H5056.Phase510FinalRecertification.dll"
for kind in census legacy-fixture-census; do
  extra=(); [[ "$kind" == census ]] || extra=(--legacy-gas-count)
  set +e
  dotnet "$exe" "$root" "$work/$kind" "${extra[@]}" | tee "$work/$kind.log"
  status=${PIPESTATUS[0]}
  set -e
  printf '%s\n' "$status" > "$work/$kind.exit"
  [[ "$status" == 0 || "$status" == 2 ]] || exit "$status"
done
python3 scripts/AUDIT_WP23_R7H6_E5D4A_ORACLE.py "$work/census" | tee "$work/oracle-audit.json"
python3 scripts/AUDIT_WP23_R7H6_E5D4A2_GAS.py "$work/census" | tee "$work/gas-audit.json"
dotnet build-server shutdown
bash scripts/RUN_WP23_R7H6_E5C4_HEADLESS.sh "$work/physical"
exit "$(cat "$work/census.exit")"
