# EPB Rhino Stage 6C.9 — Undivided Heating + DHW Plant Carrier Accounting

Date: 2026-10-31. Development status: **physical source-exact integrated technical H5050 carrier ledger: implemented and tested**. **Normatively closed individual H5056 heating/DHW final energy: NOT IMPLEMENTED; source gate remains open**. No automatic Zone Manager initiation or native Windows/Rhino acceptance is claimed.

## Baseline and objective

Source baseline: `IVANCALC_Eaw_EPB_EN15316_5_STAGE6C8_ATOMIC_H5056_H5050_SOURCE.zip`. The remaining issue was the arbitrary attribution of physical plant input (heat pump electricity and backup fuel) to either heating or DHW for a tank serving both uses. The user explicitly rejected invented proportional coefficients. The correct physical accounting is **one shared, source-identifiable plant with two independent thermal delivery vectors**. The H5050 technical carrier aggregator sums final energy by carrier without requiring an input row to be artificially tied to one of the two services.

## Implementation

- `H5056UnifiedStorageSharedPlantClosure.cs`: source-verified transaction for **one exclusively owned combined storage** and independently verified EN15316-4-2 heat pump / EN15316-4-1 boiler candidates. Enforces 12 monthly energy conservation, every generator's actual purchased carrier and environmental source, 1:1 physical identity, proof-source matching, sole storage owner, old source-exact rows and auxiliary owner. Source-dependent monthly carrier receipt replaces legacy H5050 heating and DHW generation rows **together**; unlike Stage6C8, no service carrier split is made.
- `H5050Contracts.cs`: append-only enum value `SharedHeatingDhwPlant` (all historical enum numeric values preserved) and a non-additive evidence record reporting separate heating/DHW thermal delivery, solar acceptance, heat pump ambient extraction, generation loss, storage loss, monthly change in tank energy, physically owned auxiliary electricity and source device IDs. These are physical descriptions, not extra final-energy rows.
- `EawCalculationRequest.cs`: climate-specific optional `NativeUnifiedSharedPlantBindingsByClimate`. Prior `NativeUnifiedStorageAtomicBindingsByClimate` single-service contract preserved; both cannot post together. No inferred identity.
- `H5050ScenarioMaterializer.cs`: scenario-authorized atomic swap of the shared plant ledger; previous boiler, HP and solar posting cannot post a second time. Sets the H5050 scenario `SourceInputsClosed = false` and explicitly reports `SHARED_STORAGE_H5056_SERVICE_ATTRIBUTION` because service-specific normative H5056 HEB/HTEB remain unclosed. Both climates require separate evidence. Does not alter existing H5056 result's historical service-specific source figures; those must not be interpreted as independently revalidated for the shared physical plant.
- Historical `build.bat`, `install.bat`, PV performance factors 0.82/1.00, Solar Method 3 and Method A/B numerical code are unchanged.

## Conservation and boundary accounting

For every month, under independent per-device receipts:

`purchased generator carriers + environmental heat extracted + solar heat accepted = heating delivered + DHW delivered + storage heat losses + change in tank stored energy + generation conversion losses`

Pump consumption remains **electrical final energy** in the same H5050 carrier ledger, uniquely counted. Its electrical consumption does not appear as a second thermal source except in a separate physically justified recovered-auxiliary model. Discharge is not attributed to specific generators. All carriers are in kWh, with explicit physical IDs and climate.

The non-additive H5050 audit record retains heat delivered by service, but does not create service-carrier fractions. One `SharedHeatingDhwPlant` flow is generated per independently verified energy carrier, while old heating/DHW generator flows for the exclusively owned plant are removed atomically. Lighting, unrelated carrier services, PV/legal allocation and unrelated auxiliary portions are retained. The technical H5050 final/primary/carbon aggregators include the shared flows automatically; H5050 source completeness remains **FALSE** in the combined-service path, until an authoritative H5056 service accounting rule or another accepted national route is established. It must **not** be presented as a formally compliant Energieausweis.

## Test evidence (source-level Linux/.NET8)

| Test or build | Result |
|---|---|
| New Stage6C9 mixed heating+DHW plant + negative/aggregate cases | 31/31 PASS |
| Old Stage6C8 single-service atomic | 17/17 PASS |
| Stage6C7 source ledger | 37/37 PASS |
| Stage6C6 Method A/B | 8,984/8,984 PASS |
| Stage-H | 114/114 PASS |
| Stage6B6 | 30/30 PASS — reused previously compiled test executable; not proof of an independent clean rebuild |
| Normative.At2025 / Orchestration / Grasshopper stub-monolith | 0 errors / 0 warnings |
| Monolithic cold-load | 133 GH components; 3,774 assembly types; 2,251 source-defined; 0 external IVANCALC assemblies |
| Rhino 8, Windows | Not run |

The new tests exercise exact device receipts, combined heating/DHW thermal outputs, retained unrelated H5050 flows, no legacy duplicate rows, generator evidence conflicts, storage-ID mismatch, service/solar energy conservation, pump owner contamination, and actual H5050 scenario calculator carrier summation. They are source-level regression tests, not external normative validation examples.

## Remaining operational and normative blocks

1. Zone Manager does not automatically create complete climate-specific generator dispatch evidence or bind a shared-service atomic candidate. It already persists storage physical IDs; the new typed request is an opt-in integration contract.
2. National H5056 service-specific *generation* HEB/HTEB attribution for one undivided heating+DHW plant is not proved by either EN 15316-5 storage physics or source-specific carrier receipts. It must be resolved through a documented applicable national method or an explicitly supported legally accepted aggregate plant report, not arbitrary split factors.
3. Independent normative validation of the complete EN 15316-5 Method A/B implementation, including stratified draws/HX and hot water draw/backup interaction, remains open from Stage6C6.
4. Windows Rhino8 build/install/GUI, live H5050 six-state end-to-end run and real-building results remain untested.

## Design rules

- No invented heating:DHW generator fuel allocation.
- Zone Manager solely owns frozen static topology; Calculate may not fabricate source IDs or mutate static authoring.
- Physical `Storage ID`, device receipt ID and climate are mandatory.
- Source-specific carrier receipts must match previously dispatched generator calculations, and the tank first-law balance must close per month.
- No parallel H5056 source posting over a committed shared plant; failure is exception before the H5050 ledger is replaced.
- `SharedHeatingDhwPlant` is appended to the enum, so existing numeric enum values remain stable.
