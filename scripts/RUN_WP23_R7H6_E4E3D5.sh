#!/usr/bin/env bash
set -uo pipefail
E=${EVIDENCE_DIR:-/mnt/data/e4e3d5_evidence}; D=${DOTNET_EXE:-/mnt/data/dotnet/dotnet}; B=${TEST_DLL:-/mnt/data/e4e3d5_bin/IVANCALC.Eaw.R7H3.Topology.Tests.dll}; mode=$1
mkdir -p "$E"; export DOTNET_PROCESSOR_COUNT=4 R7H6_E4E3B_SEASONAL=1 R7H6_E4E3B_RETURN_TO_WINTER=1 R7H6_E4E3_ZONES=48 R7H6_E4E1_HOURS=168 R7H6_E4E3C_DRAIN=1 R7H6_E4E3D3_FROST=1 R7H6_E4E3C_FROST_SUBZERO=1 R7H6_E4E3D_PREHEAT=1 R7H6_E4E3D2_PREDICTIVE=1 R7H6_E4E1_OUTPUT="$E/$mode.json"
unset R7H6_E4E2B_DISK R7H6_E4E2C_BINARY R7H6_E4E3D4_MULTI_FREEZE R7H6_E4E3D5_MIXED
if [[ $mode != legacy ]]; then export R7H6_E4E3D4_MULTI_FREEZE=1 R7H6_E4E3D5_MIXED=1; fi
if [[ $mode == *disk ]]; then mkdir -p "$E/spool"; export R7H6_E4E2B_DISK="$E/spool" R7H6_E4E2C_BINARY=1; fi
ulimit -c 0
"$D" "$B" > "$E/$mode.log" 2>&1; rc=$?; echo $rc > "$E/$mode.exit"; exit $rc
