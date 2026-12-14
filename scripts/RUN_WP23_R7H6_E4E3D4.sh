#!/usr/bin/env bash
# Run each case in a fresh directory, one at a time for controlled timings.
set -uo pipefail
D=${DOTNET_EXE:-dotnet}; B=${TEST_DLL:?Set TEST_DLL to focused R7H3 test DLL}; E=${EVIDENCE_DIR:?Set EVIDENCE_DIR}; mode=${1:?annual_ram, annual_disk, final_week, multi_freeze, multi_freeze_frost_only, native_ram, native_disk, legacy or direct}
mkdir -p "$E"
export DOTNET_PROCESSOR_COUNT=${DOTNET_PROCESSOR_COUNT:-4}
unset R7H6_E4E2B_DISK R7H6_E4E2C_BINARY R7H6_E4E3D4_MULTI_FREEZE R7H6_E4E3D2_PREDICTIVE R7H6_E1_CASE R7H6_E4E1_OUTPUT R7H6_E3B_AREA
case "$mode" in
 native_ram|native_disk|legacy)
   export R7H6_E1_CASE=e4e3d4-phase R7H6_E1_OUTPUT="$E/$mode" R7H6_E3B_AREA=1; mkdir -p "$R7H6_E1_OUTPUT";
   if [[ $mode == legacy ]]; then export R7H6_E1_CASE=heating; unset R7H6_E3B_AREA; fi
   if [[ $mode == native_disk ]]; then mkdir -p "$E/native_spool"; export R7H6_E4E2B_DISK="$E/native_spool" R7H6_E4E2C_BINARY=1; fi
   "$D" "$B" > "$R7H6_E1_OUTPUT/run.log" 2>&1; rc=$?; echo $rc > "$R7H6_E1_OUTPUT/exit"; exit $rc;;
 direct) export R7H6_E4E3C_PROBE=1 R7H6_E4E3D2_PROBE=1 R7H6_E4E3D3_PROBE=1;;
 annual_ram|annual_disk|final_week|multi_freeze|multi_freeze_frost_only)
   export R7H6_E4E3B_SEASONAL=1 R7H6_E4E3B_RETURN_TO_WINTER=1 R7H6_E4E3_ZONES=48 R7H6_E4E1_HOURS=168 R7H6_E4E3C_DRAIN=1 R7H6_E4E3D3_FROST=1 R7H6_E4E3C_FROST_SUBZERO=1 R7H6_E4E3D_PREHEAT=1 R7H6_E4E3D2_PREDICTIVE=1 R7H6_E4E1_OUTPUT="$E/$mode.json"
   if [[ $mode == annual* ]]; then export R7H6_E4E1_HOURS=8760; fi
   if [[ $mode == annual_disk ]]; then mkdir -p "$E/spool"; export R7H6_E4E2B_DISK="$E/spool" R7H6_E4E2C_BINARY=1; fi
   if [[ $mode == multi_freeze* ]]; then export R7H6_E4E3D4_MULTI_FREEZE=1; fi
   if [[ $mode == multi_freeze_frost_only ]]; then unset R7H6_E4E3D2_PREDICTIVE; fi;;
 *) echo "Unknown mode: $mode" >&2; exit 2;;
esac
ulimit -c 0
"$D" "$B" > "$E/$mode.log" 2>&1; rc=$?; echo $rc > "$E/$mode.exit"; exit $rc
