# WP-23 R7H6 D2A — verification report

**Research source candidate.** Parent: WP-23 R7H6 D1C3 unified AHU, source gate verified before edits. No production Calculate promotion; no native Rhino/Windows execution. Headless scope is the calculation core and synthetic input contracts, not Building Creator.

## Implementation

- `R7H6Comfort.cs`: opt-in, run-local occupant schedules and comfort receipts. Per-zone/per-hour met, clo, relative air velocity, work and occupancy are explicitly authored. Exactly one humidity owner for occupied records: accepted Stage J2 water vapor state with same-hour source pressure, or explicit externally sourced vapor pressure when no Stage J2 exists. Warm-up and unoccupied hours excluded. Out-of-applicability results report status rather than fabricate PMV or drive controller action. Uses existing ISO 7730:2025 calculator and area-weighted solver MRT (GAP-7730-MRT-001 remains open).
- ISO matrix `IIso52016OperativeControl` interface resolves an hourly operative temperature band once, before nonlinear trials. Both thermostat demand and unmet temperature are evaluated against that same band. Acceptance takes place after the thermal/plant and native ventilation commits in a run-local transaction.
- Optional causal proportional policy: for valid previous occupied PMV p, correction = min(max correction, gain * max(0, abs(p) - deadband), max(0, base cooling - base heating - minimum band)). Raise heating only for cold discomfort, lower cooling only for hot discomfort. First hour, initialization, current unoccupied or invalid previous result: unchanged authored band. Corrections reset against the authored hourly band, not the previous corrected setpoint. This is an engineering control policy, not an ISO 7730 normative thermostat prescription. Defaults when policy explicitly enabled: deadband 0.5, gain 1 K/PMV, maximum 2 K, minimum band 0.5 K. It cannot expand the capacity of installed equipment.
- R7H6 ventilation captures atmospheric pressure from the pending source before commit; only the latest accepted pressure is used for the same-hour comfort observation. No fixed RH assumption. Report-only mode posts no energy or moisture; existing occupancy gains and moisture ownership unchanged.
- R7H6 coupled result exposes read-only comfort receipts containing actual temperatures, PMV/PPD, humidity, occupant provenance, authored and applied setpoints, prior PMV and status. Existing callers remain opt-in compatible. Windows build source-lock reference updated; source lock includes new source and test changes.

## Native numerical results

Heating fixture, accepted hour zero: air 19.232703525941385 C, MRT 20.043669966149228 C, operative 19.638186746045306 C, RH 28.36119348951925%, PMV -1.1127865435080797, PPD 31.10120439739201%. Occupant met 1.2, clo 0.7, velocity 0.1 m/s, external work 0. Following heating setpoint 21 C (base 20 C; policy deadband .05, gain 1, max correction 1 K), requested physical heat 1077.5683324905972 W.

Cooling fixture: accepted operative temperature 26.57946503827283 C, PMV 0.6677647196993078; following cooling setpoint 25.38223528030069 C (base 26 C), heating setpoint unchanged. Physical cooling demand and ISO first law pass.

## Executed verification (.NET 8.0.423, Linux, Grasshopper API stubs)

| Campaign | Result |
|---|---|
| Ordinary source + coupled test compilation, final source | PASS, 0 warnings / 0 errors |
| Final extended coupled test compilation | PASS, 0 warnings / 0 errors |
| R7H3 topology through D2A | 295/295 PASS, 17 new checks |
| R7C generation | 130/130 PASS |
| R7E storage | 113/113 PASS |
| WP05 R5 matrix | 63/63 PASS |
| Stage J/J2 | 71/71 PASS; native 8760/8760 annual hours PASS |
| WP-01.3 ISO 7730 bridge | 21/21 PASS |
| WP05 R6 existing ISO 7730/J2 annual route | PASS; 8760 annual + 744 initialization, two zones; missing J2 source rejection PASS |
| Total counted focused assertions (excluding separately counted annual campaign) | 693/693 PASS |
| Monolithic build | Not rerun |
| Native Rhino/Windows | Pending |

New checks: occupied PMV/unoccupied exclusion; independent PMV/PPD and vapor pressure reconciliation; actual operative temperature and MRT gap; report-only numerical and carrier identity; bounded cold adjustment; actual demand/unmet setpoint feedback; repeatability and immutable predecessor; missing/double humidity owners; external vapor pressure; rejected nonconvergent hour; invalid comfort applicability; warm-up exclusion; invalid policy; minimum band; warm correction; cooling demand and energy closure.

Initial new runtime test exposed that Stage J2 source atmospheric pressure is only accessible during a pending hour. Fixed by recording pressure before accepted ventilation commit and pairing it with accepted humidity. A subsequent extra warm-test brace caused a test-only compilation error; corrected and rerun. Final build and test logs are included. The existing WP05 R6 annual run is a separate regression route, not evidence of annual D2A combined-plant qualification.

## Boundary and outstanding work

D2A uses one explicit representative occupant per zone/hour, not multiple occupant populations. Operative thermostat uses existing equal-weight air/MRT formulation; geometric occupied-point view factors, speed-dependent operative weighting, local draught/floor temperature/vertical gradient/radiant asymmetry and complete ISO 7730 category assessment remain pending. Explicit relative air velocity is not inferred from AHU airflow. Controller is causal hourly, not an implicit PMV-neutral optimizer. No new coupled human heat/moisture source from the legacy WP05 R6 human model: existing gains remain authoritative to avoid double counting. Automatic Zone Manager materialization, full-year D2A qualification, restart serialization, complete dynamic control coordination and production Calculate still pending. Inherited AHU, hydronic, B3 charging control and HF1 broad regression limits remain. No new normative source audit or certification claimed.

Next: WP-23 R7H6 D2B — EN 15193 Lighting, Daylight-Responsive Control & Source-Exact Internal Heat Gains; integrate lighting as a physical carrier and heat source, then D2C adaptive shading and coordinated controls.
