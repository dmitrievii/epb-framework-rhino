# Phase 4.3 System Authoring Runtime Contract

## Contract boundary

Phase 4.3 implements the complete authoring layer for technical systems and renewables. It creates typed physical definitions; it does not execute the full building calculation.

## Materialized core contracts

| Grasshopper object | Production contract |
|---|---|
| Heating System | `H5056HeatingDhwDefinition[]` |
| RLT System | `H5057RltDefinition[]`, bound by `VentilationId` |
| Cooling System | `H5058CoolingDefinition` |
| Solar Thermal | typed collector surfaces/service/route metadata, then H 5056 preset binding |
| Photovoltaic | typed geometry, installation, peak power and Solargebot route |
| Battery | declared capacity/efficiency/power/dispatch metadata; source-open |
| CHP / Fuel Cell | typed fuel, thermal/electrical power and backup-generator route |

## System composition rules

- one H 5056 heating/DHW definition per zone;
- a heated zone without H 5056 assignment is an authoring error;
- a cooled zone without H 5058 assignment is an authoring error;
- an H 5058 assignment to a zone with `Cooling Active = false` is retained but warned and produces no B 8110 cooling demand;
- an RLT definition must bind to an existing B 8110 ventilation definition;
- one ventilation definition cannot receive multiple RLT definitions;
- batteries require PV or CHP/fuel-cell generation in the aggregate;
- the current core supports one aggregate electrical-storage definition;
- carrier substitution across incompatible generator families is prohibited.

## Preset and detailed workflows

Preset components create complete source-registered definitions in one step. Detailed components expose the physical chain and then bind the assembled system to a source-registered production route. The detailed workflow must fail closed when no audited route exists; it must never infer an annual efficiency solely to keep a calculation executable.

## H 5058 separation

Cooling has its own object chain:

`Cooling Distribution → Cooling Generator → Cooling System`

An RLT object is optional and only indicates that cooling is delivered partly or entirely through air handling. H 5058 is not nested under ventilation.

## Persistence

All Phase 4.3 payloads are serialized through the existing `GH_IO_CHUNK_V1` typed-Goo serializer. The Phase 4.3 gate verifies round-trip persistence of a model containing H 5056, H 5057 and H 5058 definitions.

## Out of scope

- calculation worker and cancellation;
- six-scenario orchestration from Grasshopper;
- result extraction and carrier-ledger components;
- audit/replay/export components;
- automated Rhino UI loading.
