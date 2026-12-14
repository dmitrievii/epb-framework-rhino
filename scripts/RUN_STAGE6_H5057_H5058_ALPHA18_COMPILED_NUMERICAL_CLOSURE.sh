#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
command -v dotnet >/dev/null || { echo 'ERROR: .NET SDK not found on PATH.' >&2; exit 10; }
dotnet --info
export H5057_H5058_NUMERICAL_CLOSURE=1
dotnet build tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj -c Release
dotnet run --project tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/IVANCALC.Eaw.H5057H5058.Validation.Tests.csproj -c Release
python3 scripts/promote_alpha18_compiled_acceptance.py
python3 scripts/static_alpha18_compiled_numerical_closure_audit.py
python3 scripts/static_source_compile_preflight.py
python3 scripts/static_alpha18_release_audit.py
