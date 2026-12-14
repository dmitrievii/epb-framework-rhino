#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
export DOTNET_ROOT="${DOTNET_ROOT:-/mnt/data/dotnet8}"
export PATH="$DOTNET_ROOT:$PATH"
SOURCE="${NUGET_OFFLINE_SOURCE:-/mnt/data/empty-nuget-source}"
mkdir -p "$SOURCE"
dotnet restore tests/IVANCALC.Eaw.Stage72R14.NativeGeneratorBridge.Tests/IVANCALC.Eaw.Stage72R14.NativeGeneratorBridge.Tests.csproj --source "$SOURCE" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
dotnet run --project tests/IVANCALC.Eaw.Stage72R14.NativeGeneratorBridge.Tests/IVANCALC.Eaw.Stage72R14.NativeGeneratorBridge.Tests.csproj --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
# For real Rhino validation, run the Windows/Rhino 8 build separately; API stubs do not replace Rhino.
