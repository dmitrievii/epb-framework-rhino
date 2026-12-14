# Phase 7.23.3 — Canonical System Authoring / Production Resolution Seam

## Status

`AUTHORING_OWNERSHIP_SEAM_IMPLEMENTED_H505X_NUMERICAL_PROVIDER_RETAINED`

Phase 7.23.3 connects the ordinary Stage-G authoring route to the provider-neutral technical-system graph introduced in 7.23.1 and resolved in 7.23.2.

The phase deliberately does **not** replace H5056/H5057/H5058 calculations. The existing `EawBuildingSystems` object remains the production numerical input. `EawZoneAssignmentPlan` now additionally carries a canonical authoring/ownership projection.

## Frozen migration boundary

```text
Zone Manager / Zone Assignments
        |
        | existing production authoring
        v
EawBuildingSystems -----------------------------> H505x numerical calculation
        |                                           (authoritative in 7.23.3)
        |
        | observational projection only
        v
EawTechnicalSystemProductionResolution
        |
        +-- EawTechnicalSystemModel
        +-- EawTechnicalSystemTopologyResolution
        +-- Zone -> Emission/Circuit/Plant/Generator ownership
```

`Calculate` does not read `CanonicalTechnicalSystems` in this phase.

## Assignment Plan contract

`EawZoneAssignmentPlan` adds:

```csharp
EawTechnicalSystemProductionResolution? CanonicalTechnicalSystems
```

The existing `Systems` property is unchanged and remains calculation-ready/current-provider data.

The canonical production-resolution DTO explicitly records:

- schema version;
- exact Building Model identity;
- canonical physical model;
- resolved topology;
- per-zone Heating/Cooling/Ventilation ownership;
- findings;
- current numerical provider identity;
- `NumericalProviderAuthoritative=true`.

This makes the migration boundary inspectable instead of silently changing provider ownership.

## Per-zone ownership

For each zone, Stage G emits one ownership record for each normal authoring service:

- Heating;
- Cooling;
- Ventilation.

Each record retains:

- original selection identity (`PRESET`, `CUSTOM`, `NOT_INSTALLED`);
- authoring source (`Building Default`, System Set, Zone Override, ...);
- canonical service flags;
- Emission IDs;
- Circuit IDs;
- Storage IDs;
- Generator Unit IDs;
- Plant IDs;
- Connection IDs;
- current numerical-provider identity.

No ownership is inferred from equal technology names, equal carriers or similar source text.

## Authoring states

`EawTechnicalSystemAuthoringState` separates authoring resolution from numerical-provider readiness:

| State | Meaning |
|---|---|
| `NotInstalled` | explicit authoring decision; no emission ownership is created |
| `CanonicalResolved` | authored branch has a complete canonical physical path |
| `CanonicalIncomplete` | canonical branch exists but a physical seam is still unresolved |
| `ProviderOnly` | current provider owns the route but canonical physical topology is not yet safely reconstructable |
| `Unresolved` | authoring selection itself is unresolved |

`AreConditioningBranchesResolved` is explicitly **not** a Calculate-readiness flag.

## H505x projection versus authoring projection

The first projection is still source-backed H505x bootstrap:

```text
resolved H5056/H5057/H5058 production objects
                    |
                    v
        H505xTechnicalSystemBootstrap
```

That is sufficient where the current numerical provider materializes the selected technical system.

However, H505x numerical applicability and user authoring are not identical. Example: a residential zone can carry a Cooling preset in Zone Manager while current H5058 materialization intentionally creates no numerical cooling definition because no H5058 building-use column applies.

Therefore 7.23.3 adds a second, **authoring-only completion** step:

```text
explicit Stage-G preset selection
          +
missing canonical branch after H505x bootstrap
          |
          v
StageGCanonicalPresetAuthoringBootstrap
```

It creates canonical ownership only. It does not create H5058/H5056 numerical DTOs and does not make Calculate execute a previously inapplicable provider route.

### Critical rule

```text
Authoring topology may be richer than current provider applicability.
Authoring topology must never back-feed into H505x calculation in 7.23.3.
```

## Shared ownership from System Sets

When several zones have the same resolved Stage-G authoring source and the same preset, the authoring-only completion represents them with one shared Plant/Circuit/Generator branch and separate zone Emissions.

Example:

```text
Zone A -> Emission A --\
                      Circuit C -> Plant P -> Generator G
Zone B -> Emission B --/
```

