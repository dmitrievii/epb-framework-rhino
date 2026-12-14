#!/usr/bin/env bash
set -euo pipefail
if [ "$#" -lt 2 ] || [ "$#" -gt 3 ]; then echo 'Usage: launcher B12M_EVIDENCE.zip NEW_OUTPUT_DIR [ORIGINAL_PDF_DIR]' >&2; exit 64; fi
root=$(cd "$(dirname "$0")/.." && pwd)
mkdir -p "$2"
if [ -n "$(ls -A "$2")" ]; then echo 'Output directory must be empty' >&2; exit 64; fi
python3 "$root/scripts/AUDIT_WP23_R7H6_E5D5B12N.py" "$1" "$2"
if [ "$#" -eq 3 ]; then python3 "$root/scripts/VERIFY_WP23_R7H6_E5D5B12N_SOURCES.py" "$3" "$2"; fi
