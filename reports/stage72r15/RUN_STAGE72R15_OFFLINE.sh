#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
DOTNET="${DOTNET_ROOT:-/mnt/data/dotnet8}/dotnet"
if [[ ! -x "$DOTNET" ]]; then
  echo 'HOLD: .NET 8 SDK unavailable. Provide a verified installation via DOTNET_ROOT.' >&2
  exit 42
fi
NUGET_SOURCE="${NUGET_OFFLINE_SOURCE:-/mnt/data/empty-nuget-source}"
mkdir -p "$NUGET_SOURCE"
PROJECT='tests/IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests/IVANCALC.Eaw.Stage72R15.NativeSharedStorage.Tests.csproj'
"$DOTNET" restore "$PROJECT" --source "$NUGET_SOURCE" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
"$DOTNET" run --project "$PROJECT" --no-restore -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=true
# .NET Grasshopper stubs do not establish an actual Rhino 8 Windows runtime pass.
