# Phase 7.23.1 — Canonical Technical System Contracts / H505x Bootstrap

## Status

`CONTRACT_BOOTSTRAP_IMPLEMENTED_PRODUCTION_REWIRE_DEFERRED`

This phase introduces a provider-neutral technical-system graph derived from the currently executable Austrian H505x contracts. It does **not** replace or modify H 5056/H 5057/H 5058 production calculations, Grasshopper authoring, Stage-D materialization, or BUILD_GHA.

## Architectural rule

H505x is the first evidence/provider layer, not the canonical domain itself.

```text
H5056 / H5057 / H5058 authoring contracts
                |
                v
      H505xTechnicalSystemBootstrap
                |
                v
      EawTechnicalSystemModel
       |      |       |       |
       v      v       v       v
   Emission  Circuit  Plant  GeneratorUnit
       \       |       |       /
        \------ Connections --/
                  |
               Dispatch
```

Later EN/EPB modules shall enrich or adapt these physical contracts. They shall not replace the graph identity or force H505x-specific fields into Core.

## Canonical Core added

Namespace: `IVANCALC.Eaw.Core.TechnicalSystems`

- `EawTechnicalSystemModel`
- `EawEmissionSystem`
- `EawZoneEmissionAssignment`
- `EawDistributionCircuit`
- `EawPlant`
- `EawGeneratorUnit`
- `EawGeneratorCapability`
- `EawStorageUnit` (topology seam only; detailed EN 15316-5 modelling deferred)
- `EawEnergyPort`
- `EawSystemConnection`
- `EawDispatchPolicy`
- `EawDispatchServicePriority`
- `EawGeneratorDispatchPriority`
- `EawDispatchConstraint`
- `EawTechnicalSystemValidator`

The model deliberately keeps physical topology separate from calculation order.

## Conditioning semantics frozen for the new graph

Zone heating/cooling state is derived from zone/emission assignments:

```text
zone has Heating emission assignment -> heated
zone has Cooling emission assignment -> cooled
```

Generator existence does not determine zone conditioning.

This allows the following states to remain distinct:

1. no emission -> intentionally unconditioned zone;
2. emission exists but circuit unresolved -> incomplete distribution topology;
3. emission + circuit exist but generation unresolved -> useful demand exists, system chain incomplete;
4. complete path -> full system calculation may proceed through the selected provider adapter.

## Port/connection model

Connections are port-to-port and validated structurally.

Each `EawEnergyPort` declares:

- owner;
- input/output direction;
- energy domain;
- role;
- technical service(s);
- transfer medium;
- extensible carrier ID;
- optional thermal quality.

This permits future layering of:

- gas/electric/district heat inputs;
- heat-pump source energy + driving energy;
- CHP thermal + electrical outputs;
- solar/storage charging;
- direct-local systems;
- hydronic, air and refrigerant circuits.

The validator fails closed on invalid output/output links, missing ports, incompatible media/domains, broken plant references and invalid emission allocations.

## H 5056 bootstrap

The bootstrap uses source-side H5056 contracts/catalogues only:

- `H5056HeatingDhwDefinition`;
- `H5056HeatingDhwCatalog`;
- `H5056HeatingEmissionCatalog`;
- `H5056HeatingDistributionCatalog`;
- `H5056GeneratorClassification` / generator metadata;
- `H5056StorageTopologyDescriptor`.

No H5056 calculated result vector is read.

Materialization rules include:

- one explicit zone/emission assignment per current zone-scoped H5056 definition;
- hydronic distribution circuit where a source-transcribed distribution row exists;
- direct-local topology for direct electric/local emission routes;
- generator input carrier and useful thermal output ports;
- separate HP + logwood generator units for the explicit bivalent-alternative H5056 preset;
- explicit bivalent dispatch policy and optional balance-point temperature constraint;
- storage as independent physical node;
- no invented shared-building Plant identity when the legacy zone-scoped definition does not provide one.

## H 5057 bootstrap

`H5057RltDefinition` is represented as an air-distribution circuit.

The legacy definition owns a `VentilationId` but does not own explicit zone membership. Therefore Phase 7.23.1 intentionally creates **no zone/emission assignment from H5057 alone** and emits an informational bootstrap finding instead of guessing.

This preserves the future seam for EN 16798 air-network topology.

## H 5058 bootstrap

The bootstrap distinguishes:

- hydronic static cooling;
- direct-expansion/refrigerant circuits;
- RLT air-side cooling;
- combined RLT + static emission branches;
- one or multiple generator machines;
- single-generator versus multi-machine dispatch topology.

For combined RLT/static cooling, separate zone emission branches are retained. If the legacy source does not declare a load split, no synthetic share is created.

The RLT cooling-coil transfer between chilled-water/refrigerant generation and the air circuit remains a visible future transfer-unit seam. No incompatible-medium connection is fabricated.

## Storage seam

Storage is present in the canonical graph now because removing it would force a topology-breaking change when EN 15316-5 is integrated.

Phase 7.23.1 preserves H5056 storage identity, services, volume, charge/discharge ports and Plant membership. Exact hydraulic charge/discharge routing is deferred when the legacy H5056 authoring object does not identify it unambiguously.

## Production preservation

The phase is additive.

No pre-existing source file is modified relative to Hotfix25 Repair6 before self-report/package files are added.

In particular:

- H5056 source code unchanged;
- H5057 source code unchanged;
- H5058 source code unchanged;
- Stage-D source unchanged;
- Zone Manager source unchanged;
- BUILD_GHA byte-identical to Hotfix24 Repair1 / Hotfix25 Repair6 (`597ac2e...`).

The preservation manifest contains hashes for all H5056/H5057/H5058 C# files plus BUILD_GHA.

## Explicitly deferred to later Phase 7.23 steps

- production `StageDSystemPresetMaterializer -> EawTechnicalSystemModel` rewiring;
- canonical-to-H505x calculation adapters;
- shared-plant authoring across multiple zones;
- explicit heat-exchanger / transfer-unit contract;
- electrical bus, PV self-consumption and battery dispatch graph;
- detailed hydronic pipe/pump topology from EN 15316-3;
- detailed emission physics from EN 15316-2;
- detailed storage physics from EN 15316-5;
- boiler / heat-pump / CHP / solar / district specializations from EN 15316-4-x;
- EN 16798 air-network enrichment;
- user-facing Zone Manager changes.

These are intentionally deferred so later normative layers enrich the model rather than changing its fundamental topology.
