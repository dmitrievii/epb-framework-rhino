# WP-23 R7H6 D3B — automatic hydronic physical contract materialization

**Disposition:** opt-in headless research candidate, partial D3B authoring coverage. Production Calculate unchanged. Parent: exact D3A cumulative package, source fingerprint verified (701 C# files).

## Implementation

- `R7H6HydronicMaterializer.cs` consumes the existing model-bound Assignment Plan, a static ID-bound engineering passport and an hourly calendar. Resolves existing generator payloads, physical ownership, circuit design/curve, terminal rating and reference conditions, and storage definitions. Reuses the R7H6 solver, storage controller and ledger; does not introduce independent equipment inventory or thermal solver. The run fingerprint includes the source graph, passport and calendar.
- Resolves supported active System Set supply-control settings into fixed or weather-compensated methods; an explicitly supplied contradictory method, mismatched System Set/circuit curve or design temperature, conflicting shared-circuit controls or orphan curve fails closed. A source-defined circuit with authored curve uses weather compensation unless a valid explicit method is declared. Supply limits and mixer remain explicit.
- Distribution pipe conductance is computed from actual segment length times declared linear heat-loss coefficient. Pump design flow, pressure, efficiency, motor heat split and ambient destination are explicit. The existing R7H6B variable-flow physics is reused, not a new pressure-network model. Active VARIABLE_FLOW requires a complete distribution passport; constant-flow and other unresolved active selections remain holds. Zone destinations are mapped explicitly. No equivalence inferred from H5056 insulation or aggregate length labels.
- Authored emitter rating, reference temperatures, convection fraction and radiator exponent are reused. Missing non-radiator exponent, dew point margin, fluid capacity and operating availability/duty are explicit. The new path admits zone-demand-following ON_OFF declarations, not separate terminal thermostat hysteresis. Independent P/PI and absolute/threshold controls are held. Existing matrix demand is the actuator authority.
- Storage uses existing initial inventory, target, power limits and hysteresis. External-request tanks require a complete power schedule keyed by physical ID; external requests for hysteresis tanks are rejected. The passport provides charge outlet, ambient routing, convective heat partition, and advanced hydraulic boundaries. Explicit substep durations sum to one hour. Simultaneous mode requires four-port buffers. DHW daily profiles contain 24 nonnegative litre values, explicit cold and tap temperatures and evidence, one profile per potable cylinder. Hour indices are caller-declared; volume is allocated uniformly across substeps. No implied local timezone/DST or national default draw.
- Known supported active settings are resolved only in a derived run-local graph; original draft and accepted production admission are not modified. Unsupported settings remain blocking. Physical provenance is returned with the prepared contracts. No new GH component, UI editor or serialization schema.

## Measured numerical verification

- Fixed direct heating: first-hour delivery 401.3470560341829 W; agrees with D3A reference within 1e-9 W.
- Weather curve 0 C -> 50 C, 10 C -> 40 C: at 5 C actual branch 45 C. Original draft still retains active setting. Conflicting fixed method rejected.
- Pipe length × linear UA and variable-flow pump: first-hour pump energy 0.0007063473926357795 kWh. Zone temperatures match prior independently constructed distribution boundary within 1e-9 K.
- Four-port buffer: automatic repeated quarter-hour substeps and authored hysteresis; final tank 53.83171551127802 C, matches earlier explicit active charging reference within 1e-9 K. External power override of authored hysteresis rejected.
- Radiant cooling: 14 C dew point + 2 K margin gives 16 C branch.
- DHW-only plant, two half-hour substeps: 100 L delivered, no multiplicative zone allocation; accepted ledger node residuals <1e-8 kWh. Missing external charging schedule rejected.
- Source provenance, missing pump, conflicting supply method, unknown active setting also verified.

## Build and tests

.NET SDK 8.0.423. Ordinary Grasshopper stub build and final test-only rebuild: 0 warnings/errors. Final coupled topology executable: exit 0; 363/363 checks (350 inherited + 13 new). Initial compilation began before the appended tests were written; explicit test rebuild was performed. Initial storage comparison used a different heat partition than the reference (1.0 vs 0.6); fixture corrected, not the physical solver. All reported results are from the final successful executable. No monolithic or Windows/Rhino qualification.

| Suite | Result |
|---|---|
| Coupled topology | 363/363 |
| R7H1 building ownership | 17/17 |
| Core technical-system contracts | 138/138 |
| ISO 52016-3 | 113/113 |
| Native EN 15193 lighting | 536/536 |
| Daylight closed loop | 38/38 |
| Generation | 130/130 |
| Storage | 113/113 |
| WP05 R5 multizone matrix | 63/63 |
| ISO 7730 bridge | 21/21 |
| Stage J/J2 | 71/71 final assertion count; 8760/8760 annual hours |
| WP05 R6 ISO 7730/J2 | 8760/8760 annual plus 744/744 initialization |

Focused total 1603/1603, excluding annual hour counts and intermediate Stage J/J2 subcounts. All eleven independent regression processes returned zero. Annual campaigns are inherited paths, not D3B annual qualification.

## Outstanding authoring and solver limitations

Static passports still need to be created once by the caller; the UI does not yet persist or automatically populate all missing parameters. Set-level pipe lengths, insulation ratios and installation labels are not silently converted to branch-specific UA, pressure or location. No manufacturer pump curve, constant-flow pump, independent terminal thermostat hysteresis/P/PI, storage-fed pipe network, automatic changeover schedule, physical DHW recirculation, hygiene cycle or native profile/calendar timestamp binding is added. Legacy accepted-source monthly parameters are not a second physical source. Advanced storage hydraulic limits, fluid data, source outlet limits and local-hour clock are explicit. Previous HF1 regression blockers, B3 charging-control inconsistency, AHU and hydraulic restrictions remain. D3B authoring completion is outstanding before production admission. D3C can proceed using this contract interface; D3D preflight must require all active settings to be resolved. Native Windows/Rhino and complete annual coupled calculation remain pending.
