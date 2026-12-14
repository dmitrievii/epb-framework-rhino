#!/usr/bin/env bash
# Reproduce D8 targeted qualification using a compiled R7H3 test assembly.
# Set DOTNET_EXE, TEST_DLL and EVIDENCE_DIR to local paths.
set -uo pipefail
E=${EVIDENCE_DIR:-/mnt/data/e4e3d8_evidence}; D=${DOTNET_EXE:-/mnt/data/dotnet/dotnet}; B=${TEST_DLL:-/mnt/data/e4e3d8_bin/IVANCALC.Eaw.R7H3.Topology.Tests.dll}
mode=${1:?case}; duration=${2:-168}; width=${3:-0.5}; surfacezones=${4:-1}; prolonged=${5:-0}; moisture=${6:-$([[ $prolonged == 1 ]] && echo 24 || echo 6)}
mkdir -p "$E"; export DOTNET_PROCESSOR_COUNT=4
case "$mode" in original_*|extended_*) export R7H6_E4E3D8_BULK=1;; *) unset R7H6_E4E3D8_BULK;; esac
unset R7H6_E4E2B_DISK R7H6_E4E2C_BINARY R7H6_E4E3D6_ITERATIONS R7H6_E4E3D6_RELAXATION R7H6_E4E3D4_MULTI_FREEZE R7H6_E4E3D5_MIXED R7H6_E4E1_OUTPUT
if [[ $mode == direct ]]; then
  export R7H6_E4E3C_PROBE=1 R7H6_E4E3D2_PROBE=1 R7H6_E4E3D3_PROBE=1 R7H6_E4E3D5_PROBE=1 R7H6_E4E3D7_PROBE=1 R7H6_E4E3D8_PROBE=1
else
  export R7H6_E4E3B_SEASONAL=1 R7H6_E4E3B_RETURN_TO_WINTER=1 R7H6_E4E3_ZONES=48 R7H6_E4E1_HOURS="$duration" R7H6_E4E3C_DRAIN=1 R7H6_E4E3D3_FROST=1 R7H6_E4E3C_FROST_SUBZERO=1 R7H6_E4E3D_PREHEAT=1 R7H6_E4E3D2_PREDICTIVE=1 R7H6_E4E3D6_INTERVAL="$width" R7H6_E4E3D6_SURFACE_ZONES="$surfacezones" R7H6_E4E3D6_PROLONGED="$prolonged" R7H6_E4E3D7_MOISTURE_HOURS="$moisture" R7H6_E4E1_OUTPUT="$E/$mode.json"
  if [[ $mode != legacy ]]; then export R7H6_E4E3D4_MULTI_FREEZE=1 R7H6_E4E3D5_MIXED=1; fi
  if [[ $mode == *disk ]]; then mkdir -p "$E/spool"; export R7H6_E4E2B_DISK="$E/spool" R7H6_E4E2C_BINARY=1; fi
fi
ulimit -c 0
"$D" "$B" > "$E/$mode.log" 2>&1; rc=$?; echo $rc > "$E/$mode.exit"; exit $rc
