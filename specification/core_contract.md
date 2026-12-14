# Core contract

## Input boundary

The first-cycle calculation accepts prepared building-physics values: U, g/gtot, psi, chi, n50,
areas, volumes, orientations, inclinations and B 8110 ventilation characteristics. It does not derive
these values from material layers, products, Rhino geometry or BIM objects.

## Stable aggregate roots

- `EawProject` schema 1.1.0;
- `ProjectMetadata` and input-document evidence;
- `EawUseZone`;
- envelope and thermal-bridge records;
- `ClimateLocation`;
- zone-specific `ExternalBalanceTransfers`;
- `PreparedEawProject` and `ValidationResult`;
- `BuildingDemandScenario` and future `BuildingDemandResult`;
- `Diagnostic` and `NormReference`.

## Dependency direction

```text
Core <- Normative.At2025
Core <- Serialization
Core <- future B 8110 numerical kernels
Core <- future Grasshopper adapter
```

The arrows point from dependency to consumer. Core must never reference the normative package,
serializer, RhinoCommon or Grasshopper. Serialization now references Core only.

## Preparation rule

Every adapter must call `EawProjectPreparationService.Prepare` before invoking a future numerical
solver. Direct calculation from unnormalized or invalid authoring data is outside the supported API.

## Future compatibility

Technical-system records and the energy ledger remain deferred. Their introduction may add a separate
aggregate or explicit coverage model but may not change the semantics of B 8110 inputs frozen in
schema 1.1.0.
