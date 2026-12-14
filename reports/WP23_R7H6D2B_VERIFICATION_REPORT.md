# WP-23 R7H6 D2B — EN 15193 Lighting, Daylight-Responsive Control & Source-Exact Internal Heat Gains

Status: compiled research source candidate, opt-in. Parent: WP-23 R7H6 D2A. Production Calculate unchanged.

## Implementation

- `R7H6Lighting`: explicit per-circuit complete prepared-hour calendar, stable device ID/rating/zone/retention fractions, source IDs, and per-zone aggregate profile replacement schedule. Multiple circuits can share one zone. `EpbLightingBridge.CalculateHours` is the native EN 15193 prepared-factor and standby operator. Dynamic operation uses the existing calibrated actuator policy extracted as `EawLuxClosedLoopLightingController.ResolvePower`; operation factors must be neutral, preventing double derating. Sourced hourly task-plane illuminance and Boolean occupancy determine actuator power and artificial lux; calibrated dimming curves, binary and stepped switching are supported. The inherited actuator semantics are unchanged (the zero-deficit clamp switches off even inside a positive surplus deadband).
- `Iso52016UnifiedMultizoneMatrix`: separate optional lighting gain input subtracts the declared profile component from base gains and injects the actual convective/radiant contributions independently. Both matrix RHS and first-law audit use the same sources. Accepted hour exposes actual lighting gains. Existing callers are unchanged when no lighting configuration is supplied.
- `R7H6CoupledHour`: run-local lighting preparation, accepted results only; no external mutable lighting controller. Since D2B task lux is exogenous, causal actuator states can be resolved before the thermal iteration. No post-convergence fictitious heat injection. Return lighting receipts only if the entire run succeeds. Initialization is marked in the unified ledger.
- `R7H6EnergyLedger.WithLighting`: one carrier entry per circuit, separate convective/radiant zone transfers, non-retained energy to the explicitly unallocated lighting heat boundary. Check device closure and compare matrix gains independently by zone. Retain a separate lighting fingerprint based on the complete sorted input and profile configuration; reject duplicated attachments, foreign hours and mixed lighting fingerprints. `AggregateReportingCarriers` excludes initialization after checking chronology. Existing `AggregateCarriers` remains all accepted hours, including initialization.
- Windows launcher and source gate reference the D2B lock. Native Windows/Rhino execution not tested.

## Compiled fixtures

100 W circuit, 500 lx artificial full output, 500 lx target, 300 lx daylight, source curve (0,0), (.4,.6), (1,1). Output 200 lx, electrical operation 0.060 kWh; 5 W control standby + 2 W emergency charging for 0.5 h = 0.006 kWh. Operation heat retention 0.8, standby retention 0.5, radiant fraction 0.6. Retained 51 Wh, convective 20.4 Wh, radiant 30.6 Wh, external/unallocated 15 Wh. Second hour daylight 600 lx, operation off, standby 0.006 kWh and 3 Wh retained. Old aggregate 100 W and declared old lighting 40 W => new 111 W and 63 W. Independent equivalent gains reference yields matching air temperature and requested HVAC. First-hour requested heat 350.79505680974796 W. Max thermal matrix residual 8.568167686462402E-08 J. Native prepared-factor route independently tests 0.016 kWh operation from 100 W × .8 × .5 × .4 × 1 h. Multi-circuit, binary, vacancy and stepped control checks pass.

## Verification

.NET SDK 8.0.423, ordinary Grasshopper stub build through coupled topology test project: PASS (0 warnings, 0 errors). New coupled topology checks: 317/317 PASS, 22 new checks. Legacy verification logs retained under reports/R7H6D2B_*. The new D2B coupled path uses two-hour synthetic cases; no full-year new D2B qualification. All independent results listed below are rerun against this source candidate.

| Suite | Result |
|---|---|
| R7H6 coupled topology | 317/317 |
| WP014 R1 daylight closed-loop | 38/38 |
| WP014 native lighting | 536/536 |
| WP05 R5 multizone matrix | 63/63 |
| WP013 ISO 7730 bridge | 21/21 |
| R7C generation | 130/130 |
| R7E storage | 113/113 |
| Stage J/J2 | 71/71; 8,760/8,760 annual hours |
| WP05 R6 | 8,760 annual + 744 initialization hours |

Counted focused assertions total 1,289; annual-hour results reported separately. All test processes returned exit 0. Monolithic build not rerun. Source inventory 699 C# files; source lock, parent fingerprint, exact patch reconstruction, ZIP CRC, source equality with build tree checked by packaging script and source gate.

## Decisions and qualification limits

- Measured/model work-plane daylight is an explicit hourly input, not calculated from current dynamic window states here. D2C must connect accepted optical-state tau-v, source irradiance and calibrated daylight/photometry to the existing actuator policy. The old control deadband semantics are preserved, including zero-deficit switch-off even within the surplus deadband; true two-sided relay hold is not newly qualified. No automatic daylight simulation or EN 15193 Annex F.9 certification.
- The thermal boundary has no UTC timestamps; lighting chronology is cross-circuit and index aligned to the one-hour prepared thermal calendar, not independently tied to weather timestamps. The caller owns this alignment, explicit installation roster and accurate removal of the legacy lighting component. No automatic Zone Manager validation of installed circuit completeness. No independent verification of supplied photometric or factor provenance; source IDs are required.
- Lighting heat retained fractions are explicit inputs; remaining heat is unallocated outside the modeled zone, not automatically routed to another zone or exhaust air. Emergency and control standby use existing EN bridge. Dynamic actuator state is precomputed because the input daylight and occupancy are exogenous; no mutable state leaks on a failed run. No subhour lighting transients or electrical network/PV dispatch.
- Prepared-factor and actual-lux control are mutually exclusive per circuit; actual-lux route is an engineering control calculation, not an Annex F.9 compliance claim. No national H5059 final-energy posting or new annual LENI calculation. Physical ledger and national reporting are not additive. Existing production route unchanged.
- Earlier HF1 wider regression blockers, B3 charging-control inconsistency and hydraulic/AHU/comfort restrictions inherited from D2A remain unresolved. No native Rhino/Windows tests, monolithic rebuild, complete new annual coupled run or production admission. D2C should use the same lighting source/ledger boundary with actual accepted shading state; D3 must materialize these input contracts.
