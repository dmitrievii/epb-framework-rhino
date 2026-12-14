#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
# Includes Stage J, I/H/G/F/E, EN 16798-7 C, R15 and strict cold-load.
bash scripts/RUN_EN16798_5_1_STAGE_J_OFFLINE.sh
