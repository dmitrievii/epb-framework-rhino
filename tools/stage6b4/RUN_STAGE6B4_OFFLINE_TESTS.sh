#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."
for suffix in 'Stage6A1.FrozenBoiler' 'Stage6A2.PhysicalBoiler' 'Stage6A3.Cycling' 'Stage6A4.NativePosting' 'Stage6B1.FrozenHeatPump' 'Stage6B2.HeatPumpNumerics' 'Stage6B3.BivalentCoupling' 'Stage6B4.NativeHeatPump'; do
  project="$(find tests -maxdepth 1 -type d -name "*.$suffix.Tests" -print -quit)"
  test -n "$project"
  csproj="$(find "$project" -maxdepth 1 -name '*.csproj' -print -quit)"
  dotnet restore "$csproj" -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false --ignore-failed-sources
  dotnet run --project "$csproj" -c Release -p:UseGrasshopperStubs=true -p:MonolithicGhaBuild=false --no-restore
 done
