# WP-23 R7H6 D3A — canonical building-system graph materialization

**Baseline:** exact R7H6 D2C cumulative source archive. Parent source gate PASS before modification. **Disposition:** opt-in headless research source candidate; production Calculate unchanged.

## Implementation

- `R7H6CanonicalGraph.cs` consumes a resolved, model-bound `EawZoneAssignmentPlan.R7F3Admission`, not a new equipment registry. It requires current snapshot integrity, validates canonical reconciliation and exact zone roster and service installation flags, and traverses existing explicit port connections to resolve building plant membership for circuits and storage. One unique upstream generator group and an enabled supplier are required. Ambiguous cross-plant storage/direct paths, unresolved accepted-source interfaces, foreign identities and unconsumed circuits are rejected. The existing core topology resolver and ownership projection are reused; physical IDs and generator groups are retained. Exclusive authored coil circuits can be declared for graph inspection only; the D3A calculation convenience API admits hydronic room terminals, not AHU coils.
- `StageGEquipmentAdmission.cs` stamps the actual authoring payload hash at inspection, allowing D3A to reject mutated snapshots. Existing accepted-only acknowledgement and production admission behavior are unchanged. Recompute Zone Manager to obtain a fresh snapshot; the internal hash is not a restart serialization contract.
- Per-zone terminal IDs, rated power and heat partition come from existing authoring. Single-terminal weight is 1; multiple terminals need explicit normalized positive shares or explicit selection of rated-power-proportional allocation. The inherited `EAW-TS-041` unresolved allocation warning may be resolved by D3A, but only this specific warning, after validation. The original snapshot remains held. A derived run-local snapshot binds the resolved memberships and fractional assignments to a new fingerprint; no modification of authoring objects or production admission.
- `Materialize` generates each terminal's substep input, weather from the existing thermal boundary, and zone emission fractions. Not-installed services are assigned zero matrix ceiling. Installed services require terminal coverage, retain existing numerical ceiling and honor a lower explicit Zone Manager cap; nominal emitter rating is not treated as an invariant operating maximum. Actual loads and room temperatures are provided by the H6 thermal matrix, not preposted. Per-template availability/duty, non-authored exponents, cooling dew points and safety margins, fluid volumetric heat capacity, circuit safety/distribution policies, storage hydraulic/control/location boundaries and storage recovery heat fractions remain explicit runtime input. All active `UnexecutedSettings` are visible and block the convenience calculation; they are not silently ignored.
- `Calculate` invokes the existing R7H6 coupled multizone solver, initializes storage from the authored physical registry and uses the resolved fingerprint for state/ledger ownership. The API is a research entrypoint, not a new GH component; no geometry generation or native Rhino validation was attempted.

## Measured short synthetic fixtures

- Automatically generated direct-heating two-hour calculation matches the existing manually assembled H6 reference (zone air temperature and delivered heating within 1e-9). First-hour delivery Z1 = 401.3470560341829 W; maximum matrix first-law residual = 8.195638656616211E-08 J.
- Storage-fed four-substep/hour fixture matches the manually assembled reference (final tank temperature 38.500128430916014 °C; difference below 1e-9 K). Two accepted ledger hours.
- Two physical emitters with 2000/1000 W rated powers resolve 2/3 and 1/3 shares with selected policy. The original draft still holds its allocation warning; the derived research graph declares both fractions and the coupled ledger closes.
- Two zone-owned instances share exactly one physical generator and one circuit. Two independently owned circuits preserve separate generator responsibilities; an explicit bivalent group preserves both suppliers. A cross-plant storage/direct route is rejected. Direct radiant cooling retains explicit 14 °C dew point + 2 K margin, 16 °C branch temperature, negative actual delivery in the installed zone and zero in the uninstalled zone.

## Compilation and verification

.NET SDK 8.0.423. Ordinary Grasshopper stub and topology test build PASS, 0 warnings/errors. Final test-only extension build PASS, 0 warnings/errors. Test process exit 0. Coupled suite 350/350 PASS (329 inherited + 21 new). An initial run exposed the inherited blocking allocation warning after the first ten new checks; fixed by binding only explicitly resolved shares in the research snapshot and preserving old admission. Final tests passed.

| Suite | Result |
|---|---|
| Coupled topology | 350/350 |
| R7H1 building ownership | 17/17 |
| Phase 7.23.1 core technical-system contracts | 138/138 |
| ISO 52016-3 | 113/113 |
| Native EN 15193 lighting | 536/536 |
| Daylight closed loop | 38/38 |
| Generation | 130/130 |
| Storage | 113/113 |
| WP05 R5 multizone matrix | 63/63 |
| ISO 7730 bridge | 21/21 |
| Stage J/J2 | 71/71 final assertion count; 8760/8760 annual hours |
| WP05 R6 coupled ISO 7730/J2 | 8760/8760 annual + 744/744 initialization hours |

Focused total 1590/1590, excluding annual hour counts and intermediate Stage J/J2 subcounts. All eleven independent regression processes returned 0. The annual campaigns are inherited routes, not annual D3A admission. No monolithic rerun or native Windows/Rhino test. Exact ZIP, patch reconstruction, source equality and source gate checked by packaging script.

## Remaining limitations and decisions

- D3A selects the current active draft registry, not the legacy accepted H505x model. Actual Zone Manager UI has not been exercised; fixtures construct the same Assignment Plan type headlessly. Graph-only projection is not automatically attached to UI output. No production Calculate wiring. Entirely unconditioned buildings with no active draft are not admitted by this new entrypoint.
- Building/system ownership and graph membership are derived only for the existing single-upstream-plant topology. Interplant transfer, multi-plant shared storage, unsupported booster paths, nonhydronic and accepted-only interfaces are not newly admitted. Multiple emitters with unequal convective fractions in one zone/service are rejected. Allocation weights do not implement individual thermostat/valve control or priority redistribution; per-template duty/availability is currently supplied explicitly. Native authored sensor and P/PI/on-off parameters are retained but not automatically executed by D3A.
- D3B must resolve existing circuit supply curves and operating method, pipe/pump physical values, emission control, storage charging policy/location and DHW profile without duplicating data. D3C must materialize AHU, humidity, comfort, lighting, shading and calendar ownership. Unexecuted UI settings continue to block execution until mapped or explicitly handled, not merely acknowledged. Full weather/occupancy timestamp alignment, complete controller ownership, annual D3A and production qualification remain pending.
- R7H6 prior AHU, distribution, shared hydraulic restrictions, B3 charging-target inconsistency and earlier HF1 broad regression blockers remain. No national monthly normative ledger is merged into the physical carrier ledger.
