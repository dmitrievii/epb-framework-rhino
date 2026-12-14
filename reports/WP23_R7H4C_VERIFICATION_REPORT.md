# WP-23 R7H4 C — Joint generator operating-point resolution, multi-circuit part-load modulation and canonical inputs

**Parent:** R7H4 B cooling/control research candidate. **Status:** compiled and focused tests passed; no production Calculate admission.

## Implementation

- `R7H4JointCoupler.Step` prepares heating and dry sensible cooling boundaries before one call to `StageGEquipmentAdmission.DispatchDraft`. Optional explicit DHW generation-side storage charging requests participate in the same service priority and physical generator budget. Heating and cooling terminal delivery are finalized from the same generation result; the returned object exposes one Generation result, rather than two independently summable generation ledgers.
- `R7H3BuildingDispatcher` combines consecutive positive, priority-ordered requests with identical service, outlet temperature and enabled supplier set where a connected generator has a part-load curve or minimum modulation. Idle requests retain zero rows without interrupting aggregation. The unchanged R7C selection machinery sees the aggregate demand. Actual allocations are distributed back to individual circuits in deterministic service/circuit priority and generator allocation order; fractional capacity is apportioned by delivered energy. This is a deliberately bounded qualification domain, not a global graph allocation optimizer.
- The circuit-specific R7C path treats the lowest evidenced part-load curve fraction as a lower operating bound when larger than the declared minimum modulation. Below this bound the unit remains off and unmet demand is preserved; no cycling correction or extrapolation invented. The legacy non-circuit calculation path is unchanged. Same generator serving heating and cooling in the same request may select either mode via existing service priority but cannot simultaneously produce both. Multi-batch modulation across incompatible heating/DHW targets, different outlets or different supplier sets remains fail-closed. Special simultaneous heat recovery and serial booster remain outside the qualified circuit domain.
- `R7H4COperatingPoint` reports generator identity, service, actual allocated outlet, outdoor source boundary, delivered thermal energy, summed capacity fraction and implied available capacity at the point. Fraction is an hourly equivalent utilization, not independently resolved instantaneous compressor duty. Unit-level carrier input, auxiliary and conversion ledger remain in the existing `R7CHourResult`, with no duplicate posting.
- `R7H4CanonicalInputs.Step` accepts either the current `EawZoneAssignmentPlan` or its current `StageGEquipmentAdmission.Snapshot`. It consumes the authored graph and projected per-zone terminal instances captured in the admission snapshot. A terminal boundary is required for each instance, and a circuit boundary is required for each authored circuit. Rated watts, reference supply/return/room temperatures, authored radiator exponent, circuit design supply, authored curve and topology are reused. Conflicting exponent overrides, missing instances, missing curves, unresolved graph, non-hydronic terminals, and unprotected/non-radiant cooling are rejected. Non-radiator exponent must be explicit. Fixed and weather heating setpoints must be inside the explicit safety envelope. Inverse heating/cooling control reuses R7H4 A/B algorithms. Cooling is restricted to protected dry radiant emitters in this adapter; zone dew point and margin must be explicit. Heating and cooling use the existing quasi-steady emitter model, not a newly qualified transient slab or wet-coil model.

## Numerical verification

.NET SDK 8.0.423, Linux headless with Grasshopper API stubs. Actual test logs included.

| Suite | Result |
|---|---:|
| R7C generation | 130/130 PASS (11 additional assertions over R7H4 B; one former multi-target rejection updated to distinct-outlet rejection) |
| R7H3 coupled topology | 46/46 PASS (11 additional assertions) |
| R7H1 building ownership | 17/17 PASS |
| Ordinary Grasshopper stub build | PASS, 0 warnings, 0 errors |
| Monolithic Grasshopper stub build | PASS, 0 warnings, 0 errors |

Example: 10 kW HP, full-load COP 4, minimum modulation 0.3, part-load factors 0.8 at 0.3 and 1.0 at 1.0, separate auxiliary 0.2 kW. Two 2 kW demands at the same 35 C outlet over 1 h: 4 kWh delivered, aggregate PLR 0.4, effective COP 4*(0.8+0.1/0.7*0.2)=3.314285714, unit carrier input 4/COP+0.2=1.406896552 kWh, same as a single 4 kW request. Two 1 kW requests remain unmet. Cooling analogue: 4 kWh at EER 3*(0.8+0.1/0.7*0.2), input 1.609195402 kWh. Tests also establish common header behavior, one reversible-unit operating mode, priority reversal, no duplicate ownership, authored fixed/curve settings, and dew-point protection.

## Boundaries and residual work

- No joint modulation optimizer for overlapping non-identical supplier sets, multiple incompatible outlets or H/D changeover under modulation. Even if a feasible alternative allocation might exist, some unsupported configurations are held. Sequential staging may leave unmet demand where global reallocation could serve it. No continuous simultaneous heat/cool recovery thermodynamics, wet coils, or cycling dynamics.
- Canonical adapter is a callable research integration, not an automatic production hourly materializer. Caller supplies already allocated terminal-level loads (the caller is responsible for zone demand closure), room temperature, available time/duty, water properties, circuit control mode and bounds, mixer/protection declarations and verified dew point/margin. Zone controller execution, operative temperature feedback, pump/pipe losses, actual hydraulic flow, thermal storage charge/discharge states, and global coupled-hour feedback remain outside this increment. A storage-only circuit is not served by the new generator dispatch; storage is R7H5. Explicit DHW requests here do not certify storage acceptance or state closure. No new UI controls or installed component identity changes.
- The operating point capacity fraction is equivalent utilization over the step. Part-load model represents a steady aggregate thermal operating point at the declared source/sink. No independent validation of simultaneous terminal water flow is performed. The algorithm is not an annual energy optimization.
- Existing R7H2 HF1 broader regression blockers (system authoring failures, hourly Annex D boundary exception, older targets with compilation issues) are not resolved or requalified. No real Windows/Rhino execution. The accepted Calculate path is unchanged; draft remains excluded.

## Package verification

The source lock extends the R7H4 B source fingerprint; component identity inventory is retained from the parent source lock. The full archive is built from the exact R7H4 B ZIP contents plus changed/new files. Patch contains these changed/new files at their original relative paths. Independent entry-level byte comparison and ZIP CRC checks establish reconstruction.
