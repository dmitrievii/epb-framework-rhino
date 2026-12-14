#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
: "${DOTNET_ROOT:?point DOTNET_ROOT at .NET 8 SDK}"
export PATH="$DOTNET_ROOT:$PATH"
dotnet restore tests/IVANCALC.Eaw.WP21R2.StageC.NativeHydronic.Tests/IVANCALC.Eaw.WP21R2.StageC.NativeHydronic.Tests.csproj -p:UseGrasshopperStubs=true --ignore-failed-sources
dotnet run --project tests/IVANCALC.Eaw.WP21R2.StageC.NativeHydronic.Tests/IVANCALC.Eaw.WP21R2.StageC.NativeHydronic.Tests.csproj -p:UseGrasshopperStubs=true --no-restore
