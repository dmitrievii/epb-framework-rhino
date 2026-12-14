#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}")
bash scripts/VERIFY_REF7T.sh "$W"
grep '^REF7U_' "$W/IVANCALC.Eaw.EN15316Part5Stage6C7.Tests.log"
