# WP-23 R7H6 D2C — Simplified adaptive envelope / daylight / lighting integration

**Baseline:** WP-23 R7H6 D2B, exact source lock checked before modification. **Disposition:** opt-in research source candidate, not production Calculate admission.

## Implementation

- `R7H6Envelope.cs`: run-local native `Iso52016Part3InteractiveController` for each declared zone plan, with authored simplified physical state catalog and prepared hourly control signals. Exact selected state number and extension must exist; the native catalog's extension-1 fallback is not admitted in this route. The previous accepted operative temperature is used by the native MM1 manual/motorized control; automatic AM1 receives the current provisional free-floating multizone observation. Manual vacancy persistence remains native. Passive fixed-state operation is also supported.
- `Iso52016UnifiedMultizoneMatrix.cs`: optional envelope interface. A provisional, free-floating solve at trial 0 uses baseline optical properties and original internal gains; no generator dispatch occurs in this pass. Selection is performed once before plant iteration; subsequent trials use selected gTot and the U-dependent two-node transparent conductance, with unchanged film coefficients and zero glazing node capacitance. Final accepted matrix output includes the exact window states and physical lighting gains. The selected state is fixed during the plant iteration. Commit follows accepted convergence and first-law checks; all controller objects are run-local.
- `R7H6CoupledHour.cs`: orchestrates the envelope owner, physical plant and existing lighting owner. A bound circuit uses its explicitly calibrated representative window, actual selected visible transmittance, the window orientation's incident irradiance, and native ISO 52016-3 Eq. (2)/(4) desk illumination. The native D2B dimming/switching operator and EN 15193 hourly energy bridge calculate actual operation and standby consumption and heat partition. Existing D2B validation is reused with a discarded placeholder lux calendar; actual bound circuit actuation and state are resolved at runtime. Baseline profile lighting is replaced, not added. Unbound lighting retains its D2B path.
- `R7H6EnergyLedger.cs`: envelope configuration fingerprint checked for multi-hour carrier aggregation. Lighting remains a purchased carrier counted once; window solar gains are part of the matrix first law, not a purchased carrier. Envelope traces preserve selected U/g/tau, native decision and final temperature/load, and controlled-window solar gain.
- `BUILD_PERF.ps1` and compatibility source gate point to the new source lock. No changes to production Calculate component identities.

## Numerical fixture

Two zones, physical interzone wall, 4 m² transparent window at 500 W/m² in both hours. Explicit synthetic state properties (not product data). Heating mode HE selects ENV-1, cooling mode CO selects ENV-17 with a high-TINT test threshold; this tests control selection, not a demonstration of actual cooling-generator operation.

| Quantity | Hour 0 | Hour 1 |
|---|---:|---:|
| U W/(m²K) | 1.4 | 1.0 |
| gTot | 0.6 | 0.1 |
| tauV | 0.6 | 0.1 |
| solar W | 1200 | 200 |
| desk lux | 690 | 115 |
| lighting operation kWh | 0 | 0.08466666666666667 |

Maximum matrix first-law residual: 8.940696716308594E-08 J. Independent static-window reference (U=1, g=0.1, tau=0.1 with separately prescribed 115 lux) matches the passive-state run's air temperatures and requested heating/cooling power within 1e-9 K and 1e-7 W. Manual vacancy retains last occupied state and uses previous accepted operative temperature.

## Verification

.NET SDK 8.0.423; ordinary Grasshopper-stub/test build PASS, 0 warnings, 0 errors. Coupled topology 329/329 PASS (317 inherited plus 12 new). Final test exit 0. A local-variable collision in the matrix was corrected before the passing build.

New assertions: automatic native state transition, AM1 observation and accepted feedback, actual gTot in matrix, shared tauV for daylight and lighting, physical and carrier closure, independent static reference for U/g and lighting, MM1 persistence and previous-temperature feedback, rejection of competing desk lux, duplicate envelope owner, foreign envelope fingerprint, nonconvergent hour, and deterministic fresh retry with original input state unchanged.

## Scope and remaining work

- One simplified controller plan per controlled thermal zone (a plan can own multiple transparent elements). Independent plans per façade/window in a zone, detailed multilayer glazing, actively ventilated façades, integrated predictive control and dynamic actuator motor electricity are not qualified.
- Prepared DAY/HC/RAD/OCC/GLARE/DAYL signals are caller-owned; automatic previous-24h HC history and internally calculated pre-control desk sensor materialization are not connected to this new route. Native RAD/GLARE/DAY automatic modes may consume their supplied raw inputs, but DAYL=AUTO is explicitly excluded to avoid competing desk-sensor ownership. Final desk illuminance uses the selected state; it is not fed back to reselect the same-hour shading state. No discrete-state fixed-point cycling is introduced.
- Work-plane illuminance uses the existing calibrated representative-window formula, not multipoint Radiance or BSDF simulation. Incident irradiation is source-owned and must be aligned with the optical-state convention, without double application of movable shading. Solar energy closure is in the thermal matrix, not a separate whole-facade optical radiation balance.
- Combined adaptive-envelope fixture is short, synthetic and heating-plant based; the separate inherited cooling/comfort/ventilation routes remain regression-tested. No combined annual D2C case, Windows/Rhino execution, or monolithic build rerun. Existing earlier AHU/hydronic restrictions and HF1 blockers remain open.
- Next: D3 canonical Zone Manager / equipment and control materialization, including actual window and lighting ownership, weather/occupancy alignment, prepared HC/DAYL histories, and explicit fail-closed capability checks. D4 production integration only after end-to-end qualification.

## Inherited regression results (current compiled source)

| Suite | Result |
|---|---|
| Native ISO 52016-3 | 113 checks PASS |
| Daylight closed loop | 38/38 PASS |
| Native EN 15193 lighting | 536/536 PASS |
| WP05 R5 multizone matrix | 63/63 PASS |
| ISO 7730 bridge | 21/21 PASS |
| Generation | 130/130 PASS |
| Storage | 113/113 PASS |
| Stage J/J2 annual fixture | 71/71 PASS; 8760/8760 annual hours |
| WP05 R6 coupled ISO 7730/J2 | 8760/8760 annual and 744/744 initialization hours PASS |

Focused total including the coupled topology suite: 1414/1414 (annual hours not added to assertion count). All regression process exit codes zero. These inherited annual runs do not constitute annual D2C admission.
