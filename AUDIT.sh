#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
python3 build/package.py
python3 tools/clean_d/verify.py
python3 tools/clean_d2/verify.py
python3 tools/clean_b2/verify_migration.py "$@"
