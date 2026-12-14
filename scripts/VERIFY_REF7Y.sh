#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}")
bash scripts/VERIFY_REF7X.sh "$W"
grep '^REF7Y' "$W/authoring-test.log"
grep -Fx 'REF7Y posted solar checks PASS 74/74' "$W/authoring-test.log"
grep -Fx 'REF7Y source-resolved boundary checks PASS 125/125' "$W/authoring-test.log"
