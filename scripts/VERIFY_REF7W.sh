#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}")
bash scripts/VERIFY_REF7V.sh "$W"
grep '^REF7W' "$W/authoring-test.log"
