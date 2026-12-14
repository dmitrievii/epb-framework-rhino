# WP-23 R7H — Canonical building-system graph and UI ownership

Status: R7H1 **source candidate**, native compilation required. This is a multi-phase program. R7H1 is the canonical-ownership/read-only inventory first stage, **not** R7H6 coupled plant execution.

## Canonical source-of-truth and hierarchy

The existing `EawTechnicalSystemModel` from `IVANCALC.Eaw.Core.TechnicalSystems` is **already canonical**: `Emissions`, `ZoneEmissionAssignments`, `Circuits`, `GeneratorUnits`, `StorageUnits`, `Plants`, `Connections`, `DispatchPolicies`. Do not create a second persistent graph or normalize equipment by System Set identity. `System Sets` should ultimately become zone-assignment templates only. Existing UI JSON fields remain migration inputs until R7H2 and must not be silently discarded.

```mermaid
flowchart TD
  Z[Zone: profile and thermal state] --> E[Zone emission terminal: rated characteristic and control]
  E --> C[Building distribution circuit: source-authored design temperatures and network]
  C --> S[Building storage: explicit charge/discharge ports and state]
  C --> P[Building plant: generator(s), dispatch/bivalence]
  S --> P
  P --> G[Building generator: source-sink temperatures, output and efficiency]
```

The schematic is a relationship view, not a hydraulic series definition: a circuit may be directly supplied, storage may be connected as a branch, and actual hydraulic topology must follow explicit ports/connections. Actual physical energy flow goes from sources to emitters.

## Invariants

1. A physical emitter has a zone owner. One `EmissionId` must not be reused as the installed physical terminal for two space-conditioning zones.
2. A physical generator, circuit, plant or storage has one globally unique ID irrespective of the number of serving zones. No duplicate physical objects when a second zone or System Set references the same equipment.
3. A zone emitter absent/disabled (`0 W`) does **not** delete, resize or disable building equipment. An unlimited terminal (1 MW numerical cap) never implies generator capacity or fuel use.
4. Each circuit owns supply/return temperature and its control law; emitters reference its ID. A radiator's nominal rating is tied to reference temperatures; actual heat delivery follows current circuit temperatures/flows and equipment constraints.
5. Each generator owns performance maps (e.g., COP dependent on source/sink temperature), current capacity and operating constraints. Plant/group dispatch owns bivalence/staging and allocation among circuits.
6. Storage is a building asset, with charge/discharge ports, state of energy/temperature and limits; it is not copied per zone.
7. Direct-local and air-based services are explicit variants of the same graph; no fictitious hydronic circuit is inserted to create a complete chain.
8. Physical hourly closure must solve demand, emitter output, hydraulic temperature/flow, generator available output/COP, storage constraints and dispatch as one coupled hourly process, and record one non-duplicated energy ledger.
9. Incomplete or conflicting source evidence is a visible qualification issue, never automatic promotion to a new physical solver. H505x/legacy calculation remains unaffected until R7H6 admission.

## UI partition

- **Zones:** Function/occupancy profile, emitter status, technology, reference rated power, local control, circuit selection and result. Circuit design temperatures are read-only here.
- **Building systems:** Distribution circuits (temperature curves, pumps, losses), generators (output/performance maps), plant groups (bivalence/priority), storage (ports/state), explicit connections, and validation.
- **R7H1:** accepts `0 W` as a valid installed emitter capacity (zone output zero, building plant untouched), and adds a read-only `Systems → Building` preview driven directly by the existing canonical resolved graph. It demonstrates ownership without duplicating authoring or changing accepted physics.
- **R7H2:** migrate project authoring into one building-level equipment registry, update UI to `Zones / Building systems` scopes with editable building assets; migrate previously per-Set physical records with conflict handling.
- **R7H3:** editable port-level connections, independent circuit pools and dispatch policies.
- **R7H4:** supply/return temperature curves, radiator output and temperature-dependent generator COP/output maps.
- **R7H5:** one storage registry with charge/discharge connections and hourly energy state.
- **R7H6:** global coupled-hour closure, energy ledger and full numerical qualification; then remove duplicate accepted/legacy computational branches where demonstrated equivalent.

## R7H1 release boundary

This phase uses `EawR7HBuildingOwnershipProjection.Resolve(existingCanonicalTopology)` and surfaces live IDs only. It does not write any new equipment to `.gh`, does not delete equipment from old System Sets, and does not make new generator/storage/circuit physics executable. The `Building` preview is read-only by design until R7H2 authoring/migration.
