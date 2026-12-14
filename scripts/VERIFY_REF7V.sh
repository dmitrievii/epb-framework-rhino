#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}")
bash scripts/VERIFY_REF7U.sh "$W"
grep '^REF7V' "$W/authoring-test.log"
grep '^REF7V' "$W/IVANCALC.Eaw.EN15316Part5Stage6C7.Tests.log"
