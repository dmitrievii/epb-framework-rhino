#!/usr/bin/env bash
set -uo pipefail
E=${EVIDENCE_DIR:-/mnt/data/e4e3d8_evidence}; D=${DOTNET_EXE:-/mnt/data/dotnet/dotnet}; B=${TEST_DLL:-/mnt/data/e4e3d8_nativebin/IVANCALC.Eaw.R7H3.Topology.Tests.dll}; mode=$1
export DOTNET_PROCESSOR_COUNT=4 R7H6_E1_CASE=e4e3d4-phase R7H6_E1_OUTPUT="$E/$mode" R7H6_E3B_AREA=1 R7H6_E4E3D5_MIXED=1 R7H6_E4E3D8_NATIVE_BULK=1
unset R7H6_E4E2B_DISK R7H6_E4E2C_BINARY R7H6_E4E1_OUTPUT
mkdir -p "$R7H6_E1_OUTPUT"; if [[ $mode == *disk ]]; then mkdir -p "$E/native_spool"; export R7H6_E4E2B_DISK="$E/native_spool" R7H6_E4E2C_BINARY=1; fi
ulimit -c 0
"$D" "$B" > "$R7H6_E1_OUTPUT/run.log" 2>&1; rc=$?; echo "$rc" > "$R7H6_E1_OUTPUT/exit"; exit "$rc"
