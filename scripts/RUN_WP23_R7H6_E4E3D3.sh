#!/bin/bash
set -u
E=${EVIDENCE_DIR:?Set EVIDENCE_DIR}; B=${TEST_DLL:?Set TEST_DLL}; D=${DOTNET_EXE:-dotnet}; mkdir -p "$E"
export DOTNET_PROCESSOR_COUNT=4 R7H6_E4E3C_PROBE=1 R7H6_E4E3D2_PROBE=1 R7H6_E4E3D3_PROBE=1
if [[ "$1" != direct ]]; then
 export R7H6_E4E3B_SEASONAL=1 R7H6_E4E3B_RETURN_TO_WINTER=1 R7H6_E4E3_ZONES=48 R7H6_E4E1_HOURS=168 R7H6_E4E3C_DRAIN=1 R7H6_E4E1_OUTPUT=$E/$1.json
 case "$1" in frost*) export R7H6_E4E3D3_FROST=1 R7H6_E4E3C_FROST_SUBZERO=1 R7H6_E4E3D_PREHEAT=1;; esac
 case "$1" in *disk) mkdir -p "$E/spool"; export R7H6_E4E2B_DISK=$E/spool R7H6_E4E2C_BINARY=1;; esac
 case "$1" in predictive*|frost_surface*) export R7H6_E4E3D2_PREDICTIVE=1;; esac
 case "$1" in cold*) export R7H6_E4E3C_FROST_SUBZERO=1 R7H6_E4E3C_FROST_BYPASS=1 R7H6_E4E3D_PREHEAT=1;; esac
fi
ulimit -c 0
"$D" "$B" >"$E/$1.log" 2>&1; echo $? >"$E/$1.exit"
