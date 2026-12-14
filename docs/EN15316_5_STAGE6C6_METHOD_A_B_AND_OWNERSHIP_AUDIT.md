# EPB Rhino — Stage 6C.6 EN 15316-5 Method A/B and mixed-source storage audit

**Scope:** source-level implementation and physical conservation closure. **Not a declaration of full EN 15316-5:2017 conformity.**

## Sources

1. BS EN 15316-5:2017: sections 6.2–6.4, Tables 5–10, Annex C (normative), Annexes A and B (selection/defaults), and §7 quality control.
2. EN 15316-4-3:2017 §6.1.3.4.2 solar collector Method 3, four calls per hour, with previously approved *same-hour* final cap engineering correction.
3. ÖNORM H 5056-1:2025 sections 10 and 12; Stage6C5 loss owner contract and unified-renewables postings.
4. Prior Stage6C5.1 source. The existing validated legacy route has not been rewritten or implicitly switched.

## Implemented code and exact coverage

| Standard clause | Stage6C6 implementation | Normative-equivalence status |
|---|---|---|
| Annex C.1 Method A selection | Stratified >2 volume model, explicit volume and location data | Applicability gate implemented; full product-specific selection still needed |
| §6.4.3.2 initial conditions | `InitializeAtSetPoint` | Equates initial layer temperatures to authored set point |
| §6.4.3.4–5 DHW withdrawal | Hot upper-layer direct displacement with cold inlet at bottom; enthalpy-conserving upwind volumes | Physical numerical interpretation; **not a clause-by-clause literal implementation of (5)–(9)** |
| §6.4.3.6–7 heating service | Explicit direct/HX service, minimum outlet quality and power | HX hydraulic details still simplified |
| §6.4.3.8 inputs | Individually identified solar, backup and other generators; explicit layer position, UA and power bounds | Energy inputs accounted individually; source priority fixed solar/other/backup, not arbitrary national control selection |
| §6.4.3.9 (12) | Mixing of unstable adjacent layers at volume-weighted enthalpy | Physical enthalpy conservation, no unweighted temperature mixing |
| §6.4.3.10 losses | Layerwise UA share using each layer's temperature, connection/control factors | Discretized physical model; **not independent validation of (13)–(16)** |
| Annex C.2 / §6.4.4 B | Exactly one homogeneous volume, retained temperature state, sequential demand and backup | **Not exact transposition of (19)–(27)** and national control schedule; requires independent numeric validation |
| §6.4.5 (30) | `UA · f_control · f_pipe · (T_set − T_ambient) · Δt / 1000` | Implemented for Method B, including signed thermal exchange |
| §6.4.6 (31)–(33) | Input pump power × explicitly authored operating hours | Power bookkeeping; hydraulic mass-flow-derived runtime not yet implemented |
| §6.4.7 (34)–(37) | Storage recoverable heat fraction and auxiliary transmitted-to-medium fraction separately reported | Authored input fraction; complete zone feedback not yet executed |
| EN 15316-4-3 Method 3 | Transactional four collector/storage calls; only final state committed; H5056 untouched | Physical first-law closure and no repeated pump posting validated |
| H5056/H5050 | Physical storage owner is stable and uniquely serialized by Zone Manager; no automatic double posting | Posting remains intentionally fail-closed until load-source allocation is normatively decided |

## Stable physical identity from Zone Manager

`Stage6C6StorageIdentity` generates a unique GUID-backed physical-storage identifier when a System Set is first created or when an older document is first migrated. The identifier is **persisted in the Grasshopper document** (`StageGSystemSet{i}HeatingStoragePhysicalId`) and propagated through `EawPhysicalServiceCustomization.HourlyPhysicalStorageId` and `EawResolvedHourlyStorage.PhysicalStorageId`. Rename, recalculation and subsequent reopening of a saved definition do not generate a different tank.

