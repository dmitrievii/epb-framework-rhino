#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
W=$(realpath -m "${1:?output directory}")
bash scripts/VERIFY_REF7W.sh "$W"
grep '^REF7X' "$W/authoring-test.log"
grep -Fx 'REF7X temperature and room recovery checks PASS 476/476' "$W/authoring-test.log"
grep -Fx 'REF7X separate solar checks PASS 78/78' "$W/authoring-test.log"
