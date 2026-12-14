#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
root=$PWD; out=$(realpath -m "${1:?new evidence directory required}")
[[ ! -e "$out" ]] || { echo 'Output directory must not exist' >&2; exit 1; }
mkdir -p "$out"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
while IFS='=' read -r name _; do [[ "$name" != E5D5* ]] || unset "$name"; done < <(env)
python3 scripts/AUDIT_WP23_R7H6_E5D5B12Q.py "$out" >"$out/reference-audit.log"
for n in IVANCALC.Eaw.H5056.B12Q.Tests IVANCALC.Eaw.H5056.Phase58.Tests IVANCALC.Eaw.H5056.E5D4C3.Tests IVANCALC.Eaw.Stage6G3R1.HourlyElectricalDispatch.Tests IVANCALC.Eaw.H5056.Phase54.Tests IVANCALC.Epb.EN15316Part44Stage6D2.Tests; do
  dotnet build "tests/$n" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/$n.build.log" 2>&1
  dll=$(find "tests/$n/bin" -name "$n.dll" -path '*/Release/net8.0/*' -print -quit)
  dotnet "$dll" "$out/$n.json" >"$out/$n.run.log" 2>&1
done
# Separate optional full censuses; their nonzero exit codes represent explicit source holds.
if [[ ${2:-} == --census ]]; then
  for n in IVANCALC.Eaw.H5056.Phase510FinalRecertification IVANCALC.Eaw.H5050.ExecutionCensusValidation; do
    dotnet build "tools/$n" -c Release -m:4 -p:RestoreConfigFile="$root/scripts/E5B1_NuGet.config" >"$out/$n.build.log" 2>&1
    dll=$(find "tools/$n/bin" -name "$n.dll" -path '*/Release/net8.0/*' -print -quit)
    rc=0; dotnet "$dll" "$root" "$out/$n" >"$out/$n.run.log" 2>&1 || rc=$?
    case $n in *Phase510*) [[ $rc == 2 ]];; *) [[ $rc == 1 ]];; esac
  done
fi