This is based on explicit Stage-G authoring ownership (`System Set`/building default source), not technology-name similarity.

Existing zone-scoped H5056 bootstrap plants are retained where H5056 already supplied the physical branch; 7.23.3 does not silently merge those legacy provider objects.

## `NOT_INSTALLED`

An explicit `NOT_INSTALLED` selection produces:

```text
State = NotInstalled
EmissionIds = []
CircuitIds = []
PlantIds = []
GeneratorUnitIds = []
```

Thus canonical conditioning semantics can already state that no heating/cooling emission is installed, while the transitional H505x demand calculation remains governed by the Repair6 numerical-provider compatibility rule.

No generator existence is used to infer canonical conditioning.

## Direct electric correction discovered in 7.23.3

The authoring-seam regression exposed a 7.23.1 bootstrap defect for generic Stage-D H5056 generators.

Stage-D intentionally reuses a source-backed H5056 **service topology preset** while putting the actual production-generator identity into `H5056HeatingDhwDefinition.GeneratorClassification`.

The old bootstrap used:

```text
H5056 preset metadata generator kind
```

instead of the explicit generator classification. Consequently a `DIRECT_ELECTRIC` authoring selection could be projected as the district-heating fixture's hydronic path.

7.23.3 corrects only the canonical bootstrap interpretation:

```text
GeneratorClassification, when present
        >
service-preset generator metadata
```

The numerical H5056 solver is not modified.

The corrected canonical path is:

```text
Electricity -> Direct electric generator -> Local emission -> Zone
```

with **no fabricated hydronic circuit**.

## Cooling authoring-only topology

For ordinary public Stage-D presets, 7.23.3 retains only physical facts stated by the preset identity.

Examples:

- `AIR_COOLED_ROOM_COMPRESSION` -> refrigerant circuit / direct-expansion emission;
- `WATER_COOLED_CENTRAL_COMPRESSION` -> hydronic chilled-water branch; terminal subtype remains unresolved if the flat preset does not state one;
- `ABSORPTION_ACTIVATED_SLAB` -> hydronic branch / activated-slab emission;
- `RLT_PLUS_FANCOIL_COMPRESSION` -> static fan-coil branch plus separate air branch;
- `DISTRICT_COOLING` -> district-energy input plus hydronic cooling branch.

No H5058 building-use category is fabricated to force a numerical materialization.

For `RLT_PLUS_FANCOIL_COMPRESSION`, the water/refrigerant-to-air cooling-coil transfer remains unresolved until a canonical TransferUnit is introduced. No water-to-air connection is invented.

## Heating authoring-only topology

For an installed Heating preset that has no H505x-derived branch (for example a non-AT/hourly provider route), the seam can retain:

- selected generator technology/carrier identity;
- Plant ownership;
- hydronic branch where the preset is non-local;
- direct-local branch for `DIRECT_ELECTRIC`;
- one zone emission assignment.

A flat generator preset does **not** identify a radiator/floor/ceiling terminal. Such terminal technology is therefore recorded as unresolved rather than guessed. EN 15316-2 / explicit Emission authoring is expected to enrich it later.

## Ventilation boundary

Ventilation remains conservative in 7.23.3.

- natural ventilation is `ProviderOnly` with no fabricated technical air network;
- mechanical H5057 ownership may retain a matching air-circuit ID;
- no zone air-emission/AHU Plant is invented when current H5057 data do not contain that physical ownership.

This keeps the future EN 16798 / TransferUnit layer open.

## Fail-visible migration behavior

Canonical projection is observational in 7.23.3. If it throws, Stage G emits `EAW-STAGEG-CANON-090` and retains the established H505x calculation route.

This is temporary migration behavior, not permission to ignore canonical errors indefinitely. A later promotion phase may make canonical topology authoritative only after canonical-to-provider adapters are validated.

## Explicitly unchanged

- current H5056/H5057/H5058 numerical calculators;
- Stage-D numerical applicability rules;
- Calculate provider selection;
- Stage-H system calculation bridge;
- Zone Manager public inputs/outputs;
- `BUILD_GHA.bat`.

## Next architectural step

After 7.23.3 the correct next normative enrichment is EN 15316-2 Emission, because zone conditioning and terminal ownership are now represented independently of generation. That enrichment should add emission physics to the existing `EawEmissionSystem` identity rather than create a second topology.
