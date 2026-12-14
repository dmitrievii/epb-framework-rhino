#!/usr/bin/env bash
# Commands assume DOTNET_ROOT points to .NET SDK 8 installation.
set -euo pipefail
: "${DOTNET_ROOT:?Set DOTNET_ROOT to your .NET 8 SDK root}"
cd "$(dirname "$0")/../.."
"$DOTNET_ROOT/dotnet" restore tests/IVANCALC.Eaw.WP23R3.TransactionalOwnership.Tests/IVANCALC.Eaw.WP23R3.TransactionalOwnership.Tests.csproj -p:UseGrasshopperStubs=true --ignore-failed-sources
"$DOTNET_ROOT/dotnet" run --project tests/IVANCALC.Eaw.WP23R3.TransactionalOwnership.Tests/IVANCALC.Eaw.WP23R3.TransactionalOwnership.Tests.csproj -c Release --no-restore -p:UseGrasshopperStubs=true
"$DOTNET_ROOT/dotnet" restore tests/IVANCALC.Eaw.WP22R3.CouplingMatrix.Tests/IVANCALC.Eaw.WP22R3.CouplingMatrix.Tests.csproj -p:UseGrasshopperStubs=true --ignore-failed-sources
WP23_R31_FROZEN_ALL_DEVICES=1 "$DOTNET_ROOT/dotnet" run --project tests/IVANCALC.Eaw.WP22R3.CouplingMatrix.Tests/IVANCALC.Eaw.WP22R3.CouplingMatrix.Tests.csproj -c Release --no-restore -p:UseGrasshopperStubs=true