A globally deterministic default-set ID was *rejected*: two different buildings both have a `SYSTEM_SET_DEFAULT`, which otherwise makes two physically different tanks share an owner identity. Shared physical storage across two different System Sets still requires an explicit equipment graph. No equivalence based on matching volume, UA or technology is assumed.

**Backward compatibility:** existing GH files have no physical ID until migrated. Upon first opening and subsequent save, the ID is persisted. No legacy result is automatically sent into the new normative engine. No new GH component GUID is introduced.

## Mixed generators, HX, back-up and DHW tests

- Solar + heat pump + backup boiler contributing to one tank, with separate source IDs, offered/accepted/rejected heat, one pump ID per electrical meter, demand priority, charging/discharging thermal quality, and shared tank energy residual.
- Indirect input and output transfer bounded by authored positive heat-exchanger UA, thermal quality and installed power. No zero-UA exchanger is silently treated as direct.
- Stratified bottom solar charge, middle backup charge, top direct DHW draw and indirect heating extraction. Unstable inversions mixed with volume-weighted enthalpy.
- Unauthorized backup prohibited; duplicated source or pump identities rejected; missing recoverable heat fraction rejected; multiple physical IDs are not merged.
- Four solar calls within one hour evaluate the **same initial state**. Only the final candidate state is committed; collector and store receipts must agree. Collector pump ownership is not charged a second time in the storage ledger.
- 168-hour A simulation and 8760-hour B simulation, each verifying physical closure per hour; nonzero solar and backup accepted energy; night/day transitions.

**Note:** 8,984 assertions includes 8,760 repetitive conservation checks. It is not 8,984 independent published normative validation examples.

## Remaining blockers — do not infer missing data

1. **Full Method A verification:** independently reproduce all equations (3)–(18), including direct withdrawal cases, exchanger temperature expressions, setpoint clipping and multiple volume interactions, against published EN 15316-5 reference examples / companion spreadsheets. The implemented discretization is conservative but not yet a literal reproduction.
2. **Full Method B verification:** equations (19)–(29), particularly operational timing, backup charging after unmet service, loss correction and authoritative control sequence. Current code uses an explicit charge-before-discharge interpretation; it must not be mislabeled a fully validated EN Method B.
3. **Product and control authoring:** positions, number and sizes of layers; inlet/outlet port positions; backup authorization and setpoints; pump mass flow and operating schedule; source-priority controller and HX return temperature must be natively modeled and frozen through Zone Manager, not inferred from the legacy research storage inputs.
4. **Mixed-source attribution for H5056:** a physical mixed tank delivers stored heat without an intrinsically observable tag saying which joule came from PV/solar/backup. Source-to-service attribution requires an explicit normative allocation rule, not an assumed proportional split or independent double posting.
5. **Overlapping legacy H5056 storage losses:** existing `H5056SolarStorageLossReconciliation` resolves only fully identified and indivisible monthly loss vectors. No automatic redistribution or averaging of aggregated legacy rows is permitted.
6. **End-to-end UI and Rhino:** native Rhino 8 build, actual Zone Manager interactions, end-to-end H5050 scenario comparisons and reference examples are pending laptop/native verification.

## Test results from current execution

- Stage6C6 Method A/B, solar 4-pass and identity: **8984/8984 PASS**.
- Stage6C5 existing physical solar integration: **50/50 PASS** (before the final identity refinement; numerical core unchanged).
- .NET 8 strict-stub monolithic build: **0 errors, 0 warnings**.
- Monolithic cold-load: **3700 total types, 2233 source-defined, 133 Grasshopper components, zero external IVANCALC assembly references**.
- Stage-H and Stage6B6 full replay: **incomplete** due execution/resource limits. These are not recorded as PASS.
- Native Rhino 8: **not executed**.

## Recommended next technical gate

Resolve authoritative `EN15316-5 A/B` companion reference data and build a clause-by-clause validation harness before permitting automatic `H5056/H5050` posting. Then introduce an explicit Zone Manager storage controller/port topology editor and source-to-service allocation. Keep the legacy implementation default until numerical equivalence and complete source ownership are certified.
