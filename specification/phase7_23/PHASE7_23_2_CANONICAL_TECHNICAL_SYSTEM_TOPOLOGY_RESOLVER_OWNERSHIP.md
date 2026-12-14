# Phase 7.23.2 — Canonical Technical System Topology Resolver / Ownership

## Status

`TOPOLOGY_RESOLVER_IMPLEMENTED_PRODUCTION_REWIRE_DEFERRED`

Phase 7.23.2 consumes the provider-neutral contracts introduced in Phase 7.23.1 and resolves explicit physical ownership/service paths without changing H5056/H5057/H5058 numerical solvers, Stage-D production materialization, Zone Manager, Calculate, or BUILD_GHA.

## Central invariants

```text
zone ownership       := explicit Zone -> Emission assignment
plant ownership      := explicit Plant membership only
physical supply path := explicit output-port -> input-port connections
shared Plant         := authored shared Plant identity, never inferred
calculation order    != physical topology
Dispatch             != physical connection
```

No Plant merge is inferred from equal technology, carrier, source ID, temperature, source note, preset, or coincident generator type.

## Resolver contract

Core adds `EawTechnicalSystemTopologyResolver` and immutable resolution DTOs:

- `EawTechnicalSystemTopologyResolution`;
- `EawResolvedTechnicalServicePath`;
- `EawResolvedNodeOwnership`;
- `EawResolvedPlantScope`;
- `EawResolvedPathState`;
- `EawOwnershipState`;
- `EawTopologyResolutionFinding`.

The resolver does not mutate `EawTechnicalSystemModel`.

## Ownership rules

### Zone / Emission

`EawZoneEmissionAssignment` is the only source of zone conditioning ownership.

A zone can own zero, one or many emission branches per service. Separate branches are not collapsed by the resolver.

### Circuit / Generator / Storage

Circuit, Generator Unit and Storage Unit ownership comes from explicit `EawPlant` membership.

```text
0 Plants -> Unowned
1 Plant  -> ExplicitSinglePlant
>1 Plant -> AmbiguousMultiplePlants / fail closed
```

A shared building plant is represented by one Plant whose circuits/generators serve resolved paths for multiple zones.

### Dispatch containment

A Plant dispatch policy may allocate only generator units that are members of that same Plant. Dispatch priority cannot create a missing generator/circuit connection.

## Physical path traversal

For each zone/emission assignment the resolver starts at the emission input and traverses explicit connections upstream.

Supported canonical paths include:

```text
Generator -> Circuit -> Emission -> Zone
Generator -> Storage -> Circuit -> Emission -> Zone
Generator -> DirectLocal Emission -> Zone
Generator A + Generator B -> Circuit -> Emission -> Zone
```

The current building-side graph terminates at Generator Unit. External carrier/network supply to generator input ports remains a later energy-network layer.

## Completeness states

- `Complete`: at least one generator is reached and every participating plant-owned physical node resolves to one common Plant;
- `IncompletePhysicalPath`: a required upstream port is unconnected or no generator is reachable;
- `UnresolvedOwnership`: physical path exists but a participating circuit/generator/storage has no Plant membership;
- `AmbiguousOwnership`: a node belongs to several Plants or one service path crosses several Plants without an explicit transfer/interface node;
- `InvalidTopology`: structural inconsistency/cycle/unknown upstream owner prevents reliable resolution.

`IsCalculationReady` requires at least one conditioned assignment and every conditioned branch to be complete, with no structural/resolver errors.

## Shared Plant rule

The resolver supports true shared plants but does not invent them.

```text
Zone A -> Emission A -> Circuit A --\
                                     Plant P -> Generator G
Zone B -> Emission B -> Circuit B --/
```

This is resolved as one Plant scope serving both zones only when `Plant P` explicitly owns both circuits and the generator.

Legacy H5056 bootstrap remains zone-scoped where the source contract supplies no shared plant identity. Phase 7.23.2 preserves that limitation rather than merging equal presets heuristically.

## H505x bootstrap interaction

- ordinary H5056 direct-local and single-generator hydronic paths can be resolved directly;
- ordinary H5058 static hydronic/DX paths can be resolved directly;
- combined H5058 RLT/static retains two paths, and the RLT branch remains incomplete until an explicit coil/transfer-unit connection exists;
- H5057 air circuits without zone membership remain orphan physical inventory and do not create synthetic zone assignments;
- H5056 storage becomes a complete traversable path only when explicit generator -> storage -> circuit routing exists; Phase 7.23.1 source bootstrap intentionally did not invent missing hydraulic routing;
- H5056 multi-generator presets remain fail-visible when the legacy source does not encode the physical merge connections. Dispatch metadata alone is not treated as a pipe/header/bus.

## Production boundary

Phase 7.23.2 is additive. It does not rewire:

- `StageDSystemPresetMaterializer`;
- Zone Manager;
- EPB Model;
- Calculate;
- H5056/H5057/H5058 solvers;
- BUILD_GHA.

The first production consumer can be introduced only after the resolver contract is frozen and migration/adapter behavior is separately tested.

## Next step

The next safe step is Phase 7.23.3: production-side canonical authoring/resolution seam and conditioning semantics migration, or—if the authoring seam is intentionally deferred—EN 15316-2 Emission enrichment against the frozen resolver contract. Neither should change Plant ownership rules established here.
