# Phase 7.23.4 — H505x Complete System Authoring Model

## Purpose
7.23.4 preserves the complete existing H5056/H5057/H5058 authoring payload beside the provider-neutral canonical technical-system graph. It is a migration seam, not a new normative method and not a numerical-provider replacement.

## Contract
`EawZoneAssignmentPlan.H505xCompleteAuthoring` contains `EawH505xCompleteSystemAuthoringModel` with the exact typed `EawHeatingSystemData`, `EawRltSystemData`, and `EawCoolingSystemData` instances produced by the established authoring path. These objects retain nested emission, distribution, storage, generator, RLT, pump, machine and core-definition fields without flattening.

Each payload is linked to resolved canonical Emission/Circuit/Storage/Generator/Plant node IDs through `EawH505xCanonicalAuthoringBinding`. Bindings carry provider family, payload fingerprint and zone scope. H5057 ventilation keeps the existing circuit-only seam where no canonical zone emission/AHU ownership exists.

## Boundary
H505x remains numerically authoritative. Calculate, Stage H, H5056, H5057 and H5058 solvers are not rewired. A 7.23.4 snapshot failure is fail-visible and does not invalidate the 7.23.3 canonical seam or current calculation route.

## Next phase
7.23.5 may expose this model through the Zone Manager Physical System Editor (Emissions / Circuits / Plants / Generators). Canonical → H505x numerical adaptation remains deferred to 7.23.6.
