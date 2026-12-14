#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
dotnet run --project tests/IVANCALC.Epb.EN15316Part48Stage6F2.NumericalParity.Tests/IVANCALC.Epb.EN15316Part48Stage6F2.NumericalParity.Tests.csproj -c Release
