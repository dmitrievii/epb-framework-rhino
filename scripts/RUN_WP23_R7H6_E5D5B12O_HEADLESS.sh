#!/usr/bin/env bash
set -euo pipefail
if [ "$#" -lt 3 ] || [ "$#" -gt 4 ]; then echo 'Usage: launcher B12N_SOURCE.zip B12M_EVIDENCE.zip NEW_OUTPUT_DIR [ORIGINAL_PDF_DIR]' >&2; exit 64; fi
root=$(cd "$(dirname "$0")/.." && pwd)
mkdir -p "$3"
if [ -n "$(ls -A "$3")" ]; then echo 'Output directory must be empty' >&2; exit 64; fi
args=("$1" "$2" "$3"); if [ "$#" -eq 4 ]; then args+=(--norms "$4"); fi
python3 "$root/scripts/AUDIT_WP23_R7H6_E5D5B12O.py" "${args[@]}"
