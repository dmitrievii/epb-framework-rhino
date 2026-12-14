# WP-23 R7H6 D3D — Integrated Physical-System Preflight

Parent: WP-23 R7H6 D3C environmental contracts candidate. Headless research release; native Rhino/Grasshopper production execution and Building Creator geometry are outside this qualification.

## Implementation

`R7H6Preflight.Check` returns deterministic structured findings and an accepted graph fingerprint/source list only after successful native materialization and initialization. `R7H6EnvironmentalMaterializer.Calculate` runs the same inspection and consumes its prepared contracts; there is no simulation after a hold. No independent energy or thermal engine is introduced. Native guards for R7H6 shared coil capacity connections, full-hour wet/reheat admission, competing sources and stable distribution identities are shared with preflight via `R7H6CoupledHour.ValidateConfiguration`.

Diagnostic categories: MissingSource, InvalidValue, OwnershipConflict, UnsupportedCapability, ContractRejected. Each record contains code, category, subsystem, owner, parameter, message, action and optionally zero-based first solver hour and occurrence count. Ordering is deterministic. Recurring calendar faults are aggregated. The public report does not expose an executable prepared object; Calculate resolves its own current inputs.

Independent audits cover thermal zone and shared wall identities, physical interzone face ownership, native zone input validity, one-hour thermal durations, canonical graph and active settings, exact equipment passport coverage, fluid properties, pipes/pumps, terminal properties, storage inventory/ambient, DHW profiles, external charging, weather/occupancy and initialization chronology, native AHU sources, treatment ownership, comfort, lighting and adaptive envelope. The final native materializer remains authoritative; additional defects not covered by independent audits may surface as its first remaining contract rejection. Unexpected programming failures are not intentionally hidden by broad exception catch.

## Zone Manager source mapping audit

Source: `StageGZoneAssignmentComponents.DraftSettings()` and D3B/D3C materializers. Scope is recorded active R7F3 settings; UI defaults and separate legacy authoring fields outside this projection are not exhaustively audited.

| Authored setting family | Resolution |
|---|---|
| Heating/CoolingSupplyControl | Existing D3B fixed, fixed dewpoint limit, weather-compensated/outdoor-adaptive mappings; native curve and safety checks. |
| Heating/CoolingFlowDesign and ReturnDesign | Existing exact design temperature reconciliation (current UI draft records explicit cooling values). |
| Heating/CoolingPumpControl | Variable flow only, with explicit physical passport; other modes held. |
| Heating/CoolingEmitterExponent and EmitterConvective | New exact reconciliation against every canonical terminal in the corresponding System Set/service; no silent override. |
| EmitterSubtype, Reference, Sensor, Control, Actuator, PBand, IntegralMinutes, Hysteresis | Not mapped as independent UI scalar overrides. Held when recorded as active; terminal model still has its inherited capability limits. |
| CoolingDistributionLength, RiserLength, BranchLength, ExternalPipeAmbient, PipeInsulation, DistributionLocation, RiserLocation, CondensationProtection | Not yet reconciled against detailed physical pipe topology. Explicit holds; supplemental D3B passport still required. |
| Unknown active settings | Explicit unsupported capability hold. |

Matching scalar settings are consumed only in the research materializer; the original draft snapshot and accepted-only admission rules are unchanged. Native human sensible/latent gain coupling from the legacy WP05 route is explicitly held when present because it is not integrated into this route.

## Qualification

| Suite | Result |
|---|---:|
| Final coupled topology | 392/392 (15 new) |
| Building ownership | 17/17 |
| Technical system contracts | 138/138 |
| ISO 52016-3 | 113/113 |
| Native EN 15193 lighting | 536/536 |
| Daylight closed loop | 38/38 |
| Generation | 130/130 |
| Storage | 113/113 |
| WP05 R5 matrix | 63/63 |
| ISO 7730 bridge | 21/21 |
| Stage J/J2 | 71/71 |
| Total focused assertions | 1,632/1,632 |

All eleven independent regression processes returned exit code 0. They were run during development before the final preflight refinements were fully compiled; the final coupled suite was forcibly rebuilt and rerun against the packaged source. Stage J2 annual ventilation/CO2/humidity 8760/8760 and WP05 R6 two-zone ISO7730/J2 8760 reporting + 744 initialization hours also passed. Those annual tests exercise inherited routes, not a combined D3D annual simulation.

Ordinary .NET 8.0.423 Grasshopper stub build: PASS, 0 warnings, 0 errors. Monolithic and native Windows/Rhino builds not rerun. An initial test executable invocation used the project filename instead of its configured assembly name; corrected. A later source timestamp race left the new duration guard absent from an earlier compiled binary; forced recompilation of source and tests resolved it. Final test process exit code 0.

## New checks

Valid native contract/source fingerprint parity, deterministic retry, multi-defect accumulation, first-hour/count aggregation, stable invalid report, fail-closed Calculate, unsupported matrix topology, duplicate circuit source, matching emitter settings reconciliation without mutation, physical reference parity, simultaneous scalar conflicts, valid initialization replay, independent weather/occupancy/local-hour diagnostics, malformed thermal vector without out-of-range indexing, incompatible thermal duration rejection.

The deliberately invalid fixture returns ten findings covering seven diagnostic codes: D3D-039, D3D-061, D3D-064, D3D-076, D3D-001, D3D-043, D3D-082. The valid fixture retains the native materializer's exact graph fingerprint. Invalid reports have no resolved fingerprint or executable contracts.

## Remaining holds / release boundary

Complete native UI parameter binding is NOT achieved. The report is a static research admission gate, not exhaustive detection of every possible failure. Some coupled runtime restrictions (including dense matrix size, actual dynamic capacity, storage hydraulics, operating-point feasibility, convergence and energy ledger closure) can still reject execution. More detailed native validation and missing source mapping may return the first remaining contract rejection instead of independent diagnostics. Preflight does not evaluate a physical hour or verify a complete annual solution. No UI diagnostics panel or production Calculate/export integration is implemented. Existing physical source passports, independent AHU schedules and envelope control signals remain mandatory where relevant. The inherited D1/D2/D3 hydraulic, comfort, lighting and AHU restrictions and HF1 broader regression issues remain. Do not classify this as full production admission.

Recommended next: D4A explicit opt-in Calculate integration, prepared source snapshot binding, and diagnostic presentation; D4B physical ledger/export and production route reconciliation. D4 must not silently fall back to legacy calculations when a physical preflight holds. Remaining source mapping and capability issues must be addressed or explicitly excluded before production admission. E: full-year scientific qualification.
